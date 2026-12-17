using Meadowlark.Foundation.Hosting;
using Microsoft.AspNetCore.OutputCaching;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Represents the output cache settings for endpoints that use <c>CacheAnswers</c>, bound from the <c>OutputCache</c>
/// configuration section.
/// </summary>
public sealed record AnswerCacheSettings : ICheckedSettings
{
    internal const string SectionName = "OutputCache";

    /// <summary>
    /// Gets the maximum memory cached responses may use, in megabytes; past it, no more are cached. The default is 32.
    /// </summary>
    /// <remarks>A value below 1 stops the app from starting. Each process has its own cache.</remarks>
    public int SizeLimitMegabytes { get; init; } = 32;

    void ICheckedSettings.Check(SettingsCheck check) =>
        check.Require(SizeLimitMegabytes >= 1, nameof(SizeLimitMegabytes), $"at least 1; it is {SizeLimitMegabytes}");

    internal void ApplyTo(OutputCacheOptions options)
    {
        options.SizeLimit = SizeLimitMegabytes * 1024L * 1024L;

        // A path names what it answers as written, such as a league's name, and two spellings are two answers.
        options.UseCaseSensitivePaths = true;
    }
}
