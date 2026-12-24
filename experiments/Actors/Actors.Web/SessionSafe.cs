namespace Meadowlark.Foundation.Actors.Web;

/// <summary>Represents what the site must remember to know who is signed in, across restarts.</summary>
internal sealed partial class SessionSafe : ISavedActor<SessionSafeMessage, SessionSafeState>
{
    public SessionSafeState State { get; private set; } = new(Keys: [], Notes: []);

    private void Handle(KeepKey keep) => State = State with { Keys = [.. State.Keys.Where(each => each != keep.Xml), keep.Xml] };

    private IReadOnlyList<string> Handle(GetKeys question) => State.Keys;

    private void Handle(KeepNote keep, ISavedContext<SessionSafeMessage> context)
    {
        var others = State.Notes.Where(each => each.Name != keep.Name && each.Until > context.Time.GetUtcNow());
        State = State with { Notes = keep.Text is null ? [.. others] : [.. others, new Note(keep.Name, keep.Text, keep.Until)] };
    }

    private NoteAnswer Handle(GetNote question, ISavedContext<SessionSafeMessage> context) =>
        new(State.Notes.FirstOrDefault(each => each.Name == question.Name && each.Until > context.Time.GetUtcNow())?.Text);
}
