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
    /// Each job is returned as a <see cref="JobOnBoard"/>; <c>JobOnBoard</c> in <c>@meadowlark-software/angular</c> is the
    /// client's type. To serve the board of another process, such as a worker, return the list of <see cref="JobOnBoard"/>
    /// it sends from an endpoint of your own. A failure's error includes the exception's type and message, so a role is
    /// required. Each process has its own board, which a restart clears, so behind a load balancer the board is that of
    /// whichever process answered.
    /// </remarks>
    public static RouteHandlerBuilder MapJobBoard(this IEndpointRouteBuilder endpoints, string pattern, params string[] roles)
    {
        if (endpoints.ServiceProvider.GetService<IJobBoard>() is null)
        {
            throw new InvalidOperationException(
                "MapJobBoard needs the job board that builder.AddJobsServices() or AddScheduledJob registers. Call either before builder.Build().");
        }

        return endpoints.MapGet(pattern, (IJobBoard board) => TypedResults.Ok(board.Snapshot().Select(JobOnBoard.Of).ToList()))
            .RequireRole(roles);
    }
}
