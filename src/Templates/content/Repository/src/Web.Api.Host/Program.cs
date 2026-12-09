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
builder.Services.AddOpenApi();
builder.AddHostPersistence(Database);
builder.AddNotes(Database);

var app = builder.Build();

app.UseWebDefaults();

var api = app.MapApi("api");
api.MapNotes();

await app.RunAsync();
