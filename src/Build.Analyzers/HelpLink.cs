namespace Meadowlark.Foundation.Build.Analyzers;

/// <summary>Where each rule's explanation is, in the Build package's README.</summary>
internal static class HelpLink
{
    public static string To(string section) =>
        "https://github.com/Meadowlark-Software/foundation/blob/main/src/Build/README.md#" + section;
}
