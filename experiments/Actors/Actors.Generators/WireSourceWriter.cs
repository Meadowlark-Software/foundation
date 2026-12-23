using System.Linq;
using System.Text;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Writes a wire protocol's <c>Kind</c>, or how an actor's state is written and read, and the codecs behind it.</summary>
/// <remarks>Static: a pure function of the model.</remarks>
internal static class WireSourceWriter
{
    private const string Runtime = "global::Meadowlark.Foundation.Actors.";

    public static string Write(WireModel model)
    {
        var protocol = model.Helpers;
        if (model.Sort == WireSort.Stream)
        {
            return WriteStream(model);
        }

        var kind = Runtime + (model.Sort == WireSort.Projection ? "ProjectionKind<" : "ActorKind<") + protocol.Protocol + ", " + model.Key.Shape + ">";
        var source = SourceText.Begin(protocol.Namespace)
            .AppendLine((protocol.IsPublic ? "public" : "internal") + " static class " + protocol.Name + "Wire")
            .AppendLine("{")
            .AppendLine("    private static readonly " + kind + " kind = new(\"" + model.Kind + "\", " + model.Key.Code + ", new " + model.Codecs.First().Name + "(), new " + Runtime + "WireReplies()"
                + string.Concat(model.Requests.Select(request => ".With<" + request.Type + ", " + request.Reply + ">(" + request.Wire + ")")) + ");")
            .AppendLine()
            .AppendLine("    extension(" + protocol.Protocol + ")")
            .AppendLine("    {")
            .AppendLine("        /// <summary>Gets the kind of actor that takes these messages, found by key in any process.</summary>")
            .AppendLine("        public static " + kind + " Kind => kind;")
            .AppendLine("    }")
            .AppendLine("}");
        return WriteCodecs(source, model.Codecs);
    }

    private static string WriteStream(WireModel model)
    {
        var events = model.Helpers;
        var stream = Runtime + "EventStream<" + events.Protocol + ", " + model.Key.Shape + ">";
        var source = SourceText.Begin(events.Namespace)
            .AppendLine((events.IsPublic ? "public" : "internal") + " static class " + events.Name + "Wire")
            .AppendLine("{")
            .AppendLine("    private static readonly " + stream + " stream = new(\"" + model.Kind + "\", " + model.Key.Code + ", new " + model.Codecs.First().Name + "());")
            .AppendLine()
            .AppendLine("    extension(" + events.Protocol + ")")
            .AppendLine("    {")
            .AppendLine("        /// <summary>Gets the stream that keeps these events.</summary>")
            .AppendLine("        public static " + stream + " Stream => stream;")
            .AppendLine("    }")
            .AppendLine("}");
        return WriteCodecs(source, model.Codecs);
    }

    public static string Write(StateModel model)
    {
        var codec = model.Name + "StateWire.Value";
        var wire = Runtime + "IWireValue<" + model.State + ">";
        var source = SourceText.Begin(model.Namespace)
            .AppendLine("partial class " + model.Name)
            .AppendLine("{")
            .AppendLine("    void " + Runtime + "IStateful.WriteState(" + Runtime + "WireWriter writer) => " + codec + ".Write(writer, State);")
            .AppendLine()
            .AppendLine("    void " + Runtime + "IStateful.ReadState(" + Runtime + "WireReader reader) => State = " + codec + ".Read(reader);")
            .AppendLine("}")
            .AppendLine()
            .AppendLine("file static class " + model.Name + "StateWire")
            .AppendLine("{")
            .AppendLine("    public static readonly " + wire + " Value = " + model.Wire + ";")
            .AppendLine("}");
        return WriteCodecs(source, model.Codecs);
    }

    public static string WriteCodecs(StringBuilder source, EquatableArray<WireCodec> codecs)
    {
        foreach (var codec in codecs)
        {
            source
                .AppendLine()
                .AppendLine("file sealed class " + codec.Name + " : " + Runtime + "IWireValue<" + codec.Type + ">")
                .AppendLine("{");
            if (codec.IsUnion)
            {
                WriteUnion(source, codec);
            }
            else
            {
                WriteRecord(source, codec);
            }

            source.AppendLine("}");
        }

        return source.ToString();
    }

    private static void WriteUnion(StringBuilder source, WireCodec codec)
    {
        var names = string.Join(", ", codec.Members.Select(member => Quote(member.WireName)));
        source
            .AppendLine("    public void Write(" + Runtime + "WireWriter writer, " + codec.Type + " value)")
            .AppendLine("    {")
            .AppendLine("        switch (value)")
            .AppendLine("        {");
        foreach (var member in codec.Members)
        {
            source
                .AppendLine("            case " + member.Source + " it:")
                .AppendLine("                writer.Case(" + Quote(member.WireName) + ", it, " + member.Wire + ");")
                .AppendLine("                return;");
        }

        source
            .AppendLine("            default:")
            .AppendLine("                throw new global::System.ArgumentException(\"Expected one of the cases [\" + string.Join(\", \", new[] { "
                + names + " }) + \"], but was given a default union.\", nameof(value));")
            .AppendLine("        }")
            .AppendLine("    }")
            .AppendLine()
            .AppendLine("    public " + codec.Type + " Read(" + Runtime + "WireReader reader) => reader.CaseName switch")
            .AppendLine("    {");
        foreach (var member in codec.Members)
        {
            source.AppendLine("        " + Quote(member.WireName) + " => new " + codec.Type + "(reader.CaseValue(" + member.Wire + ")),");
        }

        source
            .AppendLine("        _ => throw reader.UnknownCase(" + names + "),")
            .AppendLine("    };");
    }

    private static void WriteRecord(StringBuilder source, WireCodec codec)
    {
        source
            .AppendLine("    public void Write(" + Runtime + "WireWriter writer, " + codec.Type + " value)")
            .AppendLine("    {")
            .AppendLine("        writer.Json.WriteStartObject();");
        if (codec.Upgrade is { } written)
        {
            source.AppendLine("        writer.Version(" + written.Version + ");");
        }

        foreach (var member in codec.Members)
        {
            source.AppendLine("        writer.Field(" + Quote(member.WireName) + ", value." + member.Source + ", " + member.Wire + ");");
        }

        source
            .AppendLine("        writer.Json.WriteEndObject();")
            .AppendLine("    }")
            .AppendLine()
            .AppendLine("    public " + codec.Type + " Read(" + Runtime + "WireReader reader)")
            .AppendLine("    {");
        if (codec.Upgrade is { } upgrade)
        {
            source
                .AppendLine("        if (reader.IsBefore(" + upgrade.Version + "))")
                .AppendLine("        {")
                .AppendLine("            return reader.Upgrade<" + upgrade.Old + ", " + codec.Type + ">(" + upgrade.Wire + ");")
                .AppendLine("        }")
                .AppendLine();
        }

        var names = codec.Members.Select(member => Quote(member.WireName));
        source
            .AppendLine("        reader.ExpectOnly(" + string.Join(", ", codec.Upgrade is null ? names : names.Prepend(Quote("$version"))) + ");")
            .AppendLine("        return new " + codec.Type + "("
                + string.Join(", ", codec.Members.Select(member => "reader.Field(" + Quote(member.WireName) + ", " + member.Wire + ")")) + ");")
            .AppendLine("    }");
    }

    private static string Quote(string text) => "\"" + text + "\"";
}
