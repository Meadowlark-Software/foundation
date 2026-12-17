# Meadowlark.Foundation.Processes

Interfaces for reading another process's memory and sending it keyboard and mouse input, with the scans that need no
operating system. `Meadowlark.Foundation.Processes.Windows` implements them.

Open a process by name or ID with an `IProcessManager`, then create its one reader with `ITargetProcess.OpenReader`:

```csharp
using var target = processes.Open("example");
var reader = target.OpenReader(target.Executable);
```

## Reading memory

`IMemoryReader` reads values, pointers and regions. A read either returns every byte it asked for or throws
`MemoryReadException`; it never fills a gap with zeros. `ReadPointer` also throws for a value that cannot be an address.

```csharp
var health = reader.ReadInt32(address);
var next = reader.ReadPointer(address + 8);
```

A reader may also implement `IReadPasses`, which reuses checks and bytes within one pass of reads, and
`IMemoryReadCounter`, which counts its requests.

## Searching memory

`IMemoryReader` searches committed, readable regions for a byte sequence, for pointers to a set of addresses or into a
block, and for structures that point back to a parent. Each result counts the bytes scanned and the chunks it could not
read, and `StoppedAtBudget` is `true` when the search reached its byte budget first, so "not there" is never confused
with "never read".

`RegionSearch` implements these searches over any reader's regions, for an `IMemoryReader` of your own.

## Scanning a module

`BytePattern` and `ModuleScanner` find code by its shape instead of by an address that changes with each build:

```csharp
var found = new ModuleScanner(reader).Find(BytePattern.Parse("48 8B 05 ?? ?? ?? ??"));

if (found.Match is { } address)
{
    var displacement = reader.ReadInt32(address + 3);
}
```

`ModuleScanResult.IsConclusive` is `false` when part of the image could not be read, so a miss there is not evidence
that the build changed.

## Windows

`ITargetProcess.FindWindow` returns an `IWindow`, which gives the window's title and `WindowLayout`, says whether it is
minimized, brings it to the foreground, and moves and sizes it with `Place`. A minimized window's layout is not where it
would be shown, so do not send it input.

## Input

`IPointer` moves the cursor and clicks, and `IKeyboard` presses keys. Points are `DiscretePoint`s in virtual-screen
pixels; convert client-area points with `WindowLayout.ClientLeft` and `ClientTop`.

`IInputSurface`, implemented by `ChordedInput`, combines them and holds modifier keys around a click or a press. It
throws for a gesture it cannot make whole, such as a modified click without a keyboard.

```csharp
IInputSurface input = new ChordedInput(pointer, keyboard);

await input.MoveTo(new DiscretePoint(layout.ClientLeft + 60, layout.ClientTop + 40));
await input.Click(PointerModifiers.Ctrl);
```

`InputTransport` names the mechanisms that send input, and `InputTransportSpelling.TryParse` reads one from a command
line.
