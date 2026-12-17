namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Represents the address of an export in a target process, after any forwarders are followed.</summary>
/// <remarks>A forwarded export lives in another module; <see cref="ForwardedThrough"/> lists the forwarders followed.</remarks>
public sealed record ExportAddress
{
    /// <summary>Gets the export's name, as requested.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the module that contains the address, after any forwarders are followed.</summary>
    public required RemoteModule Module { get; init; }

    /// <summary>Gets the export's address in the target process.</summary>
    public required nint Address { get; init; }

    /// <summary>Gets the forwarders followed, in order, each as <c>module!name -&gt; FORWARDER.name</c>.</summary>
    public required IReadOnlyList<string> ForwardedThrough { get; init; }
}
