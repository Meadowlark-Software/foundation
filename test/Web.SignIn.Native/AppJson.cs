using System.Text.Json;
using System.Text.Json.Serialization;

namespace Meadowlark.Foundation.Web.SignIn.Native;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Household))]
[JsonSerializable(typeof(Order))]
[JsonSerializable(typeof(Paint))]
[JsonSerializable(typeof(Stay))]
internal sealed partial class AppJson : JsonSerializerContext;
