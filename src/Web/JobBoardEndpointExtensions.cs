using Meadowlark.Foundation.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web;

/// <summary>Maps the board of the process's scheduled jobs, for an operator's status page.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class JobBoardEndpointExtensions
{
    /// <summary>
    /// Maps a GET of <paramref name="pattern"/>, such as <c>jobs</c> on the API's group, that answers what each
    /// scheduled job of this process did last, ordered by name, to a signed-in person with one of
    /// <paramref name="roles"/>; anyone else is refused as <c>RequireRole</c> refuses them. Each job is answered as
    /// <c>{ "name", "description", "enabled", "heldElsewhere", "lockUnreachable", "running", "lastStarted",
    /// "lastTookMilliseconds", "lastSucceeded", "lastSummary", "lastFailed", "lastError", "passes", "failures" }</c>.
    /// A failure's error is the exception's type and message, so the board is for the service's operators only. Each
    /// process has a board of its own, emptied by a restart.
    /// </summary>
    /// <exception cref="ArgumentException">No role is given; a board open to everyone would show what failed and why.</exception>
    /// <exception cref="InvalidOperationException">No job board is registered: <c>AddHostingServices</c> was not called.</exception>
    public static RouteHandlerBuilder MapJobBoard(this IEndpointRouteBuilder endpoints, string pattern, params string[] roles)
    {
        if (endpoints.ServiceProvider.GetService<IJobBoard>() is null)
        {
            throw new InvalidOperationException(
                "MapJobBoard needs the job board builder.AddHostingServices() registers, as AddScheduledJob does; call it before builder.Build().");
        }

        return endpoints.MapGet(pattern, (IJobBoard board) => TypedResults.Ok(board.Snapshot().Select(JobAnswer.Of).ToList()))
            .RequireRole(roles);
    }

    /// <summary>One job on the board, as the client reads it, with times in milliseconds rather than as text.</summary>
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
