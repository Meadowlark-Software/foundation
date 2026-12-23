using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>
/// Writes each actor's <c>Receive</c>, a switch over its protocol's cases, a method per message for its address, and the
/// codecs of a protocol that crosses between processes and of a state that is saved, and how it is given its replies.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class ActorGenerator : IIncrementalGenerator
{
    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // Collected, as a partial class naming its role twice, or two actors of one protocol, would write a file twice.
        var actors = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax { BaseList: { } bases } && bases.Types.Any(IsRole),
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
                if (!actor.Publishes.IsEmpty)
                {
                    output.AddSource(FileName(actor.Namespace, actor.Name, "Publish"), PublisherWriter.Write(actor));
                }
            }
        });

        context.RegisterSourceOutput(
            actors.SelectMany(static (all, _) => all.Select(model => model?.Helpers).OfType<ActorHelpers>().Distinct()),
            static (output, helpers) => AddHelpers(output, helpers));

        var replies = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax { BaseList: { } bases } && bases.Types.Any(IsRole),
                static (found, cancellationToken) => found.SemanticModel.GetDeclaredSymbol(found.Node, cancellationToken) is INamedTypeSymbol type
                    ? RepliesReader.Read(type, cancellationToken)
                    : null)
            .Collect()
            .SelectMany(static (all, _) => all.OfType<RepliesModel>().Distinct());

        context.RegisterSourceOutput(replies, static (output, model) =>
        {
            Report(output, model.Diagnostics);
            if (!model.Methods.IsEmpty)
            {
                output.AddSource(FileName(model.Namespace, model.Name, "Replies"), RepliesWriter.Write(model));
            }
        });

        var states = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax { BaseList: { } bases } && bases.Types.Any(each => IsRole(each) || Names(each, "IStateful")),
                static (found, cancellationToken) => found.SemanticModel.GetDeclaredSymbol(found.Node, cancellationToken) is INamedTypeSymbol type
                    ? WireReader.ReadState(type, cancellationToken)
                    : null)
            .Collect()
            .SelectMany(static (all, _) => all.OfType<StateModel>().Distinct());

        context.RegisterSourceOutput(states, static (output, model) =>
        {
            Report(output, model.Diagnostics);
            if (model.Diagnostics.IsEmpty)
            {
                output.AddSource(FileName(model.Namespace, model.Name, "State"), WireSourceWriter.Write(model));
            }
        });

        var protocols = context.SyntaxProvider.ForAttributeWithMetadataName(
            ActorTypes.WireProtocolAttribute,
            static (_, _) => true,
            static (attributed, _) => WireReader.Read((INamedTypeSymbol)attributed.TargetSymbol, attributed.Attributes[0], WireSort.Protocol));
        var questions = context.SyntaxProvider.ForAttributeWithMetadataName(
            ActorTypes.ProjectionAttribute,
            static (_, _) => true,
            static (attributed, _) => WireReader.Read((INamedTypeSymbol)attributed.TargetSymbol, attributed.Attributes[0], WireSort.Projection));
        var streams = context.SyntaxProvider.ForAttributeWithMetadataName(
            ActorTypes.EventStreamAttribute,
            static (_, _) => true,
            static (attributed, _) => WireReader.Read((INamedTypeSymbol)attributed.TargetSymbol, attributed.Attributes[0], WireSort.Stream));

        // A stream's events have no address, so no methods are written for them.
        context.RegisterSourceOutput(streams, static (output, model) =>
        {
            if (model is not null)
            {
                Report(output, model.Diagnostics);
                if (!model.Codecs.IsEmpty)
                {
                    output.AddSource(FileName(model.Helpers.Namespace, model.Helpers.Name, "Stream"), WireSourceWriter.Write(model));
                }
            }
        });

        context.RegisterSourceOutput(protocols, static (output, model) => AddProtocol(output, model));
        context.RegisterSourceOutput(questions, static (output, model) => AddProtocol(output, model));

        var reactions = actors.SelectMany(static (all, _) => all.OfType<ActorModel>().Where(model => model.Actor?.Sort == ActorSort.Reaction).Distinct());
        var shapes = ShapesOf(protocols).Combine(ShapesOf(questions)).Select(static (both, _) => both.Left.AddRange(both.Right))
            .Combine(ShapesOf(streams)).Select(static (both, _) => both.Left.AddRange(both.Right))
            .Combine(states.Select(static (model, _) => model.Shapes).Collect()).Select(static (both, _) => both.Left.AddRange(both.Right))
            .Combine(reactions.Select(static (model, _) => model.Shapes).Collect()).Select(static (both, _) => both.Left.AddRange(both.Right));
        var recorded = context.AdditionalTextsProvider
            .Where(static file => System.IO.Path.GetFileName(file.Path) == Shapes.FileName)
            .Collect();
        var isServer = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue("build_property.ContinuousIntegrationBuild", out var value) && value == "true");

        context.RegisterSourceOutput(
            shapes.Combine(recorded).Combine(isServer),
            static (output, all) => ShapesOutput.Write(output, all.Left.Left, all.Left.Right.FirstOrDefault(), all.Right));
    }

    private static IncrementalValueProvider<ImmutableArray<EquatableArray<string>?>> ShapesOf(IncrementalValuesProvider<WireModel?> unions) =>
        unions.Collect().SelectMany(static (all, _) => all.OfType<WireModel>()).Select(static (model, _) => model.Shapes).Collect();

    private static bool IsRole(BaseTypeSyntax type) =>
        Names(type, "IActor") || Names(type, "ISavedActor") || Names(type, "IProjection") || Names(type, "IReaction");

    private static bool Names(BaseTypeSyntax type, string face)
    {
        var name = type.Type is QualifiedNameSyntax qualified ? qualified.Right : type.Type;
        return name is GenericNameSyntax generic && generic.Identifier.ValueText == face;
    }

    private static void Report(SourceProductionContext output, EquatableArray<DiagnosticInfo> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            output.ReportDiagnostic(diagnostic.ToDiagnostic());
        }
    }

    private static void AddProtocol(SourceProductionContext output, WireModel? model)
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
