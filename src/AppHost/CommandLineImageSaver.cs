using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace Meadowlark.Foundation.AppHost;

/// <summary>Saves images with the container runtime's command line, as Aspire's own runtime has no method for it.</summary>
[SuppressMessage("ApiDesign", "RS0030:Do not use banned APIs", Justification = "The container runtime's command is what this wraps.")]
internal sealed class CommandLineImageSaver : IImageSaver
{
    public async Task SaveAsync(string runtime, IReadOnlyList<string> images, string path, CancellationToken cancellationToken)
    {
        var start = CommandFor(runtime, images, path);
        using var command = Process.Start(start) ?? throw new InvalidOperationException($"{start.FileName} could not be started.");
        try
        {
            var error = await command.StandardError.ReadToEndAsync(cancellationToken);
            await command.WaitForExitAsync(cancellationToken);
            if (command.ExitCode != 0)
            {
                throw new InvalidOperationException($"{start.FileName} could not save the images. It reported '{error.Trim()}'.");
            }
        }
        catch (OperationCanceledException)
        {
            command.Kill(entireProcessTree: true);
            throw;
        }
    }

    internal static ProcessStartInfo CommandFor(string runtime, IReadOnlyList<string> images, string path) => runtime switch
    {
        "Docker" => new("docker", ["save", "--output", path, .. images]) { RedirectStandardError = true },

        // Without the option, Podman takes every name after the first as another name of the same image.
        "Podman" => new("podman", ["save", "--multi-image-archive", "--output", path, .. images]) { RedirectStandardError = true },
        _ => throw new InvalidOperationException($"The container runtime is '{runtime}'; expected Docker or Podman to save the images."),
    };
}
