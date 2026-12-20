using DFDashboard.GitHub;

namespace DFDashboard.Tests;

public sealed class RepoStatusServiceTests
{
    private sealed class FakeClient : IGitHubClient
    {
        public Dictionary<string, List<GitHubRepo>> Repos { get; } = [];
        public HashSet<string> FailingOwners { get; } = [];
        public HashSet<string> FailingPulls { get; } = [];
        public int ListCalls { get; private set; }

        public bool Authenticated => true;
        public int? RateLimitRemaining => 4000;

        public Task<IReadOnlyList<GitHubRepo>> ListReposAsync(string owner, CancellationToken cancellationToken)
        {
            ListCalls++;
            if (FailingOwners.Contains(owner))
            {
                throw new GitHubApiException("boom");
            }

            return Task.FromResult<IReadOnlyList<GitHubRepo>>(Repos.GetValueOrDefault(owner) ?? []);
        }

        public Task<IReadOnlyList<GitHubWorkflowRun>> ListDefaultBranchRunsAsync(GitHubRepo repo, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GitHubWorkflowRun>>(
                [new GitHubWorkflowRun(1, "CI", "completed", "success", null, null)]);

        public Task<int> CountOpenPullRequestsAsync(GitHubRepo repo, CancellationToken cancellationToken) =>
            FailingPulls.Contains(repo.FullName) ? throw new GitHubApiException("pulls failed") : Task.FromResult(2);

        public Task<GitHubRelease?> GetLatestReleaseAsync(GitHubRepo repo, CancellationToken cancellationToken) =>
            Task.FromResult<GitHubRelease?>(new GitHubRelease("v1", null, "https://x", null));
    }

    private sealed class ManualTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static GitHubRepo Repo(string owner, string name, bool archived = false, bool fork = false, int openIssues = 5) =>
        new(name, $"{owner}/{name}", new GitHubOwner(owner), null, $"https://github.com/{owner}/{name}",
            false, archived, fork, null, "main", null, 0, openIssues);

    private static (RepoStatusService Service, FakeClient Client, ManualTime Time) Create(GitHubOptions? options = null)
    {
        var client = new FakeClient();
        var time = new ManualTime();
        options ??= new GitHubOptions { Owners = ["org"], CacheSeconds = 60 };
        return (new RepoStatusService(() => client, options, time), client, time);
    }

    [Fact]
    public async Task Snapshot_combines_repo_ci_pulls_and_release()
    {
        var (service, client, _) = Create();
        client.Repos["org"] = [Repo("org", "b"), Repo("org", "a", openIssues: 5)];

        var snapshot = await service.GetSnapshotAsync(false, default);

        Assert.Equal(["org/a", "org/b"], snapshot.Repos.Select(r => r.FullName));
        var a = snapshot.Repos[0];
        Assert.Equal(CiStates.Success, a.Ci.State);
        Assert.Equal(2, a.OpenPullRequests);
        Assert.Equal(3, a.OpenIssues); // 5 open "issues" on GitHub include the 2 pull requests
        Assert.Equal("v1", a.LatestRelease!.Tag);
        Assert.Null(a.Error);
        Assert.Empty(snapshot.Errors);
        Assert.Equal(4000, snapshot.RateLimitRemaining);
    }

    [Fact]
    public async Task Archived_and_forked_repos_are_skipped_unless_enabled()
    {
        var (service, client, _) = Create();
        client.Repos["org"] = [Repo("org", "live"), Repo("org", "old", archived: true), Repo("org", "copy", fork: true)];
        Assert.Equal(["org/live"], (await service.GetSnapshotAsync(false, default)).Repos.Select(r => r.FullName));

        var (all, allClient, _) = Create(new GitHubOptions { Owners = ["org"], IncludeArchived = true, IncludeForks = true });
        allClient.Repos["org"] = client.Repos["org"];
        Assert.Equal(3, (await all.GetSnapshotAsync(false, default)).Repos.Count);
    }

    [Fact]
    public async Task Failing_owner_is_reported_and_other_owners_still_load()
    {
        var (service, client, _) = Create(new GitHubOptions { Owners = ["bad", "org", "ORG", " "] });
        client.FailingOwners.Add("bad");
        client.Repos["org"] = [Repo("org", "a")];

        var snapshot = await service.GetSnapshotAsync(false, default);

        Assert.Equal("bad: boom", Assert.Single(snapshot.Errors));
        Assert.Single(snapshot.Repos);
        Assert.Equal(["bad", "org"], snapshot.Owners);
    }

    [Fact]
    public async Task Failing_repo_call_marks_only_that_repo()
    {
        var (service, client, _) = Create();
        client.Repos["org"] = [Repo("org", "a"), Repo("org", "b")];
        client.FailingPulls.Add("org/b");

        var snapshot = await service.GetSnapshotAsync(false, default);

        Assert.Null(snapshot.Repos[0].Error);
        Assert.Equal("pulls failed", snapshot.Repos[1].Error);
        Assert.Equal(0, snapshot.Repos[1].OpenPullRequests);
        Assert.Equal(CiStates.Success, snapshot.Repos[1].Ci.State);
    }

    [Fact]
    public async Task No_owners_gives_a_configuration_error()
    {
        var (service, _, _) = Create(new GitHubOptions());
        var snapshot = await service.GetSnapshotAsync(false, default);
        Assert.Contains("No owners", Assert.Single(snapshot.Errors));
    }

    [Fact]
    public async Task Snapshot_is_cached_until_it_expires_or_refresh_is_forced()
    {
        var (service, client, time) = Create();

        await service.GetSnapshotAsync(false, default);
        await service.GetSnapshotAsync(false, default);
        Assert.Equal(1, client.ListCalls);

        await service.GetSnapshotAsync(true, default);
        Assert.Equal(2, client.ListCalls);

        time.Now = time.Now.AddSeconds(61);
        await service.GetSnapshotAsync(false, default);
        Assert.Equal(3, client.ListCalls);
    }
}
