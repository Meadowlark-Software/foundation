namespace Meadowlark.Foundation.AppHost.Tests.Shared;

// Reads what a publish writes, such as a Compose file or a Bicep module, whose layout the tests do not pin down.
// Static because it holds only pure helpers.
public static class PublishedText
{
    // Removes whitespace, so that a test does not depend on indentation or wrapping.
    public static string Squeezed(string text) => string.Concat(text.Where(character => !char.IsWhiteSpace(character)));

    public static int Occurrences(string text, string part) =>
        (text.Length - text.Replace(part, "", StringComparison.Ordinal).Length) / part.Length;

    // Returns the lines of one service of a Compose file: its name and everything indented under it.
    public static string ComposeService(string compose, string name)
    {
        var start = compose.IndexOf($"\n  {name}:\n", StringComparison.Ordinal);
        Assert.True(start >= 0, $"The Compose file has no service {name}:\n{compose}");
        var lines = compose[(start + 1)..].Split('\n');
        var own = lines.Skip(1).TakeWhile(line => line.StartsWith("    ", StringComparison.Ordinal));
        return string.Join('\n', [lines[0], .. own]);
    }

    // Every field in which Caddy logs the visitor's address, or something they sent that can hold a secret.
    public static void AssertLogLeavesOutVisitors(string proxy)
    {
        foreach (var field in new[] { "uri", "headers", "remote_ip", "remote_port", "client_ip" })
        {
            Assert.Contains($"request>{field} delete", proxy, StringComparison.Ordinal);
        }
    }

    public static void AssertWaitsForService(string proxy) => Assert.Contains("lb_try_duration 20s", proxy, StringComparison.Ordinal);
}
