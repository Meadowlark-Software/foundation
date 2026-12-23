using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Finds what a record holds, and what it was before.</summary>
/// <remarks>Static: pure functions of a symbol.</remarks>
internal static class RecordSymbols
{
    /// <summary>Finds the fields and properties of a record and those it derives from.</summary>
    public static IEnumerable<ISymbol> Held(INamedTypeSymbol record)
    {
        for (var each = record; each is { SpecialType: SpecialType.None }; each = each.BaseType)
        {
            foreach (var member in each.GetMembers().Where(member => member is IFieldSymbol or IPropertySymbol && !member.IsStatic && !member.IsImplicitlyDeclared))
            {
                yield return member;
            }
        }
    }

    // Another assembly's property does not show whether it is computed, but one that can be set is not.
    public static bool HoldsAValue(ISymbol member) => member switch
    {
        IPropertySymbol property => property.SetMethod is not null || Mutability.BackingFieldOf(property) is not null,
        _ => true,
    };

    /// <summary>Finds the records that one took the place of, the latest first.</summary>
    /// <returns>None for a record that is as it always was, or <see langword="null"/> if they are not one before the other.</returns>
    public static IReadOnlyList<INamedTypeSymbol>? VersionsBefore(INamedTypeSymbol record)
    {
        var versions = new List<INamedTypeSymbol>();
        var known = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default) { record };
        var current = record;
        while (true)
        {
            var faces = current.AllInterfaces.Where(ActorTypes.IsUpgradedFrom).ToList();
            if (faces.Count == 0)
            {
                return versions;
            }

            if (faces.Count > 1
                || !SymbolEqualityComparer.Default.Equals(faces[0].TypeArguments[1], current)
                || faces[0].TypeArguments[0] is not INamedTypeSymbol { IsRecord: true } old
                || !known.Add(old))
            {
                return null;
            }

            versions.Add(old);
            current = old;
        }
    }
}
