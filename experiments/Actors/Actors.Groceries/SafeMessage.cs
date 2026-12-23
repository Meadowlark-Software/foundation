namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Keeps one more of the keys that session cookies are signed with, as ASP.NET writes it.</summary>
internal sealed record KeepKey(string Xml);

internal sealed record GetKeys : IQuestion<IReadOnlyList<string>>;

/// <summary>Keeps a note until it is of no more use, or forgets it if it says nothing.</summary>
internal sealed record KeepNote(string Name, string? Text, DateTimeOffset Until);

internal sealed record GetNote(string Name) : IQuestion<NoteAnswer>;

[WireProtocol<HouseholdId>("safes")]
internal union SafeMessage(KeepKey, GetKeys, KeepNote, GetNote);

/// <param name="Text">What was noted, or none if nothing is.</param>
internal sealed record NoteAnswer(string? Text);

internal sealed record Note(string Name, string Text, DateTimeOffset Until);

internal sealed record SafeState(IReadOnlyList<string> Keys, IReadOnlyList<Note> Notes);
