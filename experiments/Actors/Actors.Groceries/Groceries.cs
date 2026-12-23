using Meadowlark.Foundation.Web;
using Meadowlark.Foundation.Web.DependencyInjection;

namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Sets up the app, the same in a test as when it runs.</summary>
/// <remarks>Static: it holds nothing.</remarks>
internal static class Groceries
{
    /// <summary>Registers the web app, for actors that are registered as <see cref="IActors"/>.</summary>
    public static void AddGroceries(this WebApplicationBuilder builder)
    {
        builder.AddWebDefaults();
        builder.AddPeople();
        builder.Services.ConfigureHttpJsonOptions(json =>
        {
            json.SerializerOptions.TypeInfoResolverChain.Insert(0, WebJson.Default);

            // Those of the context itself do not count here, and what a request leaves out would be null.
            json.SerializerOptions.RespectNullableAnnotations = true;
        });
    }

    public static void UseGroceries(this WebApplication app)
    {
        // Now, so that a list with nobody on it is found out as the app starts, and not as someone signs in.
        _ = app.Services.GetRequiredService<People>();
        app.UseWebDefaults();
        var actors = app.Services.GetRequiredService<IActors>();
        Api.Map(app.MapApi(), actors, new Live(actors, app.Services.GetRequiredService<TimeProvider>(), app.Lifetime.ApplicationStopping));
    }
}
