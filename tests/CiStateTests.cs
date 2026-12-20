using DFDashboard.GitHub;

namespace DFDashboard.Tests;

public sealed class CiStateTests
{
    private static GitHubWorkflowRun Run(long workflow, string status, string? conclusion, string name = "build") =>
        new(workflow, name, status, conclusion, $"https://github.com/run/{workflow}", DateTimeOffset.UnixEpoch);

    [Theory]
    [InlineData("completed", "success", CiStates.Success)]
    [InlineData("completed", "failure", CiStates.Failure)]
    [InlineData("completed", "timed_out", CiStates.Failure)]
    [InlineData("completed", "startup_failure", CiStates.Failure)]
    [InlineData("completed", "cancelled", CiStates.Cancelled)]
    [InlineData("completed", "skipped", CiStates.Skipped)]
    [InlineData("completed", "neutral", CiStates.Skipped)]
    [InlineData("completed", null, CiStates.Unknown)]
    [InlineData("in_progress", null, CiStates.Running)]
    [InlineData("queued", null, CiStates.Running)]
    [InlineData(null, null, CiStates.Unknown)]
    public void FromRun_maps_status_and_conclusion(string? status, string? conclusion, string expected) =>
        Assert.Equal(expected, CiState.FromRun(status, conclusion));

    [Fact]
    public void Rollup_of_no_runs_is_none()
    {
        var ci = CiState.Rollup([]);
        Assert.Equal(CiStates.None, ci.State);
        Assert.Empty(ci.Workflows);
    }

    [Fact]
    public void Rollup_uses_only_the_latest_run_of_each_workflow()
    {
        // Newest first: workflow 1 was fixed after an earlier failure.
        var ci = CiState.Rollup([Run(1, "completed", "success"), Run(1, "completed", "failure")]);
        Assert.Equal(CiStates.Success, ci.State);
        Assert.Single(ci.Workflows);
    }

    [Fact]
    public void Rollup_failure_wins_over_running_and_success()
    {
        var ci = CiState.Rollup([
            Run(1, "completed", "success", "build"),
            Run(2, "in_progress", null, "deploy"),
            Run(3, "completed", "failure", "tests"),
        ]);
        Assert.Equal(CiStates.Failure, ci.State);
        Assert.Equal(["build", "deploy", "tests"], ci.Workflows.Select(w => w.Name));
    }

    [Fact]
    public void Rollup_running_wins_over_success()
    {
        var ci = CiState.Rollup([Run(1, "completed", "success"), Run(2, "queued", null)]);
        Assert.Equal(CiStates.Running, ci.State);
    }
}
