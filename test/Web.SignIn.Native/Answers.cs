using System.Net;
using System.Text;
using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Web.Testing;

namespace Meadowlark.Foundation.Web.SignIn.Native;

/// <summary>Represents the check of each answer, which counts the wrong ones.</summary>
internal sealed class Answers
{
    private readonly IConsole _console;

    public Answers(IConsole console)
    {
        _console = console;
    }

    public int Checked { get; private set; }

    public int Wrong { get; private set; }

    /// <summary>Creates a client that keeps cookies, as one person's browser does.</summary>
    public static HttpClient Browser(WebApplication app) => new(new LoopbackCookies()) { BaseAddress = new Uri(app.Urls.First()) };

    /// <summary>Sends a request, and checks the answer's status and that its body or its address holds the text.</summary>
    public async Task<string?> ExpectAsync(
        HttpClient browser, string request, HttpStatusCode status, string text = "", string? json = null, CancellationToken cancellationToken = default)
    {
        var parts = request.Split(' ', 2);
        using var message = new HttpRequestMessage(HttpMethod.Parse(parts[0]), parts[1]);
        message.Content = json is null ? null : new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await browser.SendAsync(message, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var location = response.Headers.Location?.OriginalString;
        var holds = body.Contains(text, StringComparison.Ordinal) || location?.Contains(text, StringComparison.Ordinal) is true;
        await RecordAsync($"{request} {json}", response.StatusCode == status && holds, $"{status} with '{text}'", $"{response.StatusCode} {location} {body}");
        return location;
    }

    /// <summary>Checks that an action fails with an exception whose message holds the text.</summary>
    public async Task ExpectRefusalAsync(string name, Func<Task> action, string text)
    {
        var actual = "no exception";
        try
        {
            await action();
        }
        catch (InvalidOperationException exception)
        {
            actual = exception.Message;
        }

        await RecordAsync(name, actual.Contains(text, StringComparison.Ordinal), text, actual);
    }

    private async Task RecordAsync(string name, bool isRight, string expected, string actual)
    {
        Checked++;
        if (!isRight)
        {
            Wrong++;
            await _console.Error.WriteLineAsync($"WRONG {name}\n  expected: {expected}\n  actual:   {actual}");
        }
    }
}
