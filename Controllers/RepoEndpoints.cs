using DFDashboard.GitHub;

namespace DFDashboard.Controllers;

public static class RepoEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/health", () => Results.Ok(new { status = "healthy" }));

        // ?refresh=true skips the cache and asks GitHub again.
        app.MapGet("/api/repos", async (RepoStatusService service, CancellationToken cancellationToken, bool refresh = false) =>
            Results.Ok(await service.GetSnapshotAsync(refresh, cancellationToken)));
    }
}
