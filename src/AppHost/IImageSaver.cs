namespace Meadowlark.Foundation.AppHost;

/// <summary>Defines a method that saves container images to a file.</summary>
internal interface IImageSaver
{
    /// <summary>Saves the images to one file that <c>docker load</c> reads.</summary>
    /// <param name="runtime">The name that Aspire gives the container runtime that holds the images, such as <c>Docker</c>.</param>
    /// <param name="images">The names of the images, with their tags.</param>
    /// <param name="path">The path of the file to write.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">The runtime is not Docker or Podman, or it could not save the images.</exception>
    Task SaveAsync(string runtime, IReadOnlyList<string> images, string path, CancellationToken cancellationToken);
}
