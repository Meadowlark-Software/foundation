using System.Text.RegularExpressions;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Provides the shapes of the secrets that can be told from other text.</summary>
/// <remarks>
/// A database password counts only for a host with a dot in its name, which a container's or this machine's lacks, and
/// not where a placeholder such as <c>{password}</c> or <c>&lt;password&gt;</c> stands for it.
/// </remarks>
internal static partial class SecretPatterns
{
    // Leaves out the names reserved for examples and tests, which no real server has.
    private const string RemoteHost = @"(?!127\.|[\w.-]*\b(?:example\.(?:com|net|org)|example|test|invalid|localhost)\b)[\w-]+(?:\.[\w-]+)+";

    public static readonly IReadOnlyList<SecretPattern> All =
    [
        new() { Kind = "a private key", Pattern = PrivateKey },
        new() { Kind = "an Anthropic API key", Pattern = AnthropicKey },
        new() { Kind = "an OpenAI API key", Pattern = OpenAiKey },
        new() { Kind = "a GitHub token", Pattern = GitHubToken },
        new() { Kind = "an npm token", Pattern = NpmToken },
        new() { Kind = "a NuGet API key", Pattern = NuGetKey },
        new() { Kind = "an AWS access key", Pattern = AwsAccessKey },
        new() { Kind = "a Google API key", Pattern = GoogleKey },
        new() { Kind = "a Slack token", Pattern = SlackToken },
        new() { Kind = "a Stripe live key", Pattern = StripeKey },
        new() { Kind = "an Azure storage or Service Bus key", Pattern = AzureKey },
        new() { Kind = "a database password", Pattern = ConnectionStringPassword },
        new() { Kind = "a database password", Pattern = ConnectionAddressPassword },
    ];

    [GeneratedRegex("-----BEGIN (?:[A-Z]+ )*PRIVATE KEY-----", RegexOptions.CultureInvariant)]
    private static partial Regex PrivateKey { get; }

    [GeneratedRegex(@"\bsk-ant-[A-Za-z0-9_-]{20,}", RegexOptions.CultureInvariant)]
    private static partial Regex AnthropicKey { get; }

    [GeneratedRegex(@"\bsk-(?:proj|svcacct|admin)-[A-Za-z0-9_-]{20,}", RegexOptions.CultureInvariant)]
    private static partial Regex OpenAiKey { get; }

    [GeneratedRegex(@"\b(?:gh[pousr]_[A-Za-z0-9]{36,}|github_pat_[A-Za-z0-9_]{40,})", RegexOptions.CultureInvariant)]
    private static partial Regex GitHubToken { get; }

    [GeneratedRegex(@"\bnpm_[A-Za-z0-9]{36}\b", RegexOptions.CultureInvariant)]
    private static partial Regex NpmToken { get; }

    [GeneratedRegex(@"\boy2[a-z0-9]{43}\b", RegexOptions.CultureInvariant)]
    private static partial Regex NuGetKey { get; }

    [GeneratedRegex(@"\b(?:AKIA|ASIA)[0-9A-Z]{16}\b", RegexOptions.CultureInvariant)]
    private static partial Regex AwsAccessKey { get; }

    [GeneratedRegex(@"\bAIza[0-9A-Za-z_-]{35}\b", RegexOptions.CultureInvariant)]
    private static partial Regex GoogleKey { get; }

    [GeneratedRegex(@"\bxox[abprs]-[A-Za-z0-9-]{10,}", RegexOptions.CultureInvariant)]
    private static partial Regex SlackToken { get; }

    [GeneratedRegex(@"\b[rs]k_live_[A-Za-z0-9]{20,}", RegexOptions.CultureInvariant)]
    private static partial Regex StripeKey { get; }

    [GeneratedRegex("(?:AccountKey|SharedAccessKey)=[A-Za-z0-9+/]{40,}={0,2}", RegexOptions.CultureInvariant)]
    private static partial Regex AzureKey { get; }

    [GeneratedRegex(
        @"\b(?:Host|Server|Data Source)\s*=\s*(?:tcp:)?" + RemoteHost + @"[^""'\r\n]*?\b(?:Password|Pwd)\s*=\s*(?![{<$%*])[^;""'\s]{8,}",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ConnectionStringPassword { get; }

    [GeneratedRegex(@"\b[a-z][a-z0-9+]*://[^\s:/@""'<{$]+:(?![{<$%*])[^\s:/@""']{8,}@" + RemoteHost, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ConnectionAddressPassword { get; }
}
