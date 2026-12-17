using System.Reflection;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Meadowlark.Foundation.Web;

/// <summary>Marks each schema property whose C# type cannot be null as required, for generated clients.</summary>
/// <remarks>
/// The API writes every property, nulls included, so a non-nullable property is always present, even one with a default.
/// A property that may be omitted when writing, such as with <c>[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]</c>,
/// is left as ASP.NET documents it.
/// </remarks>
internal sealed class GeneratedClientSchemas : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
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

    /// <summary>Determines whether the property's C# type allows null; unknown nullability counts as nullable.</summary>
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
