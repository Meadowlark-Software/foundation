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
            // ASP.NET disables compression over HTTPS because of BREACH. A service opts in only if no response holds a
            // secret beside data from the request.
            EnableForHttps = true,
            MimeTypes = CompressedTypes,
            Providers =
            {
                // Fastest, because each response is compressed as it is sent.
                new BrotliCompressionProvider(Options.Create(new BrotliCompressionProviderOptions { Level = CompressionLevel.Fastest })),
                new GzipCompressionProvider(Options.Create(new GzipCompressionProviderOptions { Level = CompressionLevel.Fastest })),
            },
        };
        return new ResponseCompressionProvider(services, Options.Create(options));
    }
}
