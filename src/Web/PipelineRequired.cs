using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Refuses to start an app that called <c>AddWebDefaults</c> and then took none of the steps in
/// <see cref="WebPipelineExtensions"/>, which would serve every request with no protection and say nothing.
/// </summary>
/// <remarks>
/// One step is enough: a service that takes the steps itself chose which, and in what order. The check is a startup
/// filter because that runs before the app listens, and after the steps were taken, whether on a <c>WebApplication</c>
/// or in a <c>Startup</c> class's <c>Configure</c>.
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
