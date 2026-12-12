namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Where an export actually lives, once any forwarders have been followed.</summary>
/// <remarks>
/// <c>GetProcAddress</c> follows forwarders, so the patched function may live in another module;
/// <see cref="ForwardedThrough"/> lets a log name it.
/// </remarks>
public sealed record ExportAddress
{
    /// <summary>The export's name, as it was asked for.</summary>
    public required string Name { get; init; }

    /// <summary>The module the address actually belongs to, after every forwarder hop.</summary>
    public required RemoteModule Module { get; init; }

    /// <summary>The address in the target process, ready to read or write.</summary>
    public required nint Address { get; init; }

    /// <summary>Each forwarder hop taken, in order, spelled <c>module!name -&gt; FORWARDER.name</c>.</summary>
    public required IReadOnlyList<string> ForwardedThrough { get; init; }
}
