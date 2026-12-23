using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Writes an actor's Receive, a switch with one arm per handled case, and how it is given events.</summary>
/// <remarks>Static: a pure function of the model.</remarks>
internal static class ReceiveWriter
{
    private const string Runtime = "global::Meadowlark.Foundation.Actors.";
    private const string Task = "global::System.Threading.Tasks.ValueTask";

    public static string Write(ActorClass actor)
    {
        var bases = BasesOf(actor).ToList();
        var source = SourceText.Begin(actor.Namespace)
            .AppendLine("partial class " + actor.Name + (bases.Count > 0 ? " : " + string.Join(", ", bases) : string.Empty))
            .AppendLine("{");
        if (actor.Sort != ActorSort.Reaction)
        {
            WriteReceive(source, actor);
        }

        if (actor.Reads is { } reads)
        {
            WriteReads(source, actor, reads);
        }

        return source.AppendLine("}").ToString();
    }

    private static IEnumerable<string> BasesOf(ActorClass actor)
    {
        if (actor.Sort == ActorSort.Reaction)
        {
            yield return Runtime + "IStandaloneReaction";
        }

        if (actor.Reads is not null && actor.Sort != ActorSort.Projection)
        {
            yield return ReactionHandlerOf(actor);
        }
    }

    private static void WriteReceive(StringBuilder source, ActorClass actor)
    {
        var context = Runtime + actor.Sort switch
        {
            ActorSort.Worker => "IActorContext<" + actor.Protocol + ">",
            ActorSort.Projection => "IHandlerContext",
            _ => "ISavedContext<" + actor.Protocol + ">",
        };
        source
            .AppendLine("    public " + Task + " Receive(" + actor.Protocol + " message, " + context + " context)")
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
                .AppendLine("        static async " + Task + " ReplyAsync<TReply>(" + Runtime + "IReplyTo<TReply> replyTo, " + Task + "<TReply> reply) =>")
                .AppendLine("            replyTo.Reply(await reply.ConfigureAwait(false));");
        }

        source.AppendLine("    }");
    }

    private static void WriteReads(StringBuilder source, ActorClass actor, EventReaderClass reads)
    {
        var stream = reads.Event + ".Stream";
        var isProjection = actor.Sort == ActorSort.Projection;
        var call = "Handle(given.Read(" + stream + ")" + string.Concat(reads.Handler.Extras.Select(extra => extra switch
        {
            Handler.EventInfo => ", given.InfoOf(" + stream + ")",
            _ => ", context",
        })) + ")";
        if (reads.Kind is { } kind)
        {
            source
                .AppendLine("    /// <summary>Gets the kind of this reaction, to serve it by.</summary>")
                .AppendLine("    " + (reads.IsPublic ? "public" : "internal") + " static " + Runtime + "ActorKind<" + actor.Protocol + ", " + reads.Key + "> Kind { get; } = " + kind + ";");
        }

        source
            .AppendLine()
            .AppendLine("    static " + Runtime + "EventReading? " + Runtime + "IActorRole<" + actor.Protocol + ">.Reads { get; } =")
            .AppendLine("        new " + Runtime + "StreamReading<" + reads.Event + ", " + reads.About + ", " + reads.Key + ">(" + stream + ", static (given, info) => KeysOf(given"
                + (reads.KeysTakeInfo ? ", info" : string.Empty) + "), isFromTheFirst: " + (isProjection ? "true" : "false") + ");")
            .AppendLine();
        if (isProjection)
        {
            source.AppendLine("    void " + Runtime + "IProjection.Apply(" + Runtime + "GivenEvent given) => " + call + ";");
            return;
        }

        source
            .AppendLine("    " + Task + " " + ReactionHandlerOf(actor) + ".ReceiveEvent(" + Runtime + "GivenEvent given, " + Runtime + "ISavedContext<" + actor.Protocol + "> context)")
            .AppendLine("    {")
            .AppendLine("        " + (reads.Handler.IsAsync ? "return " : string.Empty) + call + ";");
        if (!reads.Handler.IsAsync)
        {
            source.AppendLine("        return default;");
        }

        source.AppendLine("    }");
    }

    private static string ReactionHandlerOf(ActorClass actor) => Runtime + "IReactionHandler<" + actor.Protocol + ">";
}
