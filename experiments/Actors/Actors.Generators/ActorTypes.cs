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

    private const string Namespace = "Meadowlark.Foundation.Actors";

    /// <summary>A type as generated code names it, wherever that code is.</summary>
    public static readonly SymbolDisplayFormat Qualified = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    public static bool Is(ITypeSymbol type, string name) =>
        type is INamedTypeSymbol { Arity: 1 } named && named.Name == name && named.ContainingNamespace.ToDisplayString() == Namespace;

    /// <summary>Finds the replies a message says it has, of which there should be one at most.</summary>
    public static IReadOnlyList<ITypeSymbol> RepliesOf(ITypeSymbol message) =>
        [.. message.AllInterfaces.Where(face => Is(face, "IRequest")).Select(face => face.TypeArguments[0])];

    public static bool IsWireProtocol(INamedTypeSymbol type) =>
        type.GetAttributes().Any(attribute => attribute.AttributeClass is { } known && Is(known, "WireProtocolAttribute"));

    /// <summary>Tells whether a class is an actor that keeps its state.</summary>
    public static bool IsStateful(INamedTypeSymbol? type) => type is not null && type.AllInterfaces.Any(face => Is(face, "IStateful"));

    public static bool IsActor(INamedTypeSymbol? type) => type is not null && type.AllInterfaces.Any(face => Is(face, "IActor"));

    /// <summary>Tells whether a message is known to be a request that only reads.</summary>
    public static bool IsQuestion(ITypeSymbol? message) => message is not null && message.AllInterfaces.Any(face => Is(face, "IQuestion"));

    /// <summary>Finds the name of the stream that a union of events is for, if it is one.</summary>
    public static string? StreamOf(ITypeSymbol type) =>
        type.GetAttributes().Where(attribute => attribute.AttributeClass is { } known && Is(known, "EventStreamAttribute"))
            .Select(attribute => attribute.ConstructorArguments.FirstOrDefault().Value as string).FirstOrDefault();

    /// <summary>Tells whether an interface says that an actor's state is worked out from events.</summary>
    public static bool IsProjection(INamedTypeSymbol face) => face.Arity == 2 && IsNamed(face, "IProjection");

    /// <summary>Tells whether an interface says that an actor does something on events.</summary>
    public static bool IsReaction(INamedTypeSymbol face) => face.Arity == 2 && IsNamed(face, "IReaction");

    /// <summary>Finds the unions of events that an actor says it publishes.</summary>
    public static IEnumerable<ITypeSymbol> PublishedBy(INamedTypeSymbol type) =>
        type.AllInterfaces.Where(face => Is(face, "IPublisher")).Select(face => face.TypeArguments[0]);

    /// <summary>Finds the type of the keys that a protocol or stream was marked with.</summary>
    /// <param name="type">The union.</param>
    /// <param name="attribute">Which mark, by its name.</param>
    public static ITypeSymbol? KeyOf(ITypeSymbol type, string attribute) =>
        type.GetAttributes().Select(each => each.AttributeClass).FirstOrDefault(known => known is not null && Is(known, attribute))?.TypeArguments[0];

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
    public static bool IsRun(IMethodSymbol method) => method.Name == "Run" && Is(method.ContainingType, "IActorContext");

    /// <summary>Tells whether a method starts a timer that ends with the actor.</summary>
    public static bool IsSchedule(IMethodSymbol method) => method.Name == "Schedule" && Is(method.ContainingType, "IActorContext");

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
