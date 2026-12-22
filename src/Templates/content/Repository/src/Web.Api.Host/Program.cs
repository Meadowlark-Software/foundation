using Meadowlark.Foundation.Hosting.DependencyInjection;
using Meadowlark.Foundation.ServiceDefaults.DependencyInjection;
using Meadowlark.Foundation.Web;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.SignIn.DependencyInjection;
using Meadowlark.Starling.Host.Persistence.DependencyInjection;
using Meadowlark.Starling.Notes.Persistence.DependencyInjection;
using Meadowlark.Starling.Notes.WebApi;

const string Database = "starling-db";

var builder = WebApplication.CreateBuilder(args);
builder.AddLocalSettings();
builder.AddServiceDefaults();
builder.AddWebDefaults();
builder.AddOpenIdSignIn();
// The client's types are generated from the document, so it is the same on every machine and requires each property the
// API always writes.
builder.Services.AddOpenApi(options => options.FitForGeneratedClients("Starling API"));
builder.AddHostPersistence(Database);
builder.AddNotes(Database);

var app = builder.Build();

// The API's answers, under api, carry the API's content security policy and are not stored, as an ApiSite's are in the
// slices' tests.
app.UseWebDefaults();

var api = app.MapApi();
api.MapNotes();

await app.RunAsync();
