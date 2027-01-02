using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Meadowlark.Foundation.Web;

// Static because it only checks its arguments.

/// <summary>
/// Refuses an endpoint in a trimmed app if trimming may have removed the validation rules of a type it takes, because the
/// rules would then be skipped with no error.
/// </summary>
internal static class KeptRequestTypes
{
    /// <summary>Gets a value indicating whether the app is, or will be, published with trimming or native AOT.</summary>
    /// <remarks>The SDK turns off JSON by reflection in such an app, also when it runs unpublished.</remarks>
    public static bool AreNeeded => !JsonSerializer.IsReflectionEnabledByDefault || !RuntimeFeature.IsDynamicCodeSupported;

    /// <exception cref="InvalidOperationException">The rules of a type the handler takes may have been removed.</exception>
    public static void Require(MethodInfo handler, IServiceProvider services)
    {
        var json = services.GetRequiredService<IOptions<HttpJsonOptions>>().Value.SerializerOptions;
        var registered = services.GetService<IServiceProviderIsService>();
        var seen = new HashSet<Type>();
        foreach (var parameter in handler.GetParameters())
        {
            if (RequestValidation.IsSkipped(parameter) || IsFromServices(parameter))
            {
                continue;
            }

            if (parameter.IsDefined(typeof(AsParametersAttribute)))
            {
                // The code generated for the endpoint names each property it sets, which keeps them.
                foreach (var property in RequestValidation.Properties(parameter.ParameterType).Where(property => !IsFromServices(property)))
                {
                    Require(property.PropertyType, json, registered, seen);
                }
            }
            else
            {
                Require(parameter.ParameterType, json, registered, seen);
            }
        }
    }

    private static void Require(Type type, JsonSerializerOptions json, IServiceProviderIsService? registered, HashSet<Type> seen)
    {
        // The container says that every IEnumerable is a service, so a list is one only if its items are.
        var itemType = RequestValidation.ItemType(type);
        if (RequestValidation.IsLeaf(type) || !seen.Add(type) || RequestValidation.IsSkipped(type)
            || (itemType is not null && RequestValidation.IsLeaf(itemType))
            || registered?.IsService(itemType ?? type) is true)
        {
            return;
        }

        // The code generated for a type in a JSON context names each of its properties, which keeps them and their rules. A
        // type with a converter of its own has no such code.
        if (!json.TryGetTypeInfo(type, out var info) || info is not { OriginatingResolver: JsonSerializerContext, Kind: not JsonTypeInfoKind.None }
            || (info.Kind is JsonTypeInfoKind.Enumerable or JsonTypeInfoKind.Dictionary && itemType != info.ElementType))
        {
            throw new InvalidOperationException(
                $"An endpoint takes a {type}, whose validation rules may be missing from an app published with trimming or native AOT. "
                + $"Add [JsonSerializable(typeof({type.Name}))] to a JSON context of the app, or [SkipValidation] to the type if it has no rules.");
        }

        if (info.Kind is JsonTypeInfoKind.Enumerable or JsonTypeInfoKind.Dictionary && info.ElementType is { } element)
        {
            Require(element, json, registered, seen);
        }
        else if (info.Kind is JsonTypeInfoKind.Object)
        {
            foreach (var property in RequestValidation.Properties(type))
            {
                Require(property.PropertyType, json, registered, seen);
            }
        }
    }

    private static bool IsFromServices(ICustomAttributeProvider parameter) =>
        parameter.GetCustomAttributes(inherit: true).Any(attribute => attribute is IFromServiceMetadata or FromKeyedServicesAttribute);
}
