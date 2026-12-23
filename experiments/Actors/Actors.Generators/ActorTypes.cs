using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Recognizes the runtime's types, and those of records and unions.</summary>
/// <remarks>Static: pure functions of a symbol.</remarks>
internal static class ActorTypes
{
    public const string WireProtocolAttribute = Namespace + ".WireProtocolAttribute`1";

    public const string EventStreamAttribute = Namespace + ".EventStreamAttribute`1";
    public const string ProjectionAttribute = Namespace + ".ProjectionAttribute`1";

    private const string Namespace = "Meadowlark.Foundation.Actors";

    /// <summary>A type as generated code names it, wherever that code is.</summary>
    public static readonly SymbolDisplayFormat Qualified = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    public static bool Is(ITypeSymbol type, string name) =>
        type is INamedTypeSymbol { Arity: 1 } named && named.Name == name && named.ContainingNamespace.ToDisplayString() == Namespace;

    /// <summary>Tells whether an interface says what a record was before.</summary>
    public static bool IsUpgradedFrom(INamedTypeSymbol face) =>
        face is { Name: "IUpgradedFrom", Arity: 2 } && face.ContainingNamespace.ToDisplayString() == Namespace;

    /// <summary>Finds the replies a message says it has, of which there should be one at most.</summary>
    public static IReadOnlyList<ITypeSymbol> RepliesOf(ITypeSymbol message) =>
        [.. message.AllInterfaces.Where(face => Is(face, "IRequest")).Select(face => face.TypeArguments[0])];

    /// <summary>Tells whether a protocol has a kind, by which a node finds its actors.</summary>
    public static bool HasKind(ITypeSymbol type) => KindOf(type) is not null;

    /// <summary>Finds what marks a protocol as having a kind, if anything does.</summary>
    public static AttributeData? KindOf(ITypeSymbol type) => AttributeOf(type, "WireProtocolAttribute") ?? AttributeOf(type, "ProjectionAttribute");

    /// <summary>Finds a mark that takes the type of a key.</summary>
    public static AttributeData? AttributeOf(ITypeSymbol type, string name) =>
        type.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass is { } known && Is(known, name));

    /// <summary>Tells whether a message is known to be a request that only reads.</summary>
    public static bool IsQuestion(ITypeSymbol? message) => message is not null && message.AllInterfaces.Any(face => Is(face, "IQuestion"));

    /// <summary>Finds the name of the stream that a union of events is for, if it is one.</summary>
    public static string? StreamOf(ITypeSymbol type) =>
        AttributeOf(type, "EventStreamAttribute")?.ConstructorArguments.FirstOrDefault().Value as string;

    /// <summary>Finds the type of the keys that a protocol or stream was marked with.</summary>
    /// <param name="type">The union.</param>
    /// <param name="attribute">Which mark, by its name.</param>
    public static ITypeSymbol? KeyOf(ITypeSymbol type, string attribute) =>
        AttributeOf(type, attribute)?.AttributeClass?.TypeArguments[0];

    /// <summary>Finds why something may not take what is known of an event, which only what is given that event can.</summary>
    /// <param name="info">The <c>EventInfo</c> that is taken.</param>
    /// <param name="given">The union of events.</param>
    public static string? InfoProblem(ITypeSymbol info, ITypeSymbol given) =>
        KeyOf(given, "EventStreamAttribute") is not { } about || SymbolEqualityComparer.Default.Equals(((INamedTypeSymbol)info).TypeArguments[0], about)
            ? null
            : $"takes {info.ToDisplayString()}, but each {given.Name} is about one {about.ToDisplayString()}; take an EventInfo<{about.ToDisplayString()}>";

    public static bool IsNotSaved(ISymbol member) =>
        member.GetAttributes().Any(attribute => IsNamed(attribute.AttributeClass, "NotSavedAttribute"));

    /// <summary>Tells whether a method runs work beside an actor.</summary>
    public static bool IsRun(IMethodSymbol method) => method.Name == "Run" && IsContext(method.ContainingType);

    /// <summary>Tells whether a type is what a handler is given to act with, whatever the actor's role.</summary>
    public static bool IsContext(ITypeSymbol? type) => IsNamed(type, "IActorContext") || IsNamed(type, "ISavedContext") || IsNamed(type, "IHandlerContext");

    /// <summary>Tells whether a type is the address of an actor.</summary>
    public static bool IsAddress(ITypeSymbol type) => Is(type, "IActorRef") || Is(type, "IKeyedActorRef") || Is(type, "IProjectionRef");

    /// <summary>Tells whether an operation is <c>this</c>, written or not.</summary>
    public static bool IsThis(IOperation? operation) =>
        operation is IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance };

    public static bool IsNamed(ITypeSymbol? type, string name) =>
        type is not null && type.Name == name && type.ContainingNamespace?.ToDisplayString() == Namespace;

    public static bool IsPublic(INamedTypeSymbol type)
    {
        for (var each = type; each is not null; each = each.ContainingType)
        {
            if (each.DeclaredAccessibility != Accessibility.Public)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Finds the one constructor that sets all a record holds, if it has one.</summary>
    public static IMethodSymbol? OnlyConstructor(INamedTypeSymbol type)
    {
        // Every struct also has one that takes nothing, which nobody declared.
        var constructors = type.InstanceConstructors
            .Where(each => each.DeclaredAccessibility == Accessibility.Public && !(type.IsValueType && each.IsImplicitlyDeclared && each.Parameters.IsEmpty))
            .ToList();
        var hasRequired = type.GetMembers().OfType<IPropertySymbol>().Any(property => property.IsRequired);
        return constructors.Count == 1 && !type.IsAbstract && !hasRequired ? constructors[0] : null;
    }

    public static string CamelCase(string name) => char.ToLowerInvariant(name[0]) + name.Substring(1);
}
