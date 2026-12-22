using System.Linq;
using System.Text;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Writes a protocol's methods: a tell for each case, or an ask for one that carries a reply channel.</summary>
/// <remarks>Static: a pure function of the model.</remarks>
internal static class HelpersWriter
{
    private const string Runtime = "global::Meadowlark.Foundation.Actors.";

    public static string Write(ActorHelpers helpers)
    {
        var source = SourceText.Begin(helpers.Namespace)
            .AppendLine("/// <summary>Sends each message of <see cref=\"" + helpers.Protocol + "\"/> by name.</summary>")
            .AppendLine((helpers.IsPublic ? "public" : "internal") + " static class " + helpers.Name + "Extensions")
            .AppendLine("{");
        foreach (var each in helpers.Cases)
        {
            WriteCase(source, helpers.Protocol, each);
        }

        return source.AppendLine("}").ToString();
    }

    private static void WriteCase(StringBuilder source, string protocol, HelperCase each)
    {
        var parameters = string.Concat(each.Parameters.Where(one => !one.IsReply).Select(one => ", " + one.Type + " " + one.Name));
        var message = "new " + each.Type + "(" + string.Join(", ", each.Parameters.Select(one => one.IsReply ? "reply" : one.Name)) + ")";
        var actor = "(this " + Runtime + "IActorRef<" + protocol + "> actor" + parameters;
        if (each.Reply is null)
        {
            source
                .AppendLine("    /// <summary>Tells the actor <see cref=\"" + each.Type + "\"/>.</summary>")
                .AppendLine("    public static " + Runtime + "TellOutcome " + each.Name + actor + ") =>")
                .AppendLine("        actor.Tell(" + message + ");")
                .AppendLine();
            return;
        }

        source
            .AppendLine("    /// <summary>Asks the actor <see cref=\"" + each.Type + "\"/>.</summary>")
            .AppendLine("    public static global::System.Threading.Tasks.ValueTask<" + Runtime + "AskOutcome<" + each.Reply + ">> " + each.Name + "Async" + actor
                + ", global::System.Threading.CancellationToken cancellationToken = default, global::System.TimeSpan? timeout = null) =>")
            .AppendLine("        actor.Ask<" + each.Reply + ">(reply => " + message + ", timeout, cancellationToken);")
            .AppendLine();
    }
}
