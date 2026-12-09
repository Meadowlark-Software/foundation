using System.Reflection;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Makes each schema say what the API writes, rather than all it would read, for a client whose types are generated from
/// the document: a number is a number, not a number or a string, and a property that cannot be null is required.
/// </summary>
/// <remarks>
/// The web defaults read a number sent as a string, which ASP.NET documents as <c>["integer", "string"]</c> with a
/// pattern, so a generated type would be <c>number | string</c>. The API writes every property, nulls included, so one
/// whose C# type cannot be null is always there; a property with a default, such as a record parameter's, would otherwise
/// look optional. A property the JSON options may leave out when writing, such as with
/// <c>[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]</c>, is left as ASP.NET documents it.
/// </remarks>
internal sealed class GeneratedClientSchemas : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        if (schema.Type is { } type
            && (type.HasFlag(JsonSchemaType.Integer) || type.HasFlag(JsonSchemaType.Number))
            && type.HasFlag(JsonSchemaType.String))
        {
            schema.Type = type & ~JsonSchemaType.String;
            schema.Pattern = null;
        }

        if (context.JsonTypeInfo.Kind == JsonTypeInfoKind.Object && schema.Properties is { Count: > 0 } properties)
        {
            var nullability = new NullabilityInfoContext();
            // A property with ShouldSerialize, as [JsonIgnore(Condition = WhenWritingNull)] or WhenWritingDefault gives it,
            // may be left out of what the API writes, so it is never required here.
            foreach (var property in context.JsonTypeInfo.Properties.Where(property =>
                property.Get is not null && property.ShouldSerialize is null && properties.ContainsKey(property.Name)))
            {
                if (!MayBeNull(property, nullability))
                {
                    schema.Required ??= new HashSet<string>(StringComparer.Ordinal);
                    schema.Required.Add(property.Name);
                }
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>Whether the property's C# type allows null; one whose nullability cannot be read is taken to.</summary>
    private static bool MayBeNull(JsonPropertyInfo property, NullabilityInfoContext nullability)
    {
        if (property.PropertyType.IsValueType)
        {
            return Nullable.GetUnderlyingType(property.PropertyType) is not null;
        }

        var state = property.AttributeProvider switch
        {
            PropertyInfo info => nullability.Create(info).ReadState,
            FieldInfo info => nullability.Create(info).ReadState,
            _ => NullabilityState.Unknown,
        };
        return state != NullabilityState.NotNull;
    }
}
