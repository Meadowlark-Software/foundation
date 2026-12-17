using System.Collections;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web;

// Static because it holds only the filter and the walk.

/// <summary>
/// Provides the endpoint filter that answers a request breaking a data annotation or <see cref="IValidatableObject"/>
/// check as <see cref="Problems.Invalid"/> does, with a code such as <c>required</c> for each broken rule.
/// </summary>
internal static class RequestValidation
{
    /// <summary>Creates the filter for an endpoint, or returns <paramref name="next"/> when no argument has rules.</summary>
    public static EndpointFilterDelegate Create(EndpointFilterFactoryContext context, EndpointFilterDelegate next)
    {
        var checkedArguments = context.MethodInfo.GetParameters()
            .Select((parameter, index) => (parameter.ParameterType, Index: index))
            .Where(argument => HasRules(argument.ParameterType, []))
            .Select(argument => argument.Index)
            .ToArray();
        if (checkedArguments.Length == 0)
        {
            return next;
        }

        return async invocation =>
        {
            var errors = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var index in checkedArguments)
            {
                if (invocation.Arguments[index] is { } argument)
                {
                    Walk(argument, string.Empty, errors, new HashSet<object>(ReferenceEqualityComparer.Instance));
                }
            }

            return errors.Count == 0
                ? await next(invocation).ConfigureAwait(false)
                : Problems.Invalid(errors.SelectMany(error => error.Value.Select(code => (error.Key, code))));
        };
    }

    /// <summary>
    /// Gets the code for a broken rule: its message when that is a code, otherwise a common name, otherwise the rule's name.
    /// </summary>
    /// <remarks>A message with a space or a placeholder is a sentence, such as some rules' default, not a code.</remarks>
    internal static string CodeOf(ValidationAttribute rule, object? value) => rule switch
    {
        { ErrorMessage: { Length: > 0 } code } when !code.Any(character => char.IsWhiteSpace(character) || character == '{') => code,
        RequiredAttribute => "required",
        StringLengthAttribute length => value is string text && text.Length < length.MinimumLength ? "tooShort" : "tooLong",
        MaxLengthAttribute => "tooLong",
        MinLengthAttribute => "tooShort",
        LengthAttribute length => CountOf(value) < length.MinimumLength ? "tooShort" : "tooLong",
        RangeAttribute => "outOfRange",
        EmailAddressAttribute => "notEmail",
        UrlAttribute => "notUrl",
        PhoneAttribute => "notPhone",
        RegularExpressionAttribute => "notMatching",
        AllowedValuesAttribute or DeniedValuesAttribute => "notAllowed",
        CompareAttribute => "notSame",
        _ => JsonNamingPolicy.CamelCase.ConvertName(rule.GetType().Name.Replace("Attribute", string.Empty, StringComparison.Ordinal)),
    };

    private static void Walk(object value, string path, SortedDictionary<string, List<string>> errors, HashSet<object> seen)
    {
        if (!seen.Add(value))
        {
            return;
        }

        if (value is IEnumerable items and not string)
        {
            var index = 0;
            foreach (var item in items)
            {
                if (item is not null && !IsLeaf(item.GetType()))
                {
                    Walk(item, $"{path}[{index}]", errors, seen);
                }

                index++;
            }

            return;
        }

        var prefix = path.Length == 0 ? string.Empty : path + ".";
        foreach (var property in Properties(value.GetType()))
        {
            var propertyValue = property.GetValue(value);
            var context = new ValidationContext(value) { MemberName = property.Name, DisplayName = property.Name };
            var rules = property.GetCustomAttributes<ValidationAttribute>(inherit: true).ToList();

            // A missing value breaks only being required, not every rule about what it should have been.
            var required = rules.OfType<RequiredAttribute>().FirstOrDefault(rule => rule.GetValidationResult(propertyValue, context) is not null);
            foreach (var rule in required is null ? rules : [required])
            {
                if (rule.GetValidationResult(propertyValue, context) is not null)
                {
                    Add(errors, prefix + property.Name, CodeOf(rule, propertyValue));
                }
            }

            if (propertyValue is not null && !IsLeaf(property.PropertyType))
            {
                Walk(propertyValue, prefix + property.Name, errors, seen);
            }
        }

        if (value is IValidatableObject self)
        {
            foreach (var result in self.Validate(new ValidationContext(value)))
            {
                var code = result.ErrorMessage ?? "invalid";
                var members = result.MemberNames.ToList();
                foreach (var member in members.Count == 0 ? [path] : members.Select(member => prefix + member))
                {
                    Add(errors, member, code);
                }
            }
        }
    }

    /// <summary>Determines whether <paramref name="type"/>, or anything it holds, has a rule to check.</summary>
    private static bool HasRules(Type type, HashSet<Type> seen)
    {
        if (IsLeaf(type) || !seen.Add(type))
        {
            return false;
        }

        if (ItemType(type) is { } item)
        {
            return HasRules(item, seen);
        }

        return typeof(IValidatableObject).IsAssignableFrom(type)
            || Properties(type).Any(property => property.IsDefined(typeof(ValidationAttribute), inherit: true) || HasRules(property.PropertyType, seen));
    }

    private static IEnumerable<PropertyInfo> Properties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(property => property.GetIndexParameters().Length == 0 && property.CanRead);

    /// <summary>Determines whether <paramref name="type"/> has no properties to check, such as a number, text, or a service.</summary>
    private static bool IsLeaf(Type type)
    {
        var plain = Nullable.GetUnderlyingType(type) ?? type;
        return plain.IsPrimitive || plain.IsEnum || plain.IsPointer || plain == typeof(string) || plain == typeof(decimal)
            || plain == typeof(object) || plain == typeof(DateTime) || plain == typeof(DateTimeOffset) || plain == typeof(DateOnly)
            || plain == typeof(TimeOnly) || plain == typeof(TimeSpan) || plain == typeof(Guid) || plain == typeof(Uri)
            || plain == typeof(CancellationToken) || plain.Namespace?.StartsWith("Microsoft.", StringComparison.Ordinal) is true
            || plain.Namespace?.StartsWith("System.", StringComparison.Ordinal) is true && ItemType(plain) is null;
    }

    private static Type? ItemType(Type type)
    {
        if (type.IsArray)
        {
            return type.GetElementType();
        }

        return type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type)
            ? type.GetInterfaces().Append(type).FirstOrDefault(face => face.IsGenericType && face.GetGenericTypeDefinition() == typeof(IEnumerable<>))?.GenericTypeArguments[0]
            : null;
    }

    private static int CountOf(object? value) => value switch
    {
        string text => text.Length,
        ICollection collection => collection.Count,
        IEnumerable items => items.Cast<object?>().Count(),
        _ => 0,
    };

    private static void Add(SortedDictionary<string, List<string>> errors, string field, string code)
    {
        if (!errors.TryGetValue(field, out var codes))
        {
            errors[field] = codes = [];
        }

        if (!codes.Contains(code, StringComparer.Ordinal))
        {
            codes.Add(code);
        }
    }
}
