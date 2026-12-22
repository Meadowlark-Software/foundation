using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Reads a wire protocol, or an actor's state, into the codecs it needs, finding each type it holds.</summary>
internal sealed class WireReader
{
    private const string Values = "global::Meadowlark.Foundation.Actors.WireValues.";

    private readonly Dictionary<ITypeSymbol, string> _names = new(SymbolEqualityComparer.Default);
    private readonly SortedDictionary<int, WireCodec> _codecs = [];
    private readonly ImmutableArray<DiagnosticInfo>.Builder _diagnostics = ImmutableArray.CreateBuilder<DiagnosticInfo>();
    private readonly DiagnosticDescriptor _rule;
    private readonly Location _location;

    private WireReader(DiagnosticDescriptor rule, Location location)
    {
        _rule = rule;
        _location = location;
    }

    private bool IsState => _rule.Id == ActorDiagnostics.CannotSave.Id;

    public static WireModel? Read(INamedTypeSymbol protocol, AttributeData attribute)
    {
        if (attribute.ConstructorArguments.FirstOrDefault().Value is not string kind)
        {
            return null;
        }

        var reader = new WireReader(ActorDiagnostics.CannotCross, protocol.Locations[0]);
        List<WireRequest> requests = [];
        if (!protocol.IsUnion)
        {
            reader.Refuse($"{protocol.Name} must be a union to be a wire protocol");
        }
        else
        {
            reader.CheckKind(kind);
            reader.Codec(protocol, protocol.Name);
            requests = reader.Requests(protocol);
        }

        return new WireModel(
            Helpers: HelpersReader.Read(protocol),
            Kind: kind,
            Codecs: new EquatableArray<WireCodec>(reader._diagnostics.Count == 0 ? [.. reader._codecs.Values] : []),
            Requests: new EquatableArray<WireRequest>([.. requests]),
            Diagnostics: new EquatableArray<DiagnosticInfo>(reader._diagnostics.ToImmutable()));
    }

    /// <returns>The model, or <see langword="null"/> when the class keeps no state, or none can be generated for it.</returns>
    public static StateModel? ReadState(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        // A class that cannot be added to is told so by ACT003, or by the compiler, which finds no ReadState.
        var states = type.AllInterfaces.Where(face => ActorTypes.Is(face, "IStateful")).ToList();
        if (states.Count == 0 || WritesOwnState(type) || ActorReader.ClassProblem(type, cancellationToken) is not null)
        {
            return null;
        }

        var reader = new WireReader(ActorDiagnostics.CannotSave, type.Locations[0]);
        var state = states[0].TypeArguments[0];
        var wire = string.Empty;
        if (states.Count > 1)
        {
            reader.Refuse($"{type.Name} must keep one state, but implements IStateful<TState> {states.Count} times");
        }
        else
        {
            wire = reader.Value(state, $"{type.Name}'s state");
        }

        return new StateModel(
            Namespace: type.ContainingNamespace.IsGlobalNamespace ? string.Empty : type.ContainingNamespace.ToDisplayString(),
            Name: type.Name,
            State: state.ToDisplayString(ActorTypes.Qualified),
            Wire: wire,
            Codecs: new EquatableArray<WireCodec>([.. reader._codecs.Values]),
            Diagnostics: new EquatableArray<DiagnosticInfo>(reader._diagnostics.ToImmutable()));
    }

    private static bool WritesOwnState(INamedTypeSymbol type) => type.AllInterfaces
        .Where(face => face.Name == "IStateful" && face.Arity == 0)
        .SelectMany(face => face.GetMembers())
        .Any(member => type.FindImplementationForInterfaceMember(member) is not null);

    private void CheckKind(string kind)
    {
        if (kind.Length == 0 || !kind.All(each => each is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-'))
        {
            Refuse($"A kind's name must be lowercase letters, digits and hyphens, but was '{kind}'");
        }
    }

    /// <summary>Gives the expression for how a type is written, or refuses it, naming where it was found.</summary>
    private string Value(ITypeSymbol type, string where)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            return Values + "OptionalValue(" + Value(nullable.TypeArguments[0], where) + ")";
        }

        if (type.IsReferenceType && type.NullableAnnotation == NullableAnnotation.Annotated)
        {
            return Values + "Optional(" + Value(type.WithNullableAnnotation(NullableAnnotation.NotAnnotated), where) + ")";
        }

        if (Primitive(type) is { } primitive)
        {
            return Values + primitive;
        }

        if (type is not INamedTypeSymbol named)
        {
            return Refuse(type, where);
        }

        if (named.TypeKind == TypeKind.Enum)
        {
            return Values + "Enum<" + named.ToDisplayString(ActorTypes.Qualified) + ">()";
        }

        if (ActorTypes.Is(named, "IReplyTo") && !IsState)
        {
            Refuse($"{where} is a reply channel, which a message does not carry; implement IRequest<{named.TypeArguments[0].Name}>, and return the reply from the handler");
            return string.Empty;
        }

        if (named.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IReadOnlyList_T)
        {
            return Values + "List(" + Value(named.TypeArguments[0], where) + ")";
        }

        return named.IsUnion || named.IsRecord ? Codec(named, where) : Refuse(named, where);
    }

