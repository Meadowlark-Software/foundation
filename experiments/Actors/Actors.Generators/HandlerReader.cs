using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Reads an actor's <c>Handle</c> methods, and finds what is wrong with one.</summary>
/// <remarks>Static: pure functions of the symbol.</remarks>
internal static class HandlerReader
{
    public static Handler Read(IMethodSymbol method) => new(
        Case: method.Parameters[0].Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
        Extras: new EquatableArray<string>([.. method.Parameters.Skip(1).Select(parameter => ExtraOf(parameter.Type))]),
        IsAsync: IsValueTask(method.ReturnType),
        ReturnsReply: Returned(method) is not null);

    /// <param name="method">The handler.</param>
    /// <param name="role">The actor's role.</param>
    /// <param name="given">The union of events that the actor is given, if any.</param>
    /// <returns>What is wrong with its signature, or <see langword="null"/>.</returns>
    public static string? Problem(IMethodSymbol method, ActorRole role, ITypeSymbol? given)
    {
        if (method.IsGenericMethod)
        {
            return "must not be generic";
        }

        if (method.Parameters.Length == 0 || method.Parameters.Any(parameter => parameter.RefKind != RefKind.None))
        {
            return "must take the message first, and everything by value";
        }

        return WaitProblem(method) ?? ExtrasProblem(method, role, given) ?? ReplyProblem(method);
    }

    /// <summary>Finds why nobody could wait for a handler to be done.</summary>
    public static string? WaitProblem(IMethodSymbol method) => method switch
    {
        { IsAsync: true, ReturnsVoid: true } => "is async, but returns void, so its message would count as handled while it still runs; return ValueTask",
        { ReturnType: INamedTypeSymbol { Name: "Task", ContainingNamespace: var home } task } when home.ToDisplayString() == "System.Threading.Tasks" =>
            task.Arity == 0 ? "must return ValueTask, not Task" : $"must return ValueTask<{task.TypeArguments[0].Name}>, not Task<{task.TypeArguments[0].Name}>",
        _ => null,
    };

    private static string? ExtrasProblem(IMethodSymbol method, ActorRole role, ITypeSymbol? given)
    {
        var message = method.Parameters[0].Type;
        var isEvent = SymbolEqualityComparer.Default.Equals(message, given);
        var extras = method.Parameters.Skip(1).Select(parameter => parameter.Type).ToList();

        // A projection's is reported for what it would do with one.
        if (extras.FirstOrDefault(type => ExtraOf(type) == Handler.Context && !role.IsContext(type) && !(role.Sort == ActorSort.Projection && ActorTypes.IsContext(type))) is { } wrong)
        {
            string[] allowed = [.. isEvent ? ["an EventInfo<TKey>"] : new[] { "an IReplyTo<TReply> or Asker<TReply>" }, .. role.ContextName is { } context ? new[] { context } : []];
            return $"may take {string.Join(", and ", allowed)}, after the {(isEvent ? "event" : "message")}, but takes {wrong.ToDisplayString()}";
        }

        if (extras.FirstOrDefault(type => ExtraOf(type) == Handler.EventInfo) is { } info)
        {
            if (!isEvent)
            {
                return $"takes an EventInfo<TKey>, which is known only of the events that a projection or reaction reads, but {message.Name} is a message";
            }

            if (ActorTypes.InfoProblem(info, message) is { } problem)
            {
                return problem;
            }
        }

        if (extras.Any(type => ExtraOf(type) == Handler.Asker) && role.Sort != ActorSort.Saved)
        {
            return "takes an Asker<TReply>, which is to be kept in the actor's state, but only an ISavedActor<TMessage, TState> can; take an IReplyTo<TReply>";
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

    private static bool IsValueTask(ITypeSymbol type) =>
        type.Name == "ValueTask" && type.ContainingNamespace?.ToDisplayString() == "System.Threading.Tasks";
}
