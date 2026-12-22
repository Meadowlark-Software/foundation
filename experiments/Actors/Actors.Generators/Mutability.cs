using System.Linq;
using Microsoft.CodeAnalysis;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Judges whether a member of an actor can change after it is constructed.</summary>
/// <remarks>Static: pure functions of a symbol. It cannot see into a type of the actor's own, which is taken not to change.</remarks>
internal static class Mutability
{
    public static bool CanChange(IFieldSymbol field) =>
        !field.IsConst && (!field.IsReadOnly || IsCollection(field.Type));

    /// <summary>Finds where an automatic property holds its value, which one that is computed does not have.</summary>
    public static IFieldSymbol? BackingFieldOf(IPropertySymbol property) => property.ContainingType.GetMembers()
        .OfType<IFieldSymbol>()
        .FirstOrDefault(field => SymbolEqualityComparer.Default.Equals(field.AssociatedSymbol, property));

    /// <summary>Tells whether work beside the actor can use a member: one that is set once, to what is safe to share.</summary>
    public static bool IsSafeToShare(ISymbol member) => member switch
    {
        IFieldSymbol field => field.IsConst || (field.IsReadOnly && (!IsCollection(field.Type) || IsConcurrent(field.Type))),
        IPropertySymbol { SetMethod: null } property => BackingFieldOf(property) is { } field && IsSafeToShare(field),
        _ => false,
    };

    // An interface such as IReadOnlyList is taken at its word.
    private static bool IsCollection(ITypeSymbol type)
    {
        var @namespace = type.ContainingNamespace?.ToDisplayString();
        return type.TypeKind == TypeKind.Array
            || (@namespace is not ("System.Collections.Immutable" or "System.Collections.Frozen" or "System.Collections.ObjectModel")
                && type.SpecialType != SpecialType.System_String
                && (IsCollectionFace(type) || type.AllInterfaces.Any(IsCollectionFace)));
    }

    private static bool IsCollectionFace(ITypeSymbol type) =>
        type.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_ICollection_T
        || type.ToDisplayString() == "System.Collections.ICollection";

    private static bool IsConcurrent(ITypeSymbol type) =>
        type.ContainingNamespace?.ToDisplayString() == "System.Collections.Concurrent";
}
