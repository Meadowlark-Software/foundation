using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Reports what can change in an actor that keeps its state, but is no part of that state, and in one that is found by key and keeps none.</summary>
/// <remarks>One that is only spawned lives as long as whoever spawned it, and is left alone.</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnsavedAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [ActorDiagnostics.Unsaved];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(Check, SymbolKind.Field, SymbolKind.Property);
    }

    private static void Check(SymbolAnalysisContext context)
    {
        // An automatic property holds its value in a field that is not itself visited, and is reported by its own name.
        var member = context.Symbol;
        var type = member.ContainingType;
        var field = member as IFieldSymbol ?? Mutability.BackingFieldOf((IPropertySymbol)member);
        if (field is null || field.IsStatic || !Mutability.CanChange(field) || !(RoleFaces.IsStateful(type) || IsFoundByKey(type)) || WritesOwnState(type))
        {
            return;
        }

        var isState = type.AllInterfaces
            .Where(face => ActorTypes.Is(face, "IStateful"))
            .SelectMany(face => face.GetMembers("State"))
            .Any(state => SymbolEqualityComparer.Default.Equals(type.FindImplementationForInterfaceMember(state), member));
        if (!isState && !ActorTypes.IsNotSaved(member))
        {
            context.ReportDiagnostic(Diagnostic.Create(ActorDiagnostics.Unsaved, member.Locations[0], member.Name, HasState(type) ? "move it into State" : "keep it in a State, by being an ISavedActor<TMessage, TState>"));
        }
    }

    // A reaction that takes no messages is saved, but has nothing to move it into.
    private static bool HasState(INamedTypeSymbol type) =>
        RoleFaces.IsStateful(type) && !type.AllInterfaces.Any(face => ActorTypes.IsNamed(face, "IStandaloneReaction"));

    private static bool IsFoundByKey(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(face => ActorTypes.Is(face, "IActorRole") && face.TypeArguments[0] is INamedTypeSymbol protocol && ActorTypes.HasKind(protocol));

    // Such an actor may save whatever it likes. The generator's own implementation is told apart by its file.
    private static bool WritesOwnState(INamedTypeSymbol type) => type.AllInterfaces
        .Where(face => face.Name == "IStateful" && face.Arity == 0)
        .SelectMany(face => face.GetMembers())
        .Select(type.FindImplementationForInterfaceMember)
        .Any(member => member is not null && member.DeclaringSyntaxReferences.Any(
            reference => !reference.SyntaxTree.FilePath.EndsWith(".State.g.cs", System.StringComparison.Ordinal)));
}
