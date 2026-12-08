using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.FileProviders;

namespace Meadowlark.Foundation.Web.Tests;

internal static class WebSite
{
    public static LoopbackSite Create(
        Action<WebApplication> pipeline,
        string environment = "Production",
        IReadOnlyDictionary<string, string?>? settings = null,
        Action<WebApplicationBuilder>? register = null,
        Func<WebDefaults, WebDefaults>? defaults = null,
        string webRoot = "wwwroot") =>
        new(new LoopbackSiteOptions
        {
            Pipeline = pipeline,
            Environment = environment,
            Settings = settings ?? new Dictionary<string, string?>(),
            Register = builder =>
            {
                builder.AddWebDefaults(defaults ?? (web => web));
                register?.Invoke(builder);
            },
            WebRoot = new EmbeddedFileProvider(typeof(WebSite).Assembly, $"{typeof(WebSite).Namespace}.{webRoot}"),
        });
}
