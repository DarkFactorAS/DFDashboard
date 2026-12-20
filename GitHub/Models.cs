namespace DFDashboard.GitHub;

/// <summary>CI states the dashboard shows; see <see cref="CiState"/>.</summary>
public static class CiStates
{
    public const string Success = "success";
    public const string Failure = "failure";
    public const string Running = "running";
    public const string Cancelled = "cancelled";
    public const string Skipped = "skipped";
    public const string None = "none";
    public const string Unknown = "unknown";
}

public sealed record WorkflowStatus(string Name, string State, string? Url, DateTimeOffset? UpdatedAt);

public sealed record CiStatus(string State, IReadOnlyList<WorkflowStatus> Workflows);

public sealed record ReleaseInfo(string Tag, string? Name, string Url, DateTimeOffset? PublishedAt);

public sealed record RepoStatus(
    string Owner,
    string Name,
    string FullName,
    string? Description,
    string HtmlUrl,
    bool Private,
    bool Archived,
    bool Fork,
    string? Language,
    string DefaultBranch,
    DateTimeOffset? PushedAt,
    int Stars,
    int OpenPullRequests,
    int OpenIssues,
    CiStatus Ci,
    ReleaseInfo? LatestRelease,
    string? Error);

public sealed record DashboardSnapshot(
    DateTimeOffset GeneratedAt,
    bool Authenticated,
    int? RateLimitRemaining,
    IReadOnlyList<string> Owners,
    IReadOnlyList<RepoStatus> Repos,
    IReadOnlyList<string> Errors);

// GitHub REST payloads (snake_case on the wire), only the fields the dashboard reads.
public sealed record GitHubOwner(string Login);

public sealed record GitHubRepo(
    string Name,
    string FullName,
    GitHubOwner Owner,
    string? Description,
    string HtmlUrl,
    bool Private,
    bool Archived,
    bool Fork,
    string? Language,
    string? DefaultBranch,
    DateTimeOffset? PushedAt,
    int StargazersCount,
    int OpenIssuesCount);

public sealed record GitHubWorkflowRun(
    long WorkflowId,
    string? Name,
    string? Status,
    string? Conclusion,
    string? HtmlUrl,
    DateTimeOffset? UpdatedAt);

public sealed record GitHubWorkflowRuns(int TotalCount, List<GitHubWorkflowRun> WorkflowRuns);

public sealed record GitHubRelease(string TagName, string? Name, string HtmlUrl, DateTimeOffset? PublishedAt);
