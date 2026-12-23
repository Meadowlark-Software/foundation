using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Recognizes what gives another value each time, or on each machine.</summary>
/// <remarks>Static: a lookup table, and pure functions of an operation. It lists what is easily reached for, not all there is.</remarks>
internal static class OutsideWorld
{
    // Those members of a type, or all of it if none are named.
    private static readonly Dictionary<string, string[]> Types = new()
    {
        ["System.DateTime"] = ["Now", "UtcNow", "Today", "ToLocalTime"],
        ["System.DateTimeOffset"] = ["Now", "UtcNow", "ToLocalTime", "LocalDateTime"],
        ["System.TimeZoneInfo"] = ["Local"],
        ["System.TimeProvider"] = [],
        ["System.Diagnostics.Stopwatch"] = [],
        ["System.Guid"] = ["NewGuid", "CreateVersion7"],
        ["System.Random"] = [],
        ["System.Security.Cryptography.RandomNumberGenerator"] = [],
        ["System.HashCode"] = [],
        ["System.Environment"] = ["TickCount", "TickCount64", "MachineName", "ProcessId", "UserName", "GetEnvironmentVariable", "GetEnvironmentVariables"],
        ["System.Globalization.CultureInfo"] = ["CurrentCulture", "CurrentUICulture"],
        ["System.IO.File"] = [],
        ["System.IO.Directory"] = [],
        ["System.Net.Http.HttpClient"] = [],
    };

    /// <returns>What an operation uses of it, or <see langword="null"/> if it uses none.</returns>
    public static string? UsedBy(IOperation operation) => operation switch
    {
        // A string's differs between processes.
        IInvocationOperation { TargetMethod: { Name: "GetHashCode", Parameters.IsEmpty: true } } => "GetHashCode",
        IInvocationOperation call => Named(call.TargetMethod),
        IMethodReferenceOperation reference => Named(reference.Method),
        IPropertyReferenceOperation reference => Named(reference.Property),
        IObjectCreationOperation { Constructor: { } constructor } => Named(constructor),
        IFieldReferenceOperation { Field: { IsStatic: true, IsReadOnly: false, IsConst: false } field } => $"{field.Name}, which is shared and can change",
        _ => null,
    };

    private static string? Named(ISymbol member)
    {
        var type = member.ContainingType;
        if (type is null || !Types.TryGetValue(type.ToDisplayString(), out var members) || (members.Length > 0 && !members.Contains(member.Name)))
        {
            return null;
        }

        return member is IMethodSymbol { MethodKind: MethodKind.Constructor } ? type.Name : $"{type.Name}.{member.Name}";
    }
}
