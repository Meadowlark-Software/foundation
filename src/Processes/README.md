# Meadowlark.Foundation.Processes

Interfaces for reading another process's memory and sending it keyboard and mouse input, with the scans that need no
operating system. `Meadowlark.Foundation.Processes.Windows` implements them.

```csharp
using var target = processes.Open("example");
using var reader = target.OpenReader(target.Executable);
```

## Reading memory

`IMemoryReader` reads values and pointers, and a read either returns every byte it asked for or throws
`MemoryReadException`. A reader may also implement `IReadPasses`, to reuse what it read within one pass, and
`IMemoryReadCounter`, to count its requests.

```csharp
var health = reader.ReadInt32(address);
var next = reader.ReadPointer(address + 8);
```

## Searching memory

`IMemoryReader` searches readable regions for a byte sequence with `FindBytes`, for pointers with `FindPointersTo` and
`FindPointersInto`, and for structures that point back to a parent with `FindChild`. Each result counts what it could
not read and whether it stopped at its byte budget, so "not there" is not confused with "never read". `RegionSearch`
implements these searches for a reader of your own.

```csharp
var found = reader.FindBytes("ready"u8, MemoryScope.Searchable);
```

## Scanning a module

`BytePattern` and `ModuleScanner` find code by its shape instead of by an address that changes with each build. Check
`ModuleScanResult.IsConclusive` before treating a miss as a changed build.

```csharp
var found = new ModuleScanner(reader).Find(BytePattern.Parse("48 8B 05 ?? ?? ?? ??"));

if (found.Match is { } address)
{
    var displacement = reader.ReadInt32(address + 3);
}
```

## Windows

`ITargetProcess.FindWindow` returns an `IWindow`, which gives the window's title and `WindowLayout`, brings it to the
foreground, and moves and sizes it with `Place`.

```csharp
var window = target.FindWindow(new WindowTarget("Example"));
var layout = window.GetLayout();
```

## Input

`IPointer` moves the cursor and clicks, and `IKeyboard` presses keys, at `DiscretePoint`s in virtual-screen pixels.
`IInputSurface`, implemented by `ChordedInput`, combines them and holds modifier keys around a click or a press.
`InputTransport` names the ways input is sent, and `InputTransportSpelling.TryParse` reads one from a command line.

```csharp
IInputSurface input = new ChordedInput(pointer, keyboard);

await input.MoveTo(new DiscretePoint(layout.ClientLeft + 60, layout.ClientTop + 40));
await input.Click(PointerModifiers.Ctrl);
```
