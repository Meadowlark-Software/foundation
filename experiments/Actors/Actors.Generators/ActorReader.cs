using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Reads a class implementing <c>IActor</c> into the model its Receive is written from.</summary>
/// <remarks>Static: pure functions of the symbol.</remarks>
internal static class ActorReader
{
    private static readonly SymbolDisplayFormat Qualified = SymbolDisplayFormat.FullyQualifiedFormat;

    /// <returns>The model, or <see langword="null"/> when the class is no actor, or writes its own Receive.</returns>
    public static ActorModel? Read(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        var protocols = type.AllInterfaces.Where(face => ActorTypes.Is(face, "IActor")).ToList();
        if (protocols.Count == 0 || type.IsAbstract || type.GetMembers("Receive").Length > 0)
        {
            return null;
        }

        var location = type.Locations[0];
        var problem = ClassProblem(type, cancellationToken);
        if (problem is not null)
        {
            return Refused(location, problem);
        }

        if (protocols.Count != 1)
        {
            return Refused(location, $"must implement IActor<TMessage> once, but implements it {protocols.Count} times");
        }

        if (protocols[0].TypeArguments[0] is not INamedTypeSymbol { IsUnion: true } protocol)
        {
            return Refused(location, $"must have a union as its protocol, but has {protocols[0].TypeArguments[0].ToDisplayString()}");
        }

        var diagnostics = ImmutableArray.CreateBuilder<DiagnosticInfo>();
        var cases = protocol.UnionCaseTypes;
        var handlers = new Dictionary<ITypeSymbol, Handler>(SymbolEqualityComparer.Default);
        foreach (var method in type.GetMembers("Handle").OfType<IMethodSymbol>())
        {
            ReadHandler(method, protocol, cases, handlers, diagnostics);
        }

        // Its default does nothing, so the compiler does not miss it.
        foreach (var uncalled in type.GetMembers("OnSignal").Where(method => !SymbolEqualityComparer.Default.Equals(method, HandlerOfSignals(type, protocols[0]))))
        {
            diagnostics.Add(DiagnosticInfo.At(
                ActorDiagnostics.BadHandler, uncalled.Locations[0], $"OnSignal is never called, unless it is declared as 'public ValueTask OnSignal(Signal signal, IActorContext<{protocol.Name}> context)'"));
        }

        // One whose handler is wrong is told that already.
        var handled = type.GetMembers("Handle").OfType<IMethodSymbol>().Select(method => method.Parameters.FirstOrDefault()?.Type).ToList();
        foreach (var missing in cases.Where(@case => !handled.Contains(@case, SymbolEqualityComparer.Default)))
        {
            diagnostics.Add(DiagnosticInfo.At(ActorDiagnostics.MissingHandler, location, missing.ToDisplayString()));
        }

        var reader = EventReaderReader.Read(type, protocol, diagnostics);
        var actor = new ActorClass(
            Namespace: type.ContainingNamespace.IsGlobalNamespace ? string.Empty : type.ContainingNamespace.ToDisplayString(),
            Name: type.Name,
            Protocol: protocol.ToDisplayString(Qualified),
            Handlers: new EquatableArray<Handler>([.. cases.Where(handlers.ContainsKey).Select(@case => handlers[@case])]))
        {
            Reads = reader,
            Publishes = new EquatableArray<string>([.. PublisherReader.Read(type, protocol, diagnostics)]),
        };
        return new ActorModel(actor, HelpersFor(protocol, type.ContainingAssembly), new EquatableArray<DiagnosticInfo>(diagnostics.ToImmutable()));
    }

    private static ISymbol? HandlerOfSignals(INamedTypeSymbol type, INamedTypeSymbol actor) =>
        actor.GetMembers("OnSignal").Select(type.FindImplementationForInterfaceMember).FirstOrDefault();

    // A wire protocol gets its helpers where it is declared, so its clients have them without the actor.
    private static ActorHelpers? HelpersFor(INamedTypeSymbol protocol, IAssemblySymbol assembly) =>
        SymbolEqualityComparer.Default.Equals(protocol.ContainingAssembly, assembly) && !ActorTypes.IsWireProtocol(protocol)
            ? HelpersReader.Read(protocol)
            : null;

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

    private static void ReadHandler(
        IMethodSymbol method,
        INamedTypeSymbol protocol,
        ImmutableArray<ITypeSymbol> cases,
        Dictionary<ITypeSymbol, Handler> handlers,
        ImmutableArray<DiagnosticInfo>.Builder diagnostics)
    {
        var location = method.Locations[0];
        var problem = SignatureProblem(method, protocol);
        if (problem is not null)
        {
            diagnostics.Add(DiagnosticInfo.At(ActorDiagnostics.BadHandler, location, "Handle " + problem));
            return;
        }

        var message = method.Parameters[0].Type;
        if (!cases.Contains(message, SymbolEqualityComparer.Default))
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

        handlers.Add(message, new Handler(
            Case: message.ToDisplayString(Qualified),
            Extras: new EquatableArray<string>([.. method.Parameters.Skip(1).Select(parameter => ExtraOf(parameter.Type))]),
            IsAsync: IsValueTask(method.ReturnType),
            ReturnsReply: Returned(method) is not null));
    }

    private static string? SignatureProblem(IMethodSymbol method, INamedTypeSymbol protocol)
    {
        if (method.IsGenericMethod)
        {
            return "must not be generic";
        }

        if (method.Parameters.Length == 0 || method.Parameters.Any(parameter => parameter.RefKind != RefKind.None))
        {
            return "must take the message first, and everything by value";
        }

        if (WaitProblem(method) is { } problem)
        {
            return problem;
        }

        return ExtrasProblem(method, protocol) ?? ReplyProblem(method);
    }

