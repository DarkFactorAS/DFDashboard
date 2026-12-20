namespace DFDashboard.GitHub;

/// <summary>Maps GitHub Actions runs to the dashboard's CI states.</summary>
public static class CiState
{
    private static readonly string[] Severity =
        [CiStates.Failure, CiStates.Running, CiStates.Cancelled, CiStates.Unknown, CiStates.Success, CiStates.Skipped];

    /// <summary>The state of one run from its GitHub status and conclusion.</summary>
    public static string FromRun(string? status, string? conclusion)
    {
        if (!string.Equals(status, "completed", StringComparison.OrdinalIgnoreCase))
        {
            return status is null ? CiStates.Unknown : CiStates.Running;
        }

        return conclusion?.ToLowerInvariant() switch
        {
            "success" => CiStates.Success,
            "failure" or "timed_out" or "startup_failure" or "action_required" => CiStates.Failure,
            "cancelled" => CiStates.Cancelled,
            "skipped" or "neutral" => CiStates.Skipped,
            _ => CiStates.Unknown,
        };
    }

    /// <summary>
    /// The latest run of each workflow (runs are newest first, as GitHub returns them), rolled up
    /// into one state: any failure wins, then running, cancelled, unknown, success, skipped.
    /// </summary>
    public static CiStatus Rollup(IEnumerable<GitHubWorkflowRun> runsNewestFirst)
    {
        var latest = runsNewestFirst
            .GroupBy(run => run.WorkflowId)
            .Select(group => group.First())
            .Select(run => new WorkflowStatus(
                run.Name ?? $"workflow {run.WorkflowId}",
                FromRun(run.Status, run.Conclusion),
                run.HtmlUrl,
                run.UpdatedAt))
            .OrderBy(workflow => workflow.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (latest.Count == 0)
        {
            return new CiStatus(CiStates.None, latest);
        }

        var state = Severity.First(candidate => latest.Any(workflow => workflow.State == candidate));
        return new CiStatus(state, latest);
    }
}
