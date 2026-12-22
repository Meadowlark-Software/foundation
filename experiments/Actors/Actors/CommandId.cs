namespace Meadowlark.Foundation.Actors;

/// <summary>Which command of a durable source a message is, so an actor that saves its state handles it once.</summary>
/// <param name="Source">The source, whose numbers never start again under the same name.</param>
/// <param name="Number">The command's place in it. An actor is given a source's commands in order.</param>
public sealed record CommandId(string Source, ulong Number);
