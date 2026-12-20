using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace DFDashboard.GitHub;

public interface IGitHubClient
{
    bool Authenticated { get; }

    /// <summary>The last x-ratelimit-remaining value GitHub sent, if any.</summary>
    int? RateLimitRemaining { get; }

    Task<IReadOnlyList<GitHubRepo>> ListReposAsync(string owner, CancellationToken cancellationToken);

    Task<IReadOnlyList<GitHubWorkflowRun>> ListDefaultBranchRunsAsync(GitHubRepo repo, CancellationToken cancellationToken);

    Task<int> CountOpenPullRequestsAsync(GitHubRepo repo, CancellationToken cancellationToken);

    Task<GitHubRelease?> GetLatestReleaseAsync(GitHubRepo repo, CancellationToken cancellationToken);
}

/// <summary>Thrown when GitHub answers with an error; the message is safe to show on the dashboard.</summary>
public sealed class GitHubApiException(string message, HttpStatusCode? status = null) : Exception(message)
{
    public HttpStatusCode? Status { get; } = status;
}

/// <summary>Reads repos, Actions runs, pull requests and releases from the GitHub REST API.</summary>
public sealed class GitHubClient : IGitHubClient
{
    public const string MeOwner = "@me";
    private const int PageSize = 100;
    private const int MaxPages = 10;
    private const int RunsPerRepo = 30;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    private readonly HttpClient http;
    private int rateLimitRemaining = -1;

    public GitHubClient(HttpClient http, GitHubOptions options)
    {
        this.http = http;
        Configure(http, options);
        Authenticated = http.DefaultRequestHeaders.Authorization is not null;
    }

    public bool Authenticated { get; }

    public int? RateLimitRemaining
    {
        get
        {
            var value = Volatile.Read(ref rateLimitRemaining);
            return value < 0 ? null : value;
        }
    }

    public static void Configure(HttpClient http, GitHubOptions options)
    {
        var baseUrl = options.ApiBaseUrl.EndsWith('/') ? options.ApiBaseUrl : options.ApiBaseUrl + "/";
        http.BaseAddress ??= new Uri(baseUrl);
        var headers = http.DefaultRequestHeaders;
        if (headers.UserAgent.Count == 0)
        {
            headers.UserAgent.Add(new ProductInfoHeaderValue("DFDashboard", "1.0"));
        }

        if (!headers.Accept.Any())
        {
            headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        }

        headers.Remove("X-GitHub-Api-Version");
        headers.Add("X-GitHub-Api-Version", "2022-11-28");
        var token = options.ResolveToken();
        if (token is not null && headers.Authorization is null)
        {
            headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
    }

    public async Task<IReadOnlyList<GitHubRepo>> ListReposAsync(string owner, CancellationToken cancellationToken)
    {
        owner = owner.Trim();
        if (owner == MeOwner)
        {
            if (!Authenticated)
            {
                throw new GitHubApiException("\"@me\" needs a GitHub token.");
            }

            return await ListPagedAsync<GitHubRepo>("user/repos?affiliation=owner&sort=full_name", cancellationToken);
        }

        var escaped = Uri.EscapeDataString(owner);
        try
        {
            // type=all includes private org repos the token can see.
            return await ListPagedAsync<GitHubRepo>($"orgs/{escaped}/repos?type=all&sort=full_name", cancellationToken);
        }
        catch (GitHubApiException ex) when (ex.Status == HttpStatusCode.NotFound)
        {
            // Not an organization: a user account (public repos only; use "@me" for your own private ones).
            return await ListPagedAsync<GitHubRepo>($"users/{escaped}/repos?type=owner&sort=full_name", cancellationToken);
        }
    }

    public async Task<IReadOnlyList<GitHubWorkflowRun>> ListDefaultBranchRunsAsync(GitHubRepo repo, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(repo.DefaultBranch))
        {
            return [];
        }

        var path = $"repos/{repo.FullName}/actions/runs?branch={Uri.EscapeDataString(repo.DefaultBranch)}" +
                   $"&exclude_pull_requests=true&per_page={RunsPerRepo}";
        var runs = await GetAsync<GitHubWorkflowRuns>(path, cancellationToken, allowNotFound: true);
        return runs?.WorkflowRuns ?? [];
    }

    public async Task<int> CountOpenPullRequestsAsync(GitHubRepo repo, CancellationToken cancellationToken)
    {
        var pulls = await ListPagedAsync<JsonElement>($"repos/{repo.FullName}/pulls?state=open", cancellationToken);
        return pulls.Count;
    }

    public Task<GitHubRelease?> GetLatestReleaseAsync(GitHubRepo repo, CancellationToken cancellationToken) =>
        GetAsync<GitHubRelease>($"repos/{repo.FullName}/releases/latest", cancellationToken, allowNotFound: true);

    private async Task<IReadOnlyList<T>> ListPagedAsync<T>(string path, CancellationToken cancellationToken)
    {
        var separator = path.Contains('?') ? '&' : '?';
        var all = new List<T>();
        for (var page = 1; page <= MaxPages; page++)
        {
            var items = await GetAsync<List<T>>($"{path}{separator}per_page={PageSize}&page={page}", cancellationToken)
                        ?? [];
            all.AddRange(items);
            if (items.Count < PageSize)
            {
                break;
            }
        }

        return all;
    }

    private async Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken, bool allowNotFound = false)
        where T : class
    {
        using var response = await http.GetAsync(path, cancellationToken);
        TrackRateLimit(response);
        if (allowNotFound && response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new GitHubApiException(Describe(response), response.StatusCode);
        }

        return await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken);
    }

    private void TrackRateLimit(HttpResponseMessage response)
    {
        if (response.Headers.TryGetValues("x-ratelimit-remaining", out var values) &&
            int.TryParse(values.FirstOrDefault(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var remaining))
        {
            Volatile.Write(ref rateLimitRemaining, remaining);
        }
    }

    private static string Describe(HttpResponseMessage response)
    {
        var path = response.RequestMessage?.RequestUri?.AbsolutePath ?? "";
        var rateLimited = response.StatusCode == HttpStatusCode.TooManyRequests ||
                          response.StatusCode == HttpStatusCode.Forbidden &&
                          response.Headers.TryGetValues("x-ratelimit-remaining", out var values) &&
                          values.FirstOrDefault() == "0";
        if (rateLimited)
        {
            return "GitHub rate limit reached; set a token or wait for the limit to reset.";
        }

        return response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "GitHub rejected the token (401).",
            HttpStatusCode.NotFound => $"Not found on GitHub: {path}",
            _ => $"GitHub returned {(int)response.StatusCode} for {path}.",
        };
    }
}
