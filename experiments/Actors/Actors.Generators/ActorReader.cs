using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Reads an actor's class into the model that what it needs is written from.</summary>
/// <remarks>Static: pure functions of the symbol.</remarks>
internal static class ActorReader
{
    /// <returns>The model, or <see langword="null"/> when the class is no actor, or writes its own Receive.</returns>
    public static ActorModel? Read(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        var (role, wrong) = ActorRole.Of(type);
        if ((role is null && wrong is null) || type.IsAbstract || type.GetMembers("Receive").Length > 0)
        {
            return null;
        }

        var location = type.Locations[0];
        var problem = ClassProblem(type, cancellationToken) ?? wrong;
        if (problem is not null || role is null)
        {
            return Refused(location, problem!); // Not null when there is no role.
        }

        if (role.Protocol is not (null or INamedTypeSymbol { IsUnion: true }))
        {
            return Refused(location, $"must have a union as its protocol, but has {role.Protocol.ToDisplayString()}");
        }

        var diagnostics = ImmutableArray.CreateBuilder<DiagnosticInfo>();
        var protocol = (INamedTypeSymbol?)role.Protocol;
        var cases = protocol?.UnionCaseTypes ?? [];
        var given = RoleFaces.ReadBy(type);
        var handlers = new Dictionary<ITypeSymbol, Handler>(SymbolEqualityComparer.Default);
        foreach (var method in type.GetMembers("Handle").OfType<IMethodSymbol>())
        {
            ReadHandler(method, (role, given), cases, handlers, diagnostics);
        }

        foreach (var uncalled in type.GetMembers("OnSignal").Where(method => !SymbolEqualityComparer.Default.Equals(method, HandlerOfSignals(type))))
        {
            // Its default does nothing, so the compiler does not miss it.
            diagnostics.Add(DiagnosticInfo.At(ActorDiagnostics.BadHandler, uncalled.Locations[0], role.Protocol is not null && role.ContextName is { } context
                ? $"OnSignal is never called, unless it is declared as 'public ValueTask OnSignal(Signal signal, {context} context)'"
                : "OnSignal is never called, as only an ISavedActor<TMessage, TState> or IActor<TMessage> is told of signals"));
        }

        // One whose handler is wrong is told that already.
        var handled = type.GetMembers("Handle").OfType<IMethodSymbol>().Select(method => method.Parameters.FirstOrDefault()?.Type).ToList();
        foreach (var missing in (given is null || ActorTypes.StreamOf(given) is null ? cases : cases.Insert(0, given)).Where(each => !handled.Contains(each, SymbolEqualityComparer.Default)))
        {
            diagnostics.Add(DiagnosticInfo.At(ActorDiagnostics.MissingHandler, location, missing.ToDisplayString()));
        }

        var kind = WireReader.ForReplies(type);
        var reader = EventReaderReader.Read(type, role, given is not null && handlers.TryGetValue(given, out var own) ? own : null, (kind, diagnostics));
        var actor = new ActorClass(
            Namespace: type.ContainingNamespace.IsGlobalNamespace ? string.Empty : type.ContainingNamespace.ToDisplayString(),
            Name: type.Name,
            Protocol: role.ProtocolName,
            Handlers: new EquatableArray<Handler>([.. cases.Where(handlers.ContainsKey).Select(each => handlers[each])]))
        {
            Sort = role.Sort,
            Reads = reader,
            Publishes = new EquatableArray<string>([.. PublisherReader.Read(type, protocol, diagnostics)]),
        };
        diagnostics.AddRange(kind.Diagnostics);
        return new ActorModel(actor, HelpersFor(protocol, type.ContainingAssembly), new EquatableArray<DiagnosticInfo>(diagnostics.ToImmutable()))
        {
            Shapes = role.Sort == ActorSort.Reaction && diagnostics.Count == 0 ? kind.Shapes : null,
        };
    }

    public static string? ClassProblem(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        var isPartial = type.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax(cancellationToken))
            .OfType<ClassDeclarationSyntax>()
            .Any(declaration => declaration.Modifiers.Any(SyntaxKind.PartialKeyword));
        if (!isPartial)
        {
            return "must be partial, so its Receive can be generated";
        }

        if (type.ContainingType is not null)
        {
            return "must not be nested in another type";
        }

        return type.TypeParameters.Length > 0 ? "must not be generic" : null;
    }

    private static ISymbol? HandlerOfSignals(INamedTypeSymbol type) =>
        type.AllInterfaces.SelectMany(face => face.GetMembers("OnSignal")).Select(type.FindImplementationForInterfaceMember).FirstOrDefault();

    // A wire protocol gets its helpers where it is declared, so its clients have them without the actor.
    private static ActorHelpers? HelpersFor(INamedTypeSymbol? protocol, IAssemblySymbol assembly) =>
        protocol is not null && SymbolEqualityComparer.Default.Equals(protocol.ContainingAssembly, assembly) && !ActorTypes.HasKind(protocol)
            ? HelpersReader.Read(protocol)
            : null;

    private static void ReadHandler(
        IMethodSymbol method,
        (ActorRole Role, ITypeSymbol? Given) actor,
        ImmutableArray<ITypeSymbol> cases,
        Dictionary<ITypeSymbol, Handler> handlers,
        ImmutableArray<DiagnosticInfo>.Builder diagnostics)
    {
        var location = method.Locations[0];
        if (HandlerReader.Problem(method, actor.Role, actor.Given) is { } problem)
        {
            diagnostics.Add(DiagnosticInfo.At(ActorDiagnostics.BadHandler, location, "Handle " + problem));
            return;
        }

        var message = method.Parameters[0].Type;
        if (!cases.Contains(message, SymbolEqualityComparer.Default) && !SymbolEqualityComparer.Default.Equals(message, actor.Given))
        {
            diagnostics.Add(DiagnosticInfo.At(ActorDiagnostics.NotACase, location, message.ToDisplayString()));
            return;
        }

        if (handlers.ContainsKey(message))
        {
            diagnostics.Add(DiagnosticInfo.At(
                ActorDiagnostics.BadHandler, location, $"Handle for {message.ToDisplayString()} must be declared once, but is declared again here"));
            return;
        }

        handlers.Add(message, HandlerReader.Read(method));
    }

    private static ActorModel Refused(Location location, string problem) =>
        new(null, null, new EquatableArray<DiagnosticInfo>([DiagnosticInfo.At(ActorDiagnostics.CannotGenerate, location, problem)]));
}
