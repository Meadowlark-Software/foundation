namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Writes how an actor publishes an event about itself.</summary>
/// <remarks>Static: a pure function of the model.</remarks>
internal static class PublisherWriter
{
    private const string Runtime = "global::Meadowlark.Foundation.Actors.";

    public static string Write(ActorClass actor)
    {
        var source = SourceText.Begin(actor.Namespace)
            .AppendLine("/// <summary>Publishes the events of <see cref=\"" + actor.Name + "\"/>.</summary>")
            .AppendLine("internal static class " + actor.Name + "Publishing")
            .AppendLine("{");
        foreach (var published in actor.Publishes)
        {
            source
                .AppendLine("    /// <summary>Publishes an event about this actor: it is saved with the actor's state, and then added to its stream, once.</summary>")
                .AppendLine("    public static void Publish(this " + Runtime + "ISavedContext<" + actor.Protocol + "> context, " + published + " published) =>")
                .AppendLine("        context.Publish(" + published + ".Stream, published);")
                .AppendLine();
        }

        return source.AppendLine("}").ToString();
    }
}
