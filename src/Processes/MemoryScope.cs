namespace Meadowlark.Foundation.Processes;

/// <summary>Which kinds of region a search walks.</summary>
/// <remarks>
/// <see cref="Searchable"/> is the pair a pointer search walks: a structure is runtime state, so it lives in a
/// private allocation, and leaving out <see cref="Image"/> keeps a search from walking every loaded module's
/// code for nothing.
/// </remarks>
[Flags]
public enum MemoryScope
{
    /// <summary>Heap and other private allocations.</summary>
    Private = 1,

    /// <summary>File mappings that are not images — which is how a target maps some of its own data.</summary>
    Mapped = 2,

    /// <summary>A module's own pages.</summary>
    Image = 4,

    /// <summary>The two kinds runtime state lives in.</summary>
    Searchable = Private | Mapped,

    /// <summary>Everything committed and readable.</summary>
    All = Private | Mapped | Image,
}
