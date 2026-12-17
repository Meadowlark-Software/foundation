namespace Meadowlark.Foundation.Processes;

/// <summary>Specifies what a region of a process's address space is part of.</summary>
/// <remarks>
/// The three named kinds are those <see cref="MemoryScope"/> filters by; <see cref="MemoryRegion.Matches"/> relates the
/// two.
/// </remarks>
public enum MemoryOrigin
{
    /// <summary>The platform described the region as none of the other kinds.</summary>
    /// <remarks>
    /// A platform can report this value, such as for a new kind of region. Treat it as none of the other kinds, not as
    /// <see cref="Private"/>.
    /// </remarks>
    Unknown = 0,

    /// <summary>A heap or other private allocation, where a process's runtime state is.</summary>
    Private,

    /// <summary>A file mapping that is not an image.</summary>
    Mapped,

    /// <summary>A module's own pages, where its static data is.</summary>
    Image,
}
