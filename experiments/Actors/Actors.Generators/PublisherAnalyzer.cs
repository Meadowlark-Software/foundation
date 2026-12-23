using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Reports events that more than one class of actor publishes, and those published without saying so.</summary>
/// <remarks>It sees one project. That another publishes to the same stream, it does not know.</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PublisherAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [ActorDiagnostics.BadPublisher];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        var publishers = new ConcurrentBag<(ITypeSymbol Event, INamedTypeSymbol Actor)>();
        context.RegisterSymbolAction(
            found =>
            {
                var type = (INamedTypeSymbol)found.Symbol;
                if (type.TypeKind == TypeKind.Class && !type.IsAbstract)
                {
                    foreach (var published in ActorTypes.PublishedBy(type))
                    {
                        publishers.Add((published, type));
                    }
                }
            },
            SymbolKind.NamedType);
        context.RegisterOperationAction(CheckCall, OperationKind.Invocation);
        context.RegisterCompilationEndAction(end =>
        {
            foreach (var same in publishers.GroupBy<(ITypeSymbol Event, INamedTypeSymbol Actor), ITypeSymbol>(each => each.Event, SymbolEqualityComparer.Default))
            {
                var actors = same.Select(each => each.Actor).OrderBy(actor => actor.ToDisplayString(), System.StringComparer.Ordinal).ToList();
                foreach (var actor in actors.Skip(1))
                {
                    end.ReportDiagnostic(Diagnostic.Create(
                        ActorDiagnostics.BadPublisher,
                        actor.Locations[0],
                        $"{actor.Name} publishes {same.Key.Name}, but so does {actors[0].Name}, and events of two actors about one key have no order; send one of them a message to publish it, or make a second stream"));
                }
            }
        });
    }

    private static void CheckCall(OperationAnalysisContext context)
    {
        var call = (IInvocationOperation)context.Operation;
        if (call.TargetMethod.Name == "Publish" && ActorTypes.Is(call.TargetMethod.ContainingType, "IActorContext"))
        {
            var published = call.TargetMethod.TypeArguments[0].Name;
            context.ReportDiagnostic(Diagnostic.Create(
                ActorDiagnostics.BadPublisher,
                call.Syntax.GetLocation(),
                $"This publishes {published} without saying so; implement IPublisher<{published}>, and call Publish with only the event"));
        }
    }
}
