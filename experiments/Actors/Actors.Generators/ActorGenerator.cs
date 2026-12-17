using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Writes the <c>Receive</c> of each <c>[Actor]</c> class, a switch over its protocol's cases.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class ActorGenerator : IIncrementalGenerator
{
    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var actors = context.SyntaxProvider.ForAttributeWithMetadataName(
            "Meadowlark.Foundation.Actors.ActorAttribute",
            static (node, _) => node is ClassDeclarationSyntax,
            static (attributed, cancellationToken) => ActorReader.Read((INamedTypeSymbol)attributed.TargetSymbol, cancellationToken));

        context.RegisterSourceOutput(actors, static (output, model) =>
        {
            foreach (var diagnostic in model.Diagnostics)
            {
                output.ReportDiagnostic(diagnostic.ToDiagnostic());
            }

            if (model.Actor is { } actor)
            {
                var hint = actor.Namespace.Length == 0 ? actor.Name : actor.Namespace + "." + actor.Name;
                output.AddSource(hint + ".Receive.g.cs", ReceiveWriter.Write(actor));
            }
        });
    }
}
