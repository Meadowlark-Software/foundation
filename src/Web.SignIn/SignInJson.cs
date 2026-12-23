using System.Text.Json;
using System.Text.Json.Serialization;

namespace Meadowlark.Foundation.Web.SignIn;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(SignInEndpoints.DevelopmentSignInRequest))]
[JsonSerializable(typeof(SignInEndpoints.SignedIn))]
internal sealed partial class SignInJson : JsonSerializerContext;
