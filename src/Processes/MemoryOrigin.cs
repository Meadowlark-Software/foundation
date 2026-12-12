namespace Meadowlark.Foundation.Processes;

/// <summary>What a region of the target's address space is part of, in words no platform owns.</summary>
/// <remarks>
/// Carries the platform's meaning, never its encoding. The three named values are the
/// same three <see cref="MemoryScope"/> filters by; <see cref="MemoryRegion.Matches"/> is where the two
/// vocabularies meet.
/// </remarks>
public enum MemoryOrigin
{
    /// <summary>A region this platform described in none of the three ways below.</summary>
    /// <remarks>
    /// The default, and it is reachable rather than defensive: a platform that grows a fourth kind reports it
    /// here. Anything that acts on the distinction treats this as "not one of the three" rather than collapsing
    /// it into <see cref="Private"/>.
    /// </remarks>
    Unknown = 0,

    /// <summary>Heap and other private allocations — where a process's runtime state lives.</summary>
    Private,

    /// <summary>A file mapping that is not an image.</summary>
    Mapped,

    /// <summary>A module's own pages — where the compiler's statics live.</summary>
    Image,
}