    private string Codec(INamedTypeSymbol type, string where)
    {
        if (!_names.TryGetValue(type, out var name))
        {
            // Named before its members are read, as one may hold the type itself.
            var index = _names.Count;
            name = type.Name + "Wire" + index;
            _names.Add(type, name);
            var members = type.IsUnion ? Cases(type) : Properties(type, where);
            _codecs.Add(index, new WireCodec(
                Name: name,
                Type: type.ToDisplayString(ActorTypes.Qualified),
                IsUnion: type.IsUnion,
                Members: new EquatableArray<WireMember>([.. members])));
        }

        return "new " + name + "()";
    }

    private List<WireRequest> Requests(INamedTypeSymbol protocol)
    {
        var requests = new List<WireRequest>();
        foreach (var each in protocol.UnionCaseTypes)
        {
            var replies = ActorTypes.RepliesOf(each);
            if (replies.Count > 1)
            {
                Refuse($"{each.Name} must have one reply, but implements IRequest<TReply> {replies.Count} times");
            }

            requests.AddRange(replies.Take(1).Select(reply => new WireRequest(
                each.ToDisplayString(ActorTypes.Qualified), reply.ToDisplayString(ActorTypes.Qualified), Value(reply, $"{each.Name}'s reply"))));
        }

        return requests;
    }

    private List<WireMember> Cases(INamedTypeSymbol union)
    {
        var members = new List<WireMember>();
        foreach (var each in union.UnionCaseTypes)
        {
            if (members.Any(member => member.WireName == each.Name))
            {
                Refuse($"{union.Name} has two cases named {each.Name}, which could not be told apart in another process");
            }

            members.Add(new WireMember(each.Name, each.ToDisplayString(ActorTypes.Qualified), Value(each, $"{union.Name}'s case {each.Name}")));
        }

        return members;
    }

    private List<WireMember> Properties(INamedTypeSymbol record, string where)
    {
        var members = new List<WireMember>();
        var properties = record.GetMembers().OfType<IPropertySymbol>()
            .Where(property => property.DeclaredAccessibility == Accessibility.Public && !property.IsStatic)
            .ToList();
        if (ActorTypes.OnlyConstructor(record) is not { } constructor)
        {
            Refuse($"{where} is {record.ToDisplayString()}, which is not a positional record with one public constructor");
            return members;
        }

        foreach (var parameter in constructor.Parameters)
        {
            if (properties.All(property => property.Name != parameter.Name))
            {
                Refuse($"{record.Name}'s constructor takes '{parameter.Name}', which no public property gives back");
                continue;
            }

            members.Add(new WireMember(
                ActorTypes.CamelCase(parameter.Name), parameter.Name, Value(parameter.Type, $"{record.Name}.{parameter.Name}")));
        }

        foreach (var lost in properties.Where(property => property.SetMethod is not null && members.All(member => member.Source != property.Name)))
        {
            Refuse($"{record.Name}.{lost.Name} is not a constructor parameter, so its value would be lost");
        }

        return members;
    }

    private static string? Primitive(ITypeSymbol type) => type.SpecialType switch
    {
        SpecialType.System_String => "OfString",
        SpecialType.System_Boolean => "OfBoolean",
        SpecialType.System_Int32 => "OfInt32",
        SpecialType.System_Int64 => "OfInt64",
        SpecialType.System_Double => "OfDouble",
        SpecialType.System_Decimal => "OfDecimal",
        _ => type.ToDisplayString() switch
        {
            "System.Guid" => "OfGuid",
            "System.DateTimeOffset" => "OfDateTimeOffset",
            "System.TimeSpan" => "OfTimeSpan",
            _ => null,
        },
    };

    private string Refuse(ITypeSymbol type, string where)
    {
        Refuse($"{where} is {type.ToDisplayString()}, which cannot {(IsState ? "be saved" : "cross between processes")}; use primitives, enums, "
            + $"positional records, unions or IReadOnlyList<T>, and an actor's key rather than its address");
        return string.Empty;
    }

    private void Refuse(string problem) => _diagnostics.Add(DiagnosticInfo.At(_rule, _location, problem));
}
