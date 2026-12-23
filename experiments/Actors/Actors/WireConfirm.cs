namespace Meadowlark.Foundation.Actors;

/// <summary>What the sender of a message to another node waits for.</summary>
internal enum WireConfirm
{
    None,
    Taken,
    Handled,
}
