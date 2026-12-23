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
            .AppendLine("partial class " + actor.Name)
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

        return source
            .AppendLine("    }")
            .AppendLine("}")
            .ToString();
    }
}
