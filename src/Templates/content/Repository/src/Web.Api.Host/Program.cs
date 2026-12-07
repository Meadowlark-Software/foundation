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
builder.AddHostPersistence(Database);
builder.AddNotes(Database);

var app = builder.Build();

app.UseWebDefaults();

var api = app.MapGroup("api");
api.MapNotes();
app.MapSession("api/session");
app.MapClientPages("api");

await app.RunAsync();
