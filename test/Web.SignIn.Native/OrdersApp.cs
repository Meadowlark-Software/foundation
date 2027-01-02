using Meadowlark.Foundation.Jobs;
using Meadowlark.Foundation.Jobs.DependencyInjection;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Sessions;
using Meadowlark.Foundation.Web.SignIn.DependencyInjection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;

namespace Meadowlark.Foundation.Web.SignIn.Native;

// Static because it holds no state.
internal static class OrdersApp
{
    /// <summary>Builds the app as a service's Program would, on a free loopback port.</summary>
    public static WebApplication Create(string environment, IReadOnlyDictionary<string, string?> settings, Action<RouteGroupBuilder>? map = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["AllowedHosts"] = "127.0.0.1" });
        builder.Configuration.AddInMemoryCollection(settings);

        // The checks cause errors on purpose.
        builder.Logging.ClearProviders();
        builder.Services.Configure<KeyManagementOptions>(keys => keys.XmlRepository = new MemoryKeys());
        builder.Services.ConfigureHttpJsonOptions(json => json.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJson.Default));
        builder.AddWebDefaults();
        builder.AddOpenIdSignIn();
        builder.AddSessionDetails<HouseholdDetails>();
        builder.AddPersonRoles<EveryoneIsAdmin>(new PersonRolesCaching());
        builder.AddScheduledJob<TidyJob>(new JobSchedule { Name = "tidy", Description = "Tidies", RetryAfterFailure = TimeSpan.FromHours(1) });

        var app = builder.Build();
        app.UseWebDefaults();
        var api = app.MapApi();
        api.MapPost("orders", (Order order) => TypedResults.Ok(order)).AllowAnonymous();
        api.MapPost("stays", (Stay stay) => TypedResults.Ok(stay)).AllowAnonymous();
        api.MapPost("paints", (Paint paint) => TypedResults.Ok(paint)).AllowAnonymous();
        api.MapGet("pages", ([AsParameters] Paging paging) => TypedResults.NoContent()).AllowAnonymous();
        api.MapGet("tenant", (Tenant tenant) => TypedResults.Text(tenant.Name)).AllowAnonymous();
        api.MapGet("broken", string () => throw new InvalidOperationException("The endpoint fails.")).AllowAnonymous();
        api.MapGet("unavailable", string () => throw new ServiceUnavailableException("The store is down.")).AllowAnonymous();
        api.MapGet("jobs", (IJobBoard board) => TypedResults.Ok(board.Snapshot())).RequireRole("admin");
        map?.Invoke(api);
        return app;
    }
}
