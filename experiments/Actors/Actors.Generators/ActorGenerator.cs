using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>
/// Writes each actor's <c>Receive</c>, a switch over its protocol's cases, a method per message for its address, and the
/// codecs of a protocol that crosses between processes.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class ActorGenerator : IIncrementalGenerator
{
    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // Collected, as a partial class naming IActor twice, or two actors of one protocol, would write a file twice.
        var actors = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax { BaseList: { } bases } && bases.Types.Any(NamesActor),
                static (found, cancellationToken) => found.SemanticModel.GetDeclaredSymbol(found.Node, cancellationToken) is INamedTypeSymbol type
                    ? ActorReader.Read(type, cancellationToken)
                    : null)
            .Collect();

        context.RegisterSourceOutput(actors.SelectMany(static (all, _) => all.OfType<ActorModel>().Distinct()), static (output, model) =>
        {
            Report(output, model.Diagnostics);
            if (model.Actor is { } actor)
            {
                output.AddSource(FileName(actor.Namespace, actor.Name, "Receive"), ReceiveWriter.Write(actor));
            }
        });

        context.RegisterSourceOutput(
            actors.SelectMany(static (all, _) => all.Select(model => model?.Helpers).OfType<ActorHelpers>().Distinct()),
            static (output, helpers) => AddHelpers(output, helpers));

        var protocols = context.SyntaxProvider.ForAttributeWithMetadataName(
            ActorTypes.WireProtocolAttribute,
            static (_, _) => true,
            static (attributed, _) => WireReader.Read((INamedTypeSymbol)attributed.TargetSymbol, attributed.Attributes[0]));

        context.RegisterSourceOutput(protocols, static (output, model) =>
        {
            if (model is null)
            {
                return;
            }

            Report(output, model.Diagnostics);
            AddHelpers(output, model.Helpers);
            if (!model.Codecs.IsEmpty)
            {
                output.AddSource(FileName(model.Helpers.Namespace, model.Helpers.Name, "Wire"), WireSourceWriter.Write(model));
            }
        });
    }

    private static bool NamesActor(BaseTypeSyntax type)
    {
        var name = type.Type is QualifiedNameSyntax qualified ? qualified.Right : type.Type;
        return name is GenericNameSyntax { Identifier.ValueText: "IActor" };
    }

    private static void Report(SourceProductionContext output, EquatableArray<DiagnosticInfo> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            output.ReportDiagnostic(diagnostic.ToDiagnostic());
        }
    }

    private static void AddHelpers(SourceProductionContext output, ActorHelpers helpers)
    {
        if (!helpers.Cases.IsEmpty)
        {
            output.AddSource(FileName(helpers.Namespace, helpers.Name, "Extensions"), HelpersWriter.Write(helpers));
        }
    }

    private static string FileName(string @namespace, string name, string part) =>
        (@namespace.Length == 0 ? name : @namespace + "." + name) + "." + part + ".g.cs";
}
