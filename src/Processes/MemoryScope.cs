namespace Meadowlark.Foundation.Processes;

/// <summary>Specifies the kinds of region a search walks.</summary>
/// <remarks>
/// Use <see cref="Searchable"/> to search for runtime state; it leaves out <see cref="Image"/>, so a search does not walk
/// every loaded module's code.
/// </remarks>
[Flags]
public enum MemoryScope
{
    /// <summary>Heaps and other private allocations.</summary>
    Private = 1,

    /// <summary>File mappings that are not images, where a process can map some of its own data.</summary>
    Mapped = 2,

    /// <summary>Modules' own pages.</summary>
    Image = 4,

    /// <summary>Private allocations and file mappings, where runtime state is.</summary>
    Searchable = Private | Mapped,

    /// <summary>Every kind of committed, readable region.</summary>
    All = Private | Mapped | Image,
}
