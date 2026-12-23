using System.Linq;
using System.Text;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Writes a protocol's methods: for each case one that waits until it is handled or answered, and one to have it arrive for certain.</summary>
/// <remarks>Static: a pure function of the model.</remarks>
internal static class HelpersWriter
{
    private const string Runtime = "global::Meadowlark.Foundation.Actors.";
    private const string Wait = ", global::System.Threading.CancellationToken cancellationToken = default, global::System.TimeSpan? timeout = null";

    public static string Write(ActorHelpers helpers)
    {
        var source = SourceText.Begin(helpers.Namespace)
            .AppendLine("/// <summary>Sends each message of <see cref=\"" + helpers.Protocol + "\"/> by name.</summary>")
            .AppendLine((helpers.IsPublic ? "public" : "internal") + " static class " + helpers.Name + "Extensions")
            .AppendLine("{");
        foreach (var each in helpers.Cases)
        {
            WriteCase(source, helpers, each);
        }

        return source.AppendLine("}").ToString();
    }

    // GetSales is followed by FollowSales.
    private static string FollowedName(string name) => name.Length > 3 && name.StartsWith("Get", System.StringComparison.Ordinal) && char.IsUpper(name[3]) ? name.Substring(3) : name;

    private static void WriteCase(StringBuilder source, ActorHelpers helpers, HelperCase each)
    {
        var parameters = string.Concat(each.Parameters.Select(one => ", " + one.Type + " " + one.Name));
        var message = "new " + each.Type + "(" + string.Join(", ", each.Parameters.Select(one => one.Name)) + ")";
        var actor = "(this " + Runtime + "IActorRef<" + helpers.Protocol + "> actor" + parameters;
        if (helpers.HasKind)
        {
            source
                .AppendLine("    /// <summary>Sends the actor <see cref=\"" + each.Type + "\"/>, which arrives if what the sender is handling is saved, and is not sent if not.</summary>")
                .AppendLine("    public static void " + each.Name + "(this " + Runtime + "ISendTo<" + helpers.Protocol + "> to" + parameters + ") =>")
                .AppendLine("        to.Send(" + message + ");")
                .AppendLine();
        }

        if (each.Reply is null)
        {
            source
                .AppendLine("    /// <summary>Gives the actor <see cref=\"" + each.Type + "\"/>, and waits until it is handled.</summary>")
                .AppendLine("    public static global::System.Threading.Tasks.ValueTask<" + Runtime + "DeliveryOutcome> " + each.Name + "Async" + actor + Wait + ") =>")
                .AppendLine("        actor.DeliverAsync(" + message + ", timeout, null, cancellationToken);")
                .AppendLine();
            return;
        }

        var result = "global::System.Threading.Tasks.ValueTask<" + Runtime + "AskOutcome<" + each.Reply + ">> ";
        source
            .AppendLine("    /// <summary>Asks the actor <see cref=\"" + each.Type + "\"/>.</summary>")
            .AppendLine("    public static " + result + each.Name + "Async" + actor + Wait + ") =>")
            .AppendLine("        actor.Ask<" + each.Reply + ">(" + message + ", timeout, cancellationToken);")
            .AppendLine();
        if (helpers.IsProjection)
        {
            source
                .AppendLine("    /// <summary>Asks the actor <see cref=\"" + each.Type + "\"/>, once it has the events of the actor given as <c>after</c>, if one is.</summary>")
                .AppendLine("    public static " + result + each.Name + "Async(this " + Runtime + "IProjectionRef<" + helpers.Protocol + "> actor" + parameters + Wait + ", " + Runtime + "IActorRef? after = null) =>")
                .AppendLine("        actor.Ask<" + each.Reply + ">(" + message + ", timeout, after, cancellationToken);")
                .AppendLine();
        }

        if (helpers.HasKind && each.IsQuestion)
        {
            source
                .AppendLine("    /// <summary>Asks the actor <see cref=\"" + each.Type + "\"/>, and gives the answer now and each time it is another one, until cancelled.</summary>")
                .AppendLine("    public static global::System.Collections.Generic.IAsyncEnumerable<" + each.Reply + "> Follow" + FollowedName(each.Name)
                    + "(this " + Runtime + "IKeyedActorRef<" + helpers.Protocol + "> actor" + parameters + ", global::System.Threading.CancellationToken cancellationToken) =>")
                .AppendLine("        actor.Follow<" + each.Reply + ">(" + message + ", cancellationToken);")
                .AppendLine();
        }

        source
            .AppendLine("    /// <summary>Has the actor reply to <see cref=\"" + each.Type + "\"/> in place of the one that was asked.</summary>")
            .AppendLine("    public static " + Runtime + "TellOutcome Forward" + each.Name + actor + ", " + Runtime + "IReplyTo<" + each.Reply + "> replyTo) =>")
            .AppendLine("        actor.Forward(" + message + ", replyTo);")
            .AppendLine();
    }
}
