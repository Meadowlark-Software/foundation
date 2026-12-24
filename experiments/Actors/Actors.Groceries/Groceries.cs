using Meadowlark.Foundation.Web;
using Meadowlark.Foundation.Web.DependencyInjection;

namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Sets up the app, the same in a test as when it runs.</summary>
/// <remarks>Static: it holds nothing.</remarks>
internal static class Groceries
{
    public static void Serve(IActorHost actors)
    {
        actors.Serve(GroceryMessage.Kind, _ => new GroceryList());
        actors.Serve(WeekMessage.Kind, _ => new Week());
        actors.Serve(CookbookMessage.Kind, _ => new Cookbook());
        actors.Serve(HabitsMessage.Kind, _ => new Habits());
    }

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
        app.UseWebDefaults();
        Api.Map(app.MapApi(), app.Services.GetRequiredService<IActors>());
    }
}
