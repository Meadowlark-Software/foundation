namespace Meadowlark.Foundation.Web.Testing;

/// <summary>
/// Represents the exception that <see cref="KeptOpenApiDocument"/> throws when the API's document differs from the kept
/// one, or none was kept, after writing the API's document there.
/// </summary>
/// <remarks>Commit the file with the change that caused it, and regenerate the client's types from it.</remarks>
public sealed class OpenApiDocumentChangedException : Exception
{
    internal OpenApiDocumentChangedException(string path, bool wasKept)
        : base(wasKept
            ? $"The API's OpenAPI document changed, and '{path}' was updated. Commit it with the change that caused it, and regenerate the client's types from it."
            : $"No OpenAPI document existed at '{path}', so the API's document was written there. Commit it, and generate the client's types from it.")
    {
        Path = path;
    }

    /// <summary>Gets the path the document was written to.</summary>
    public string Path { get; }
}
