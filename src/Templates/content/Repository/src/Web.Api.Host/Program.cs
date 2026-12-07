using System.Reflection;
using Meadowlark.Foundation.ServiceDefaults.DependencyInjection;
using Meadowlark.Foundation.Web;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Starling.Host.Persistence.DependencyInjection;
using Meadowlark.Starling.Notes.Persistence.DependencyInjection;
using Meadowlark.Starling.Notes.WebApi;

const string Database = "starling-db";

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddWebDefaults();
builder.AddCookieSignIn();
builder.Services.AddOpenApi();

// The build writes the OpenAPI document by running this file without starting it, and has no database; nothing
// connects to this address, which only lets each context register.
if (Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider")
{
    builder.Configuration[$"ConnectionStrings:{Database}"] = "Host=localhost";
}

builder.AddHostPersistence(Database);
builder.AddNotes(Database);

var app = builder.Build();

app.UseTransportSecurity();
app.UseSecurityHeaders(SecurityHeaders.SameOriginPolicy);
app.UseProblemAnswers();
app.UseCrossSiteProtection();
app.UseClientFiles();
app.UseRouting();
app.UseAuthentication();
app.UseRateLimits();
app.UseAuthorization();

var api = app.MapGroup("api");
api.MapNotes();
app.MapSession("api/session");
app.MapClientPages("api");

await app.RunAsync();
