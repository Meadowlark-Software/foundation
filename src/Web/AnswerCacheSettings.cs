using Microsoft.AspNetCore.OutputCaching;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// How much the server keeps of the answers of the endpoints that <c>CacheAnswers</c>, bound from the
/// <c>OutputCache</c> section; a size below 1 stops the start.
/// </summary>
public sealed record AnswerCacheSettings
{
    internal const string SectionName = "OutputCache";

    /// <summary>The most the kept answers may take in memory, in megabytes, past which none is kept; 32 unless set.</summary>
    public int SizeLimitMegabytes { get; init; } = 32;

    internal void ThrowIfInvalid()
    {
        if (SizeLimitMegabytes < 1)
        {
            throw new InvalidOperationException($"{SectionName}:{nameof(SizeLimitMegabytes)} must be at least 1; it is {SizeLimitMegabytes}.");
        }
    }

    internal void ApplyTo(OutputCacheOptions options)
    {
        options.SizeLimit = SizeLimitMegabytes * 1024L * 1024L;

        // A path names what it answers as written, such as a league's name, and two spellings are two answers.
        options.UseCaseSensitivePaths = true;
    }
}
