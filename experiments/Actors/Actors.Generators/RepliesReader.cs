using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Reads an actor's <c>HandleReply</c> methods, each for the reply to a request it sends.</summary>
/// <remarks>Static: pure functions of the symbol.</remarks>
internal static class RepliesReader
{
    public const string MethodName = "HandleReply";

    /// <returns>The model, or <see langword="null"/> when the class has no such method, or cannot be added to.</returns>
    public static RepliesModel? Read(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        var methods = type.GetMembers(MethodName).OfType<IMethodSymbol>().ToList();
        var actor = type.AllInterfaces.FirstOrDefault(face => ActorTypes.Is(face, "IActor"));
        if (methods.Count == 0 || actor is null || ActorReader.ClassProblem(type, cancellationToken) is not null)
        {
            return null;
        }

        var diagnostics = ImmutableArray.CreateBuilder<DiagnosticInfo>();
        var found = new List<ReplyMethod>();
        var wire = WireReader.ForReplies(type);
        foreach (var method in methods)
        {
            var kinds = KindsOf(method);
            var problem = ActorTypes.IsStateful(type)
                ? Problem(method, kinds, actor.TypeArguments[0])
                : "needs the actor to keep its state, as only such an actor can send";
            var read = problem is null ? kinds.Select(kind => Read(method, kind, wire)).ToList() : [];
            if (read.Any(each => found.Any(other => other.Kind == each.Kind && other.Request == each.Request)))
            {
                problem = $"for {method.Parameters[0].Type.ToDisplayString()} must be declared once, but is declared again here";
            }

            if (problem is not null)
            {
                diagnostics.Add(DiagnosticInfo.At(ActorDiagnostics.BadHandler, method.Locations[0], $"{MethodName} {problem}"));
            }

            found.AddRange(read);
        }

        // What cannot cross is reported where its protocol is declared.
        var isRight = diagnostics.Count == 0 && wire.IsRight;
        return new RepliesModel(
            Namespace: type.ContainingNamespace.IsGlobalNamespace ? string.Empty : type.ContainingNamespace.ToDisplayString(),
            Name: type.Name,
            Protocol: actor.TypeArguments[0].ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            Methods: new EquatableArray<ReplyMethod>(isRight ? [.. found] : []),
            Codecs: wire.Codecs,
            Diagnostics: new EquatableArray<DiagnosticInfo>(diagnostics.ToImmutable()));
    }

    private static ReplyMethod Read(IMethodSymbol method, (string Name, ITypeSymbol Key, INamedTypeSymbol Protocol) kind, WireReader wire)
    {
        var request = method.Parameters[0].Type;
        return new ReplyMethod(
            Kind: kind.Name,
            Request: request.Name,
            RequestWire: wire.Value(request, request.Name).Code,
            ReplyWire: wire.Value(ActorTypes.RepliesOf(request)[0], $"{request.Name}'s reply").Code,
            Extras: new EquatableArray<string>([.. method.Parameters.Skip(2)
                .Select(each => ActorTypes.Is(each.Type, "IActorContext") ? string.Empty : wire.Key(kind.Key, kind.Protocol, kind.Name).Code)]),
            IsAsync: !method.ReturnsVoid);
    }

    /// <summary>Finds the kinds that take a method's request, which are declared beside it.</summary>
    private static IReadOnlyList<(string Name, ITypeSymbol Key, INamedTypeSymbol Protocol)> KindsOf(IMethodSymbol method) =>
        method.Parameters.FirstOrDefault()?.Type is not INamedTypeSymbol { ContainingNamespace: { } beside } request
            ? []
            : [.. beside.GetTypeMembers()
                .Where(each => each.IsUnion && each.UnionCaseTypes.Contains(request, SymbolEqualityComparer.Default))
                .SelectMany(each => each.GetAttributes()
                    .Where(attribute => attribute.AttributeClass is { } known && ActorTypes.Is(known, "WireProtocolAttribute"))
                    .Where(attribute => attribute.ConstructorArguments.FirstOrDefault().Value is string)
                    .Select(attribute => ((string)attribute.ConstructorArguments[0].Value!, attribute.AttributeClass!.TypeArguments[0], each)))]; // Neither is null: both were just looked at.

    private static string? Problem(IMethodSymbol method, IReadOnlyList<(string Name, ITypeSymbol Key, INamedTypeSymbol Protocol)> kinds, ITypeSymbol own)
    {
        if (method.IsGenericMethod || method.Parameters.Length < 2 || method.Parameters.Any(parameter => parameter.RefKind != RefKind.None))
        {
            return "must take the request and its reply first, everything by value, and not be generic";
        }

        if (ActorReader.WaitProblem(method) is { } problem)
        {
            return problem;
        }

        if (!method.ReturnsVoid && method.ReturnType is not INamedTypeSymbol { Name: "ValueTask", Arity: 0 })
        {
            return "must return void or ValueTask, as nobody waits for what it returns";
        }

        var request = method.Parameters[0].Type;
        if (ActorTypes.RepliesOf(request) is not { Count: 1 } replies)
        {
            return $"must take a request first, but {request.Name} has no one reply; it must implement IRequest<TReply>";
        }

        if (!SymbolEqualityComparer.IncludeNullability.Equals(method.Parameters[1].Type, replies[0]))
        {
            return $"must take {request.Name}'s reply second, which is {replies[0].ToDisplayString()}, but takes {method.Parameters[1].Type.ToDisplayString()}";
        }

        return kinds.Count == 0
            ? $"is for {request.Name}, which must be a case of a wire protocol in its own namespace"
            : ExtrasProblem([.. method.Parameters.Skip(2).Select(parameter => parameter.Type)], kinds, own);
    }

    private static string? ExtrasProblem(
        IReadOnlyList<ITypeSymbol> extras, IReadOnlyList<(string Name, ITypeSymbol Key, INamedTypeSymbol Protocol)> kinds, ITypeSymbol own)
    {
        foreach (var extra in extras)
        {
            var isContext = extra is INamedTypeSymbol named && ActorTypes.Is(named, "IActorContext")
                && SymbolEqualityComparer.Default.Equals(named.TypeArguments[0], own);
            if (!isContext && !kinds.All(kind => SymbolEqualityComparer.Default.Equals(kind.Key, extra)))
            {
                return $"may take the {kinds[0].Key.Name} of the actor that replied and IActorContext<{own.Name}> after the reply, but takes {extra.ToDisplayString()}";
            }
        }

        return extras.Distinct(SymbolEqualityComparer.Default).Count() == extras.Count ? null : "must not take the same thing twice";
    }
}
