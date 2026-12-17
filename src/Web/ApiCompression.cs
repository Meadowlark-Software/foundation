using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web;

// Static because it holds only the options.

/// <summary>Provides the compression of API responses: JSON and problems, with Brotli or gzip at the fastest level.</summary>
/// <remarks>
/// The options are separate from the registered ones the client's files use, so enabling one does not change the other.
/// </remarks>
internal static class ApiCompression
{
    /// <summary>The content types that are compressed.</summary>
    public static readonly IReadOnlyList<string> CompressedTypes = ["application/json", "application/problem+json"];

    /// <summary>Creates the compression provider for API responses.</summary>
    public static IResponseCompressionProvider Provider(IServiceProvider services)
    {
        var options = new ResponseCompressionOptions
        {
            // Over HTTPS too, which ASP.NET leaves off because of BREACH: the service asked, having no secret in an
            // answer beside what a request put in it.
            EnableForHttps = true,
            MimeTypes = CompressedTypes,
            Providers =
            {
                // Fastest, as every answer is compressed as it is sent, at the service's cost.
                new BrotliCompressionProvider(Options.Create(new BrotliCompressionProviderOptions { Level = CompressionLevel.Fastest })),
                new GzipCompressionProvider(Options.Create(new GzipCompressionProviderOptions { Level = CompressionLevel.Fastest })),
            },
        };
        return new ResponseCompressionProvider(services, Options.Create(options));
    }
}
