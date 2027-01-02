using System.Text.Json;
using System.Text.Json.Serialization;
using Meadowlark.Foundation.Web.Sessions;

namespace Meadowlark.Foundation.Web;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(SessionEndpointExtensions.SessionAnswer))]
internal sealed partial class WebJson : JsonSerializerContext;
