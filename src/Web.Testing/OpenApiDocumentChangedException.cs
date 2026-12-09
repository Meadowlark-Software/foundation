namespace Meadowlark.Foundation.Web.Testing;

/// <summary>
/// Thrown by <see cref="KeptOpenApiDocument"/> when the API's document is not the one kept, after it has written the new
/// one over it: commit the file with the change that made it, and generate the client's types from it again.
/// </summary>
public sealed class OpenApiDocumentChangedException : Exception
{
    internal OpenApiDocumentChangedException(string path, bool wasKept)
        : base(wasKept
            ? $"The API's OpenAPI document changed, and {path} was written again: commit it with the change that made it, and generate the client's types from it."
            : $"No OpenAPI document was kept at {path}, so the API's was written there: commit it, and generate the client's types from it.")
    {
        Path = path;
    }

    /// <summary>Where the document was written.</summary>
    public string Path { get; }
}
