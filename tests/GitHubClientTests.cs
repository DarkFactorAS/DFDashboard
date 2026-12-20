using System.Net;
using System.Text;
using DFDashboard.GitHub;

namespace DFDashboard.Tests;

public sealed class GitHubClientTests
{
    /// <summary>Answers by matching the request path and query against the given routes.</summary>
    private sealed class RouteHandler(Func<HttpRequestMessage, HttpResponseMessage> route) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!.PathAndQuery);
            var response = route(request);
            response.RequestMessage = request;
            return Task.FromResult(response);
        }
    }

    private static HttpResponseMessage JsonResponse(string body, HttpStatusCode status = HttpStatusCode.OK, int? remaining = null)
    {
        var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        if (remaining is not null)
        {
            response.Headers.Add("x-ratelimit-remaining", remaining.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        return response;
    }

    private static (GitHubClient Client, RouteHandler Handler) Create(
        Func<HttpRequestMessage, HttpResponseMessage> route, string? token = "tok")
    {
        var handler = new RouteHandler(route);
        var options = new GitHubOptions { ApiBaseUrl = "https://api.test/", Token = token };
        return (new GitHubClient(new HttpClient(handler), options), handler);
    }

    private static readonly GitHubRepo Repo = new(
        "app", "org/app", new GitHubOwner("org"), null, "https://github.com/org/app",
        false, false, false, "C#", "main", null, 0, 3);

    private const string RepoJson = """
        {"name":"app","full_name":"org/app","owner":{"login":"org"},"description":"An app",
         "html_url":"https://github.com/org/app","private":true,"archived":false,"fork":false,
         "language":"C#","default_branch":"main","pushed_at":"2026-12-01T10:00:00Z",
         "stargazers_count":4,"open_issues_count":7}
        """;

    [Fact]
    public async Task ListRepos_reads_organization_repos_and_snake_case_fields()
    {
        var (client, handler) = Create(_ => JsonResponse($"[{RepoJson}]", remaining: 4321));

        var repos = await client.ListReposAsync("org", default);

        var repo = Assert.Single(repos);
        Assert.Equal("org/app", repo.FullName);
        Assert.Equal("main", repo.DefaultBranch);
        Assert.Equal(7, repo.OpenIssuesCount);
        Assert.True(repo.Private);
        Assert.StartsWith("/orgs/org/repos?type=all", handler.Requests.Single());
        Assert.Equal(4321, client.RateLimitRemaining);
        Assert.True(client.Authenticated);
    }

    [Fact]
    public async Task ListRepos_falls_back_to_user_repos_when_owner_is_not_an_organization()
    {
        var (client, handler) = Create(request => request.RequestUri!.AbsolutePath.StartsWith("/orgs/")
            ? JsonResponse("{}", HttpStatusCode.NotFound)
            : JsonResponse($"[{RepoJson}]"));

        var repos = await client.ListReposAsync("someone", default);

        Assert.Single(repos);
        Assert.StartsWith("/users/someone/repos", handler.Requests[1]);
    }

    [Fact]
    public async Task ListRepos_me_uses_the_authenticated_user()
    {
        var (client, handler) = Create(_ => JsonResponse("[]"));
        await client.ListReposAsync("@me", default);
        Assert.StartsWith("/user/repos?affiliation=owner", handler.Requests.Single());
    }

    [Fact]
    public async Task ListRepos_me_without_token_fails_with_readable_message()
    {
        var (client, _) = Create(_ => JsonResponse("[]"), token: null);
        if (client.Authenticated)
        {
            return; // A GITHUB_TOKEN in the test environment supplies a token.
        }

        var ex = await Assert.ThrowsAsync<GitHubApiException>(() => client.ListReposAsync("@me", default));
        Assert.Contains("token", ex.Message);
    }

    [Fact]
    public async Task ListRepos_follows_pages_until_a_short_page()
    {
        var full = "[" + string.Join(",", Enumerable.Repeat(RepoJson, 100)) + "]";
        var (client, handler) = Create(request => request.RequestUri!.Query.Contains("page=1&")
            || request.RequestUri.Query.EndsWith("page=1")
                ? JsonResponse(full)
                : JsonResponse($"[{RepoJson}]"));

        var repos = await client.ListReposAsync("org", default);

        Assert.Equal(101, repos.Count);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Rate_limit_error_has_readable_message()
    {
        var (client, _) = Create(_ => JsonResponse("{}", HttpStatusCode.Forbidden, remaining: 0));
        var ex = await Assert.ThrowsAsync<GitHubApiException>(() => client.ListReposAsync("org", default));
        Assert.Contains("rate limit", ex.Message);
    }

    [Fact]
    public async Task Default_branch_runs_are_requested_for_the_default_branch()
    {
        var (client, handler) = Create(_ => JsonResponse("""
            {"total_count":1,"workflow_runs":[{"workflow_id":9,"name":"CI","status":"completed",
             "conclusion":"failure","html_url":"https://github.com/org/app/actions/runs/1","updated_at":"2026-12-01T10:00:00Z"}]}
            """));

        var runs = await client.ListDefaultBranchRunsAsync(Repo, default);

        var run = Assert.Single(runs);
        Assert.Equal(9, run.WorkflowId);
        Assert.Equal("failure", run.Conclusion);
        Assert.Contains("branch=main", handler.Requests.Single());
    }

    [Fact]
    public async Task Missing_actions_and_release_return_empty_results()
    {
        var (client, _) = Create(_ => JsonResponse("{}", HttpStatusCode.NotFound));
        Assert.Empty(await client.ListDefaultBranchRunsAsync(Repo, default));
        Assert.Null(await client.GetLatestReleaseAsync(Repo, default));
    }

    [Fact]
    public async Task Latest_release_is_parsed()
    {
        var (client, _) = Create(_ => JsonResponse("""
            {"tag_name":"v1.2.0","name":"1.2","html_url":"https://github.com/org/app/releases/v1.2.0","published_at":"2026-11-01T00:00:00Z"}
            """));
        var release = await client.GetLatestReleaseAsync(Repo, default);
        Assert.Equal("v1.2.0", release!.TagName);
    }

    [Fact]
    public async Task Open_pull_requests_are_counted()
    {
        var (client, _) = Create(_ => JsonResponse("[{\"number\":1},{\"number\":2}]"));
        Assert.Equal(2, await client.CountOpenPullRequestsAsync(Repo, default));
    }
}
