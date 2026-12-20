namespace DFDashboard.GitHub;

/// <summary>
/// Builds the dashboard snapshot from GitHub and keeps it for <see cref="GitHubOptions.CacheSeconds"/>,
/// so page loads and polls do not use up the API rate limit. Concurrent callers share one refresh.
/// </summary>
public sealed class RepoStatusService(Func<IGitHubClient> clientFactory, GitHubOptions options, TimeProvider time)
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private DashboardSnapshot? cached;

    public async Task<DashboardSnapshot> GetSnapshotAsync(bool forceRefresh, CancellationToken cancellationToken)
    {
        if (!forceRefresh && IsFresh(cached))
        {
            return cached!;
        }

        await gate.WaitAsync(cancellationToken);
        try
        {
            // Another caller may have refreshed while this one waited.
            if (!forceRefresh && IsFresh(cached))
            {
                return cached!;
            }

            cached = await BuildAsync(cancellationToken);
            return cached;
        }
        finally
        {
            gate.Release();
        }
    }

    private bool IsFresh(DashboardSnapshot? snapshot) =>
        snapshot is not null &&
        time.GetUtcNow() - snapshot.GeneratedAt < TimeSpan.FromSeconds(Math.Max(0, options.CacheSeconds));

    private async Task<DashboardSnapshot> BuildAsync(CancellationToken cancellationToken)
    {
        var client = clientFactory();
        var owners = options.Owners
            .Where(owner => !string.IsNullOrWhiteSpace(owner))
            .Select(owner => owner.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var errors = new List<string>();
        if (owners.Count == 0)
        {
            errors.Add("No owners configured: set GitHub:Owners in appsettings.json.");
        }

        var repos = new Dictionary<string, GitHubRepo>(StringComparer.OrdinalIgnoreCase);
        foreach (var owner in owners)
        {
            try
            {
                foreach (var repo in await client.ListReposAsync(owner, cancellationToken))
                {
                    if ((repo.Archived && !options.IncludeArchived) || (repo.Fork && !options.IncludeForks))
                    {
                        continue;
                    }

                    repos.TryAdd(repo.FullName, repo);
                }
            }
            catch (Exception ex) when (ex is GitHubApiException or HttpRequestException or System.Text.Json.JsonException)
            {
                errors.Add($"{owner}: {SafeMessage(ex)}");
            }
        }

        using var throttle = new SemaphoreSlim(Math.Max(1, options.MaxParallelRequests));
        var statuses = await Task.WhenAll(repos.Values.Select(repo => LoadRepoAsync(client, repo, throttle, cancellationToken)));

        return new DashboardSnapshot(
            time.GetUtcNow(),
            client.Authenticated,
            client.RateLimitRemaining,
            owners,
            statuses.OrderBy(status => status.FullName, StringComparer.OrdinalIgnoreCase).ToList(),
            errors);
    }

    private static async Task<RepoStatus> LoadRepoAsync(
        IGitHubClient client, GitHubRepo repo, SemaphoreSlim throttle, CancellationToken cancellationToken)
    {
        var runs = Throttled(throttle, () => client.ListDefaultBranchRunsAsync(repo, cancellationToken), cancellationToken);
        var pulls = Throttled(throttle, () => client.CountOpenPullRequestsAsync(repo, cancellationToken), cancellationToken);
        var release = Throttled(throttle, () => client.GetLatestReleaseAsync(repo, cancellationToken), cancellationToken);

        var errors = new List<string>();
        var ci = await Collect(runs, CiState.Rollup, new CiStatus(CiStates.Unknown, []), errors);
        var openPulls = await Collect(pulls, count => count, 0, errors);
        var latest = await Collect(release, r => r is null ? null : new ReleaseInfo(r.TagName, r.Name, r.HtmlUrl, r.PublishedAt), null, errors);

        return new RepoStatus(
            repo.Owner.Login,
            repo.Name,
            repo.FullName,
            repo.Description,
            repo.HtmlUrl,
            repo.Private,
            repo.Archived,
            repo.Fork,
            repo.Language,
            repo.DefaultBranch ?? "",
            repo.PushedAt,
            repo.StargazersCount,
            openPulls,
            // GitHub counts open pull requests as issues too.
            Math.Max(0, repo.OpenIssuesCount - openPulls),
            ci,
            latest,
            errors.Count == 0 ? null : string.Join(" ", errors.Distinct()));
    }

    private static async Task<T> Throttled<T>(SemaphoreSlim throttle, Func<Task<T>> call, CancellationToken cancellationToken)
    {
        await throttle.WaitAsync(cancellationToken);
        try
        {
            return await call();
        }
        finally
        {
            throttle.Release();
        }
    }

    private static async Task<TResult> Collect<T, TResult>(Task<T> task, Func<T, TResult> map, TResult fallback, List<string> errors)
    {
        try
        {
            return map(await task);
        }
        catch (Exception ex) when (ex is GitHubApiException or HttpRequestException or System.Text.Json.JsonException)
        {
            errors.Add(SafeMessage(ex));
            return fallback;
        }
    }

    // GitHubApiException messages are written for display; other failures get a generic text.
    private static string SafeMessage(Exception ex) =>
        ex is GitHubApiException ? ex.Message : "Could not read data from GitHub.";
}
