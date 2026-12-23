namespace Meadowlark.Foundation.Actors;

/// <summary>The mark in the store of an actor that has messages unsent or set aside, by which a starting node finds it.</summary>
/// <remarks>It is there before such a state is saved, and goes only when the actor stops with none, so it costs a busy actor little.</remarks>
internal sealed class WorkMark
{
    private readonly ActorPath _actor;
    private readonly IActorStore? _store;
    private ulong? _mark;

    public WorkMark(ActorPath actor, IActorStore? store)
    {
        _actor = actor;
        _store = store;
    }

    public async Task SetAsync()
    {
        if (_mark is null && _store is not null)
        {
            _mark = await _store.MarkAsync(_actor).ConfigureAwait(false);
        }
    }

    public async Task ClearAsync()
    {
        if (_mark is not { } mark || _store is null)
        {
            return;
        }

        _mark = null;
        try
        {
            await _store.UnmarkAsync(_actor, mark).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // A mark that stays costs one needless start of the actor, which then removes it.
        catch (Exception)
#pragma warning restore CA1031
        {
            // As above.
        }
    }
}
