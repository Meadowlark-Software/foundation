using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.FileProviders;

namespace Meadowlark.Foundation.Web.Tests;

/// <summary>Loopback sites with the web defaults and the client's build embedded, as a service's tests set theirs up.</summary>
internal static class WebSite
{
    public static LoopbackSite Create(
        Action<WebApplication> pipeline,
        string environment = "Production",
        IReadOnlyDictionary<string, string?>? settings = null,
        Action<WebApplicationBuilder>? register = null) =>
        new(new LoopbackSiteOptions
        {
            Pipeline = pipeline,
            Environment = environment,
            Settings = settings ?? new Dictionary<string, string?>(),
            Register = builder =>
            {
                builder.AddWebDefaults();
                register?.Invoke(builder);
            },
            WebRoot = new EmbeddedFileProvider(typeof(WebSite).Assembly, $"{typeof(WebSite).Namespace}.wwwroot"),
        });
}
