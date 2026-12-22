namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>A <c>HandleReply</c> method, for one kind that takes its request.</summary>
/// <param name="Kind">The kind's name.</param>
/// <param name="Request">The name of the request's case.</param>
/// <param name="RequestWire">The expression for the request's codec.</param>
/// <param name="ReplyWire">The expression for the reply's codec.</param>
/// <param name="Extras">What it takes after those, in order: how the kind's keys are written, or empty for the context.</param>
/// <param name="IsAsync">Whether it returns a <c>ValueTask</c>.</param>
internal sealed record ReplyMethod(string Kind, string Request, string RequestWire, string ReplyWire, EquatableArray<string> Extras, bool IsAsync);
