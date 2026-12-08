using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web;

/// <summary>How the API's answers are compressed, when a service asks: JSON and problems, with Brotli or gzip, fastest.</summary>
/// <remarks>
/// Static because it holds only the options. They are the API's own, not the registered ones the client's files use, so
/// asking for one changes nothing about the other: the files keep their types and levels.
/// </remarks>
internal static class ApiCompression
{
    /// <summary>The types compressed: what the API answers with, an error's problem included.</summary>
    public static readonly IReadOnlyList<string> CompressedTypes = ["application/json", "application/problem+json"];

    /// <summary>The compression of the API's answers, for a middleware of its own.</summary>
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
