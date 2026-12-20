using DFDashboard.Controllers;
using DFDashboard.GitHub;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<GitHubOptions>(builder.Configuration.GetSection(GitHubOptions.Section));
builder.Services.AddSingleton(services => services.GetRequiredService<IOptions<GitHubOptions>>().Value);
builder.Services.AddHttpClient(nameof(GitHubClient));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(services =>
{
    var options = services.GetRequiredService<GitHubOptions>();
    var factory = services.GetRequiredService<IHttpClientFactory>();
    // A fresh client per refresh, so the rate-limit reading belongs to that refresh.
    return new RepoStatusService(
        () => new GitHubClient(factory.CreateClient(nameof(GitHubClient)), options),
        options,
        services.GetRequiredService<TimeProvider>());
});

var app = builder.Build();

var startupOptions = app.Services.GetRequiredService<GitHubOptions>();
app.Logger.LogInformation(
    "Watching GitHub owners: {Owners} ({Auth}).",
    string.Join(", ", startupOptions.Owners),
    startupOptions.ResolveToken() is null ? "no token: public repos only, 60 requests/hour" : "token set");

// The built SPA (dist/ from Vite) is served from wwwroot; in development Vite serves it and proxies /api.
app.UseDefaultFiles();
app.UseStaticFiles();

RepoEndpoints.Map(app);
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program;
