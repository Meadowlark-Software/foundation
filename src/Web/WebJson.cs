using System.Text.Json;
using System.Text.Json.Serialization;
using Meadowlark.Foundation.Jobs;
using Meadowlark.Foundation.Web.Sessions;

namespace Meadowlark.Foundation.Web;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(SessionEndpointExtensions.SessionAnswer))]
[JsonSerializable(typeof(List<JobOnBoard>))]
internal sealed partial class WebJson : JsonSerializerContext;
