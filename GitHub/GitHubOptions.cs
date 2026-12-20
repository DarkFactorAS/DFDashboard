namespace DFDashboard.GitHub;

/// <summary>Settings from the "GitHub" configuration section.</summary>
public sealed class GitHubOptions
{
    public const string Section = "GitHub";

    public string ApiBaseUrl { get; set; } = "https://api.github.com/";

    /// <summary>
    /// Personal access token (read access to repos and actions). Falls back to the GITHUB_TOKEN
    /// environment variable. Without a token only public repos are listed, and GitHub allows
    /// just 60 requests an hour.
    /// </summary>
    public string? Token { get; set; }

    /// <summary>
    /// Organizations or users whose repos are shown. "@me" means the repos owned by the
    /// token's user, private ones included.
    /// </summary>
    public List<string> Owners { get; set; } = [];

    public bool IncludeArchived { get; set; }

    public bool IncludeForks { get; set; }

    /// <summary>How long a snapshot is reused before GitHub is asked again.</summary>
    public int CacheSeconds { get; set; } = 120;

    public int MaxParallelRequests { get; set; } = 6;

    public string? ResolveToken() =>
        string.IsNullOrWhiteSpace(Token) ? NullIfBlank(Environment.GetEnvironmentVariable("GITHUB_TOKEN")) : Token.Trim();

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
