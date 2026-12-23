using System.Linq;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Writes how an actor is given the replies to what it sent: a switch with one arm per kind and request.</summary>
/// <remarks>Static: a pure function of the model.</remarks>
internal static class RepliesWriter
{
    private const string Runtime = "global::Meadowlark.Foundation.Actors.";

    public static string Write(RepliesModel model)
    {
        var face = Runtime + "IReplyHandler<" + model.Protocol + ">";
        var source = SourceText.Begin(model.Namespace)
            .AppendLine("partial class " + model.Name + " : " + face)
            .AppendLine("{")
            .AppendLine("    bool " + face + ".HandlesReplyTo(string kind, string request) => (kind, request) is "
                + string.Join(" or ", model.Methods.Select(Name)) + ";")
            .AppendLine()
            .AppendLine("    global::System.Threading.Tasks.ValueTask " + face + ".ReceiveReply(" + Runtime + "SentReply reply, " + Runtime + "ISavedContext<" + model.Protocol + "> context)")
            .AppendLine("    {")
            .AppendLine("        switch ((reply.Kind, reply.Request))")
            .AppendLine("        {");
        foreach (var method in model.Methods)
        {
            var extras = method.Extras.Select(key => key.Length == 0 ? ", context" : ", reply.ReadKey(" + key + ")");
            var call = RepliesReader.MethodName + "(reply.ReadRequest(" + method.RequestWire + "), reply.ReadReply(" + method.ReplyWire + ")" + string.Concat(extras) + ")";
            source
                .AppendLine("            case " + Name(method) + ":")
                .AppendLine("                " + (method.IsAsync ? "return " : string.Empty) + call + ";");
            if (!method.IsAsync)
            {
                source.AppendLine("                return default;");
            }
        }

        source
            .AppendLine("        }")
            .AppendLine()
            .AppendLine("        throw new global::System.Diagnostics.UnreachableException(")
            .AppendLine("            \"" + model.Name + " was given a reply it does not handle, to \" + reply.Kind + \" \" + reply.Request + \".\");")
            .AppendLine("    }")
            .AppendLine("}");
        return WireSourceWriter.WriteCodecs(source, model.Codecs);
    }

    private static string Name(ReplyMethod method) => "(\"" + method.Kind + "\", \"" + method.Request + "\")";
}