    /// <summary>Finds why nobody could wait for a handler to be done.</summary>
    public static string? WaitProblem(IMethodSymbol method) => method switch
    {
        { IsAsync: true, ReturnsVoid: true } => "is async, but returns void, so its message would count as handled while it still runs; return ValueTask",
        { ReturnType: INamedTypeSymbol { Name: "Task", ContainingNamespace: var home } task } when home.ToDisplayString() == "System.Threading.Tasks" =>
            task.Arity == 0 ? "must return ValueTask, not Task" : $"must return ValueTask<{task.TypeArguments[0].Name}>, not Task<{task.TypeArguments[0].Name}>",
        _ => null,
    };

    private static string? ExtrasProblem(IMethodSymbol method, INamedTypeSymbol protocol)
    {
        var extras = method.Parameters.Skip(1).Select(parameter => parameter.Type).ToList();
        var wrong = extras.FirstOrDefault(type => ExtraOf(type) == Handler.Context && !IsContextOf(type, protocol));
        if (wrong is not null)
        {
            return $"may take an IReplyTo<TReply> or Asker<TReply>, and IActorContext<{protocol.Name}>, after the message, but takes {wrong.ToDisplayString()}";
        }

        if (extras.FirstOrDefault(type => ExtraOf(type) == Handler.EventInfo) is { } info)
        {
            var message = method.Parameters[0].Type;
            if (!method.ContainingType.AllInterfaces.Any(face => (ActorTypes.IsProjection(face) || ActorTypes.IsReaction(face)) && SymbolEqualityComparer.Default.Equals(face.TypeArguments[0], message)))
            {
                return $"takes an EventInfo<TKey>, which is known only of the events that a projection or reaction reads, but {message.Name} is a message";
            }

            if (ActorTypes.InfoProblem(info, message) is { } problem)
            {
                return problem;
            }
        }

        if (extras.Any(type => ExtraOf(type) == Handler.Asker) && !ActorTypes.IsStateful(method.ContainingType))
        {
            return "takes an Asker<TReply>, which is to be kept in the actor's state, but the actor does not implement IStateful<TState>; take an IReplyTo<TReply>";
        }

        // Of the two ways to reply, one is enough.
        return extras.Select(type => IsReply(type) ? Handler.ReplyTo : ExtraOf(type)).Distinct().Count() == extras.Count ? null : "must not take the same thing twice";
    }

    // What is none of them counts as a context, and is then refused as a wrong one.
    private static string ExtraOf(ITypeSymbol type) =>
        new[] { Handler.ReplyTo, Handler.Asker, Handler.EventInfo }.FirstOrDefault(name => ActorTypes.Is(type, name)) ?? Handler.Context;

    private static bool IsReply(ITypeSymbol type) => ExtraOf(type) is Handler.ReplyTo or Handler.Asker;

    // A request is replied to by returning the reply, or by taking who to reply to, and nothing else is.
    private static string? ReplyProblem(IMethodSymbol method)
    {
        var message = method.Parameters[0].Type;
        var replies = ActorTypes.RepliesOf(message);
        var returned = Returned(method);
        var channel = method.Parameters.Skip(1).Select(parameter => parameter.Type).FirstOrDefault(IsReply);
        var given = returned ?? (channel as INamedTypeSymbol)?.TypeArguments[0];
        if (replies.Count == 0)
        {
            return given is null
                ? null
                : $"replies with {given.ToDisplayString()}, but {message.Name} has no reply; it must implement IRequest<{given.Name}>, or the handler return void or ValueTask";
        }

        if (replies.Count > 1)
        {
            return $"is for {message.Name}, which must have one reply, but implements IRequest<TReply> {replies.Count} times";
        }

        if (returned is not null && channel is not null)
        {
            return "must return the reply or take where to send it, but does both";
        }

        var reply = replies[0].ToDisplayString();
        return SymbolEqualityComparer.Default.Equals(given, replies[0])
            ? null
            : $"must return {message.Name}'s reply, as {reply} or ValueTask<{reply}>, or take an IReplyTo<{reply}> to pass on, or an Asker<{reply}> to keep in the state and reply later";
    }

    /// <summary>Finds what a handler returns, itself or in a task, if anything.</summary>
    private static ITypeSymbol? Returned(IMethodSymbol method) => method switch
    {
        { ReturnsVoid: true } => null,
        { ReturnType: INamedTypeSymbol { Arity: 1 } task } when IsValueTask(task) => task.TypeArguments[0],
        _ => IsValueTask(method.ReturnType) ? null : method.ReturnType,
    };

    private static bool IsContextOf(ITypeSymbol type, INamedTypeSymbol protocol) =>
        type is INamedTypeSymbol context
        && ActorTypes.Is(context, "IActorContext")
        && SymbolEqualityComparer.Default.Equals(context.TypeArguments[0], protocol);

    private static bool IsValueTask(ITypeSymbol type) =>
        type.Name == "ValueTask" && type.ContainingNamespace?.ToDisplayString() == "System.Threading.Tasks";

    private static ActorModel Refused(Location location, string problem) =>
        new(null, null, new EquatableArray<DiagnosticInfo>([DiagnosticInfo.At(ActorDiagnostics.CannotGenerate, location, problem)]));
}
