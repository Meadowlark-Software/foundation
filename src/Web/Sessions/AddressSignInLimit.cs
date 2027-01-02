using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>Represents the sign-in limit that counts each address separately.</summary>
internal sealed class AddressSignInLimit : ISignInLimit, IDisposable
{
    private readonly PartitionedRateLimiter<HttpContext> _limiter;

    public AddressSignInLimit(RateLimitSettings settings) => _limiter = settings.SignInLimiter();

    public async Task<bool> AdmitAsync(HttpContext context, Func<HttpContext, bool>? answer = null)
    {
        using var lease = await _limiter.AcquireAsync(context, cancellationToken: context.RequestAborted).ConfigureAwait(false);
        if (!lease.IsAcquired && answer?.Invoke(context) is not true)
        {
            await TooManyRequests.AnswerAsync(context, lease).ConfigureAwait(false);
        }

        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
