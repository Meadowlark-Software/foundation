using Meadowlark.Foundation.Hosting.DependencyInjection;
using Meadowlark.Foundation.ServiceDefaults.DependencyInjection;
using Meadowlark.Foundation.Web;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.SignIn.DependencyInjection;
using Meadowlark.Starling.Host.Persistence.DependencyInjection;
using Meadowlark.Starling.Notes.Persistence.DependencyInjection;
using Meadowlark.Starling.Notes.WebApi;

const string Database = "starling-db";
const string ApiPrefix = "api";

var builder = WebApplication.CreateBuilder(args);
builder.AddLocalSettings();
builder.AddServiceDefaults();
builder.AddWebDefaults();
builder.AddOpenIdSignIn();
builder.Services.AddOpenApi();
builder.AddHostPersistence(Database);
builder.AddNotes(Database);

var app = builder.Build();

// The API's answers carry the API's content security policy and are not stored, as an ApiSite's are in the slices' tests.
app.UseWebDefaults(new WebPipeline { ApiPrefix = ApiPrefix });

var api = app.MapApi(ApiPrefix);
api.MapNotes();

await app.RunAsync();
