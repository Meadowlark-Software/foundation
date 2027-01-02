using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Meadowlark.Foundation.Web.SignIn.Tests;

/// <summary>Represents a request and the API's answer to it, as the specs of <c>@meadowlark-software/angular</c> read them.</summary>
internal static class RecordedAnswer
{
    // The client's spec takes the trace ID from here, and its testing entry point has the same one as FAKE_TRACE_ID.
    private const string TraceId = "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01";

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Records an answer, without what differs each time: its trace ID, and headers that the client does not read.</summary>
    public static async Task<JsonObject> OfAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var request = response.RequestMessage ?? throw new InvalidOperationException("The answer has no request.");
        var recorded = new JsonObject
        {
            ["request"] = new JsonObject { ["method"] = request.Method.Method, ["url"] = request.RequestUri?.PathAndQuery },
            ["status"] = (int)response.StatusCode,
            ["headers"] = HeadersOf(response),
            ["body"] = null,
        };
        if (request.Content is not null)
        {
            recorded["request"]!["body"] = JsonNode.Parse(await request.Content.ReadAsStringAsync(cancellationToken));
        }

        if (await response.Content.ReadAsStringAsync(cancellationToken) is { Length: > 0 } text)
        {
            var body = JsonNode.Parse(text);
            if (body is JsonObject problem && problem.ContainsKey("traceId"))
            {
                problem["traceId"] = TraceId;
            }

            recorded["body"] = body;
        }

        return recorded;
    }

    /// <summary>Formats a recording as its file holds it.</summary>
    public static string TextOf(JsonNode recorded) => recorded.ToJsonString(Indented) + "\n";

    private static JsonObject HeadersOf(HttpResponseMessage response)
    {
        var headers = new JsonObject();
        if (response.Content.Headers.ContentType is { } type)
        {
            headers["Content-Type"] = type.MediaType;
        }

        if (response.Headers.RetryAfter is { } wait)
        {
            headers["Retry-After"] = wait.ToString();
        }

        if (response.Headers.Location is { } location)
        {
            headers["Location"] = location.OriginalString;
        }

        // The session's own cookie holds a secret that differs each time, and no script can read it.
        if (response.Headers.TryGetValues("Set-Cookie", out var cookies)
            && cookies.SingleOrDefault(cookie => !cookie.Contains("httponly", StringComparison.OrdinalIgnoreCase)) is { } readable)
        {
            headers["Set-Cookie"] = readable;
        }

        return headers;
    }
}
