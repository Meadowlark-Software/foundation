using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Stops the app from starting when <c>AddWebDefaults</c> was called but none of the steps in
/// <see cref="WebPipelineExtensions"/> were used.
/// </summary>
/// <remarks>
/// One step is enough, since a service that adds the steps itself chooses which. A startup filter runs after the
/// pipeline is configured and before the app listens, with a <c>WebApplication</c> or a <c>Startup</c> class.
/// </remarks>
internal sealed class PipelineRequired : IStartupFilter
{
    private readonly PipelineSteps _steps;

    public PipelineRequired(PipelineSteps steps)
    {
        _steps = steps;
    }

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        next(app);
        if (!_steps.Taken)
        {
            throw new InvalidOperationException(
                "AddWebDefaults was called but none of its steps were, so no request would get the cross-site guard, the security headers "
                + "or the rate limits; call app.UseWebDefaults() after builder.Build(), before mapping the endpoints.");
        }
    };
}
