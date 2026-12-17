using Meadowlark.Foundation.Jobs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web;

// Static because extension methods must be.

/// <summary>Provides extension methods that map the process's job board, for an operator's status page.</summary>
public static class JobBoardEndpointExtensions
{
    /// <summary>
    /// Maps a GET endpoint that returns the status of each scheduled job in this process, ordered by name, to a signed-in
    /// person with one of <paramref name="roles"/>.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder, such as the API's group.</param>
    /// <param name="pattern">The route pattern, such as <c>jobs</c>.</param>
    /// <param name="roles">The roles, any of which grants access, as <c>RequireRole</c> checks them.</param>
    /// <returns>A builder for the endpoint.</returns>
    /// <exception cref="ArgumentException"><paramref name="roles"/> is empty.</exception>
    /// <exception cref="InvalidOperationException"><c>AddJobsServices</c> was not called.</exception>
    /// <remarks>
    /// Each job is returned as <c>{ "name", "description", "enabled", "heldElsewhere", "lockUnreachable", "running",
    /// "lastStarted", "lastTookMilliseconds", "lastSucceeded", "lastSummary", "lastFailed", "lastError", "passes",
    /// "failures" }</c>; <c>JobOnBoard</c> in <c>@meadowlark-software/angular</c> is the client's type. A failure's error
    /// includes the exception's type and message, so a role is required. Each process has its own board, which a restart
    /// clears, so behind a load balancer the board is that of whichever process answered.
    /// </remarks>
    public static RouteHandlerBuilder MapJobBoard(this IEndpointRouteBuilder endpoints, string pattern, params string[] roles)
    {
        if (endpoints.ServiceProvider.GetService<IJobBoard>() is null)
        {
            throw new InvalidOperationException(
                "MapJobBoard needs the job board builder.AddJobsServices() registers, as AddScheduledJob does; call it before builder.Build().");
        }

        return endpoints.MapGet(pattern, (IJobBoard board) => TypedResults.Ok(board.Snapshot().Select(JobAnswer.Of).ToList()))
            .RequireRole(roles);
    }

    /// <summary>Represents one job on the board, with durations in milliseconds.</summary>
    internal sealed record JobAnswer
    {
        public required string Name { get; init; }

        public required string Description { get; init; }

        public required bool Enabled { get; init; }

        public required bool HeldElsewhere { get; init; }

        public required bool LockUnreachable { get; init; }

        public required bool Running { get; init; }

        public DateTimeOffset? LastStarted { get; init; }

        public double? LastTookMilliseconds { get; init; }

        public bool? LastSucceeded { get; init; }

        public string? LastSummary { get; init; }

        public DateTimeOffset? LastFailed { get; init; }

        public string? LastError { get; init; }

        public required long Passes { get; init; }

        public required long Failures { get; init; }

        public static JobAnswer Of(JobStatus job) => new()
        {
            Name = job.Name,
            Description = job.Description,
            Enabled = job.Enabled,
            HeldElsewhere = job.HeldElsewhere,
            LockUnreachable = job.LockUnreachable,
            Running = job.Running,
            LastStarted = job.LastStarted,
            LastTookMilliseconds = job.LastTook?.TotalMilliseconds,
            LastSucceeded = job.LastSucceeded,
            LastSummary = job.LastSummary,
            LastFailed = job.LastFailed,
            LastError = job.LastError,
            Passes = job.Passes,
            Failures = job.Failures,
        };
    }
}
