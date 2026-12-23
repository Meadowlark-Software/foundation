using System.Linq;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Writes an actor's Receive: a switch with one arm per handled case.</summary>
/// <remarks>Static: a pure function of the model.</remarks>
internal static class ReceiveWriter
{
    public static string Write(ActorClass actor)
    {
        var context = "global::Meadowlark.Foundation.Actors.IActorContext<" + actor.Protocol + ">";
        var source = SourceText.Begin(actor.Namespace)
            .AppendLine("partial class " + actor.Name + (actor.Reads is { } reads ? " : " + ReaderOf(reads, actor) : string.Empty))
            .AppendLine("{")
            .AppendLine("    public global::System.Threading.Tasks.ValueTask Receive(" + actor.Protocol + " message, " + context + " context)")
            .AppendLine("    {")
            .AppendLine("        switch (message)")
            .AppendLine("        {");

        var index = 0;
        foreach (var handler in actor.Handlers)
        {
            var name = "message" + index++;
            var replyTo = "context.ReplyTo(" + name + ")";
            var call = "Handle(" + name + string.Concat(handler.Extras.Select(extra => extra switch
            {
                Handler.ReplyTo => ", " + replyTo,
                Handler.Asker => ", context.AskerOf(" + name + ")",
                Handler.EventInfo => ", " + handler.Case + ".Stream.InfoOf(context)",
                _ => ", context",
            })) + ")";
            source.AppendLine("            case " + handler.Case + " " + name + ":");
            if (handler.IsAsync)
            {
                source.AppendLine("                return " + (handler.ReturnsReply ? "ReplyAsync(" + replyTo + ", " + call + ")" : call) + ";");
            }
            else
            {
                source
                    .AppendLine("                " + (handler.ReturnsReply ? replyTo + ".Reply(" + call + ")" : call) + ";")
                    .AppendLine("                return default;");
            }
        }

        source
            .AppendLine("        }")
            .AppendLine()
            .AppendLine("        throw new global::System.Diagnostics.UnreachableException(")
            .AppendLine("            \"" + actor.Name + " has a handler for every case, but was given \" + (message.Value?.GetType().FullName ?? \"a default union\") + \".\");");
        if (actor.Handlers.Any(handler => handler.IsAsync && handler.ReturnsReply))
        {
            source
                .AppendLine()
                .AppendLine("        static async global::System.Threading.Tasks.ValueTask ReplyAsync<TReply>(")
                .AppendLine("            global::Meadowlark.Foundation.Actors.IReplyTo<TReply> replyTo, global::System.Threading.Tasks.ValueTask<TReply> reply) =>")
                .AppendLine("            replyTo.Reply(await reply.ConfigureAwait(false));");
        }

        source.AppendLine("    }");
        if (actor.Reads is { } events)
        {
            source
                .AppendLine()
                .AppendLine("    static bool " + ReaderOf(events, actor) + ".ReadsFromTheFirst => " + (events.IsProjection ? "true" : "false") + ";")
                .AppendLine()
                .AppendLine("    static global::System.Collections.Generic.IEnumerable<" + events.Key + "> " + ReaderOf(events, actor)
                    + ".KeysOf(" + events.Event + " given, global::Meadowlark.Foundation.Actors.EventInfo<" + events.About + "> info) => KeysOf(given" + (events.KeysTakeInfo ? ", info" : string.Empty) + ");")
                .AppendLine()
                .AppendLine("    static " + actor.Protocol + " " + ReaderOf(events, actor) + ".MessageOf(" + events.Event + " given) => new " + actor.Protocol + "(given);");
        }

        return source
            .AppendLine("}")
            .ToString();
    }

    private static string ReaderOf(EventReaderClass reads, ActorClass actor) =>
        "global::Meadowlark.Foundation.Actors.IEventReader<" + reads.Event + ", " + reads.About + ", " + reads.Key + ", " + actor.Protocol + ">";
}
