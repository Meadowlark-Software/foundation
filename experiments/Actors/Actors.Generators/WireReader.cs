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

    private static readonly WireType Nothing = new(string.Empty, string.Empty);

    private readonly HashSet<string> _shapes = new(StringComparer.Ordinal);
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

    /// <summary>Gets a value indicating whether all it was given can be written.</summary>
    public bool IsRight => _diagnostics.Count == 0;

    /// <summary>Gets a codec for each type it was given, and those they hold.</summary>
    public EquatableArray<WireCodec> Codecs => new([.. _codecs.Values]);

    /// <summary>Gets what it was given that cannot be written.</summary>
    public IEnumerable<DiagnosticInfo> Diagnostics => _diagnostics;

    /// <summary>Gets the lines that record what it was given, or <see langword="null"/> if any of it cannot be written.</summary>
    public EquatableArray<string>? Shapes => _diagnostics.Count == 0 ? new EquatableArray<string>([.. _shapes]) : null;

    private bool IsState => _rule.Id == ActorDiagnostics.CannotSave.Id;

    /// <summary>Makes one for the requests an actor sends and their replies.</summary>
    public static WireReader ForReplies(INamedTypeSymbol actor) => new(ActorDiagnostics.CannotCross, actor.Locations[0]);

    public static WireModel? Read(INamedTypeSymbol protocol, AttributeData attribute, WireSort sort)
    {
        if (attribute.ConstructorArguments.FirstOrDefault().Value is not string kind
            || attribute.AttributeClass is not { TypeArguments: { Length: 1 } arguments })
        {
            return null;
        }

        var reader = new WireReader(ActorDiagnostics.CannotCross, protocol.Locations[0]);
        List<WireRequest> requests = [];
        var isStream = sort == WireSort.Stream;
        var key = reader.Key(arguments[0], protocol, kind);
        if (!protocol.IsUnion)
        {
            reader.Refuse($"{protocol.Name} must be a union to be {(isStream ? "a stream of events" : "a wire protocol")}");
        }
        else
        {
            reader.CheckKind(kind);
            reader._shapes.Add($"{(isStream ? Generators.Shapes.Stream : Generators.Shapes.Kind)} {kind}: {reader.Codec(protocol, protocol.Name).Shape}");
            requests = reader.Requests(protocol, kind);
            foreach (var events in isStream ? [] : protocol.UnionCaseTypes.Where(each => ActorTypes.StreamOf(each) is not null))
            {
                reader.Refuse($"{protocol.Name} has {events.Name} as a case, but events are no messages; take it out, and have the actor be an IProjection or IReaction of {events.Name}");
            }

            foreach (var request in isStream ? protocol.UnionCaseTypes.Where(each => ActorTypes.RepliesOf(each).Count > 0) : [])
            {
                reader.Refuse($"{request.Name} is an event, which nobody replies to, but implements IRequest<TReply>");
            }
        }

        return new WireModel(
            Helpers: HelpersReader.Read(protocol),
            Kind: kind,
            Key: key,
            Codecs: new EquatableArray<WireCodec>(reader._diagnostics.Count == 0 ? [.. reader._codecs.Values] : []),
            Shapes: reader.Shapes,
            Requests: new EquatableArray<WireRequest>([.. requests]),
            Diagnostics: new EquatableArray<DiagnosticInfo>(reader._diagnostics.ToImmutable()))
        {
            Sort = sort,
        };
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
            var value = reader.Value(state, $"{type.Name}'s state");
            wire = value.Code;
            reader._shapes.Add($"{Generators.Shapes.State} {Label(type)}: {value.Shape}");
            if (type.AllInterfaces.FirstOrDefault(RoleFaces.IsProjection) is { } projection)
            {
                reader._shapes.Add($"{Generators.Shapes.Projection} {Label(type)}: {Fingerprint.Of(type, projection.TypeArguments[0], cancellationToken)}");
            }
        }

        return new StateModel(
            Namespace: type.ContainingNamespace.IsGlobalNamespace ? string.Empty : type.ContainingNamespace.ToDisplayString(),
            Name: type.Name,
            State: state.ToDisplayString(ActorTypes.Qualified),
            Wire: wire,
            Codecs: new EquatableArray<WireCodec>([.. reader._codecs.Values]),
            Shapes: reader.Shapes,
            Diagnostics: new EquatableArray<DiagnosticInfo>(reader._diagnostics.ToImmutable()));
    }

    private static bool WritesOwnState(INamedTypeSymbol type) => type.AllInterfaces
        .Where(face => face.Name == "IStateful" && face.Arity == 0)
        .SelectMany(face => face.GetMembers())
        .Any(member => type.FindImplementationForInterfaceMember(member) is not null);

    // A type as the record of shapes names it, without spaces, which separate it from its members.
    private static string Label(ITypeSymbol type) =>
        type.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString(ActorTypes.Qualified).Replace("global::", string.Empty).Replace(" ", string.Empty);

    // One line for each member, or one alone for a type with none.
    private void Record(string sort, ITypeSymbol type, IEnumerable<string> members) =>
        _shapes.UnionWith(members.DefaultIfEmpty(string.Empty).Select(member => $"{sort} {Label(type)}{member}"));

    private void CheckKind(string kind)
    {
        if (kind.Length == 0 || !kind.All(each => each is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-'))
        {
            Refuse($"A kind's name must be lowercase letters, digits and hyphens, but was '{kind}'");
        }
    }

    /// <summary>Gives the expression that makes the kind of a reaction with no protocol.</summary>
    /// <param name="mark">Its <c>ReactionAttribute</c>.</param>
    /// <param name="type">The reaction.</param>
    public string KindOf(AttributeData mark, INamedTypeSymbol type)
    {
        var kind = mark.ConstructorArguments.FirstOrDefault().Value as string ?? string.Empty;
        var key = Key(mark.AttributeClass!.TypeArguments[0], type, kind); // Not null, as it was found by its class.
        CheckKind(kind);
        _shapes.Add($"{Generators.Shapes.Kind} {kind}: none");
        return $"global::Meadowlark.Foundation.Actors.NoMessages.KindOf<{key.Shape}>(\"{kind}\", {key.Code})";
    }

    /// <summary>Gives the expression for how a kind's keys are written, and their type.</summary>
    /// <param name="type">The type of the keys.</param>
    /// <param name="owner">What they are declared for, to name if they are wrong.</param>
    /// <param name="kind">The kind's name.</param>
    public WireType Key(ITypeSymbol type, INamedTypeSymbol owner, string kind)
    {
        const string Keys = "global::Meadowlark.Foundation.Actors.ActorKeys.";
        var name = type.ToDisplayString(ActorTypes.Qualified);
        if (KeyPrimitive(type) is { } plain)
        {
            _shapes.Add($"{Generators.Shapes.Key} {kind}: {ActorTypes.CamelCase(plain.Substring("Of".Length))}");
            return new WireType(Keys + plain, name);
        }

        if (type is INamedTypeSymbol { IsRecord: true } record
            && ActorTypes.OnlyConstructor(record)?.Parameters is { Length: 1 } parameters
            && KeyPrimitive(parameters[0].Type) is { } wrapped
            && record.GetMembers(parameters[0].Name).OfType<IPropertySymbol>().Any()
            && record.GetMembers().OfType<IPropertySymbol>().All(property => property.Name == parameters[0].Name || property.IsStatic || property.SetMethod is null))
        {
            _shapes.Add($"{Generators.Shapes.Key} {kind}: {ActorTypes.CamelCase(wrapped.Substring("Of".Length))}");
            return new WireType($"{Keys}Of({Keys}{wrapped}, ({name} key) => key.{parameters[0].Name}, value => new {name}(value))", name);
        }

        Refuse($"{owner.Name}'s key is {type.ToDisplayString()}, which cannot name an actor; use a positional record of one string, Guid, int or long, or one of those");
        return Nothing;
    }

    private static string? KeyPrimitive(ITypeSymbol type) =>
        type.NullableAnnotation != NullableAnnotation.Annotated && Primitive(type) is ("OfString" or "OfGuid" or "OfInt32" or "OfInt64") and var known ? known : null;

    /// <summary>Gives the expression for how a type is written, or refuses it, naming where it was found.</summary>
    public WireType Value(ITypeSymbol type, string where)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            var value = Value(nullable.TypeArguments[0], where);
            return new WireType(Values + "OptionalValue(" + value.Code + ")", Generators.Shapes.OptionalOf(value.Shape));
        }

        if (type.IsReferenceType && type.NullableAnnotation == NullableAnnotation.Annotated)
        {
            var value = Value(type.WithNullableAnnotation(NullableAnnotation.NotAnnotated), where);
            return new WireType(Values + "Optional(" + value.Code + ")", Generators.Shapes.OptionalOf(value.Shape));
        }

        if (Primitive(type) is { } primitive)
        {
            return new WireType(Values + primitive, ActorTypes.CamelCase(primitive.Substring("Of".Length)));
        }

        if (type is not INamedTypeSymbol named)
        {
            return Refuse(type, where);
        }

        if (named.TypeKind == TypeKind.Enum)
        {
            Record(Generators.Shapes.Enum, named, named.GetMembers().OfType<IFieldSymbol>().Where(field => field.IsConst).Select(field => " " + field.Name));
            return new WireType(Values + "Enum<" + named.ToDisplayString(ActorTypes.Qualified) + ">()", Label(named));
        }

        if (ActorTypes.Is(named, "IReplyTo") && !IsState)
        {
            Refuse($"{where} is a reply channel, which a message does not carry; implement IRequest<{named.TypeArguments[0].Name}>, and return the reply from the handler");
            return Nothing;
        }

        if (named.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IReadOnlyList_T)
        {
            var item = Value(named.TypeArguments[0], where);
            return new WireType(Values + "List(" + item.Code + ")", Generators.Shapes.ListOf(item.Shape));
        }

        return named.IsUnion || named.IsRecord ? Codec(named, where) : Refuse(named, where);
    }

    private WireType Codec(INamedTypeSymbol type, string where)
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
                Members: new EquatableArray<WireMember>([.. members.Select(member => member.Member)]))
            {
                Upgrade = type.IsUnion ? null : Upgrade(type),
            });
            Record(type.IsUnion ? Generators.Shapes.Union : Generators.Shapes.Record, type, members.Select(member => " " + member.Member.WireName + ": " + member.Shape));
        }

        return new WireType("new " + name + "()", Label(type));
    }

    private WireUpgrade? Upgrade(INamedTypeSymbol record)
    {
        if (RecordSymbols.VersionsBefore(record) is not { } versions)
        {
            Refuse($"{record.Name} must be upgraded from one record that was not upgraded from it, as an IUpgradedFrom<{record.Name}V1, {record.Name}>");
            return null;
        }

        if (versions.Count == 0)
        {
            return null;
        }

        var wire = Codec(versions[0], $"{record.Name} before");
        _shapes.Add($"{Generators.Shapes.Upgrade} {Label(record)}: {wire.Shape}");
        return new WireUpgrade(versions.Count + 1, versions[0].WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(ActorTypes.Qualified), wire.Code);
    }

    private List<WireRequest> Requests(INamedTypeSymbol protocol, string kind)
    {
        var requests = new List<WireRequest>();
        foreach (var each in protocol.UnionCaseTypes)
        {
            var replies = ActorTypes.RepliesOf(each);
            if (replies.Count > 1)
            {
                Refuse($"{each.Name} must have one reply, but implements IRequest<TReply> {replies.Count} times");
            }

            foreach (var reply in replies.Take(1))
            {
                var wire = Value(reply, $"{each.Name}'s reply");
                requests.Add(new WireRequest(each.ToDisplayString(ActorTypes.Qualified), reply.ToDisplayString(ActorTypes.Qualified), wire.Code));
                _shapes.Add($"{Generators.Shapes.Reply} {kind} {each.Name}: {wire.Shape}");
            }
        }

        return requests;
    }

    private List<(WireMember Member, string Shape)> Cases(INamedTypeSymbol union)
    {
        var members = new List<(WireMember Member, string Shape)>();
        foreach (var each in union.UnionCaseTypes)
        {
            if (members.Any(member => member.Member.WireName == each.Name))
            {
                Refuse($"{union.Name} has two cases named {each.Name}, which could not be told apart in another process");
            }

            var wire = Value(each, $"{union.Name}'s case {each.Name}");
            members.Add((new WireMember(each.Name, each.ToDisplayString(ActorTypes.Qualified), wire.Code), wire.Shape));
        }

        return members;
    }

    private List<(WireMember Member, string Shape)> Properties(INamedTypeSymbol record, string where)
    {
        var members = new List<(WireMember Member, string Shape)>();
        var all = RecordSymbols.Held(record).ToList();
        var properties = all.OfType<IPropertySymbol>().Where(property => property.DeclaredAccessibility == Accessibility.Public).ToList();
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

            var wire = Value(parameter.Type, $"{record.Name}.{parameter.Name}");
            members.Add((new WireMember(ActorTypes.CamelCase(parameter.Name), parameter.Name, wire.Code), wire.Shape));
        }

        foreach (var lost in all.Where(each => RecordSymbols.HoldsAValue(each) && members.All(member => member.Member.Source != each.Name)))
        {
            Refuse($"{record.Name}.{lost.Name} is not a constructor parameter, so its value would be lost; make it one, or work it out from them each time, with =>");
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

    private WireType Refuse(ITypeSymbol type, string where)
    {
        Refuse($"{where} is {type.ToDisplayString()}, which cannot {(IsState ? "be saved" : "cross between processes")}; use primitives, enums, "
            + $"positional records, unions or IReadOnlyList<T>, and an actor's key rather than its address");
        return Nothing;
    }

    private void Refuse(string problem) => _diagnostics.Add(DiagnosticInfo.At(_rule, _location, problem));
}
