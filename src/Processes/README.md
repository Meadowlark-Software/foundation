# Meadowlark.Foundation.Processes

Interfaces for reading another process's memory and sending it keyboard and mouse input, and the parts of both that need
no operating system. It depends on nothing, so code written against it builds and is tested anywhere;
`Meadowlark.Foundation.Processes.Windows` implements it.

```csharp
using var target = processes.Open("example");
var reader = target.OpenReader(target.Executable);

var found = new ModuleScanner(reader).Find(BytePattern.Parse("48 8B 05 ?? ?? ?? ??"));

if (found.Match is { } address)
{
    var displacement = reader.ReadInt32(address + 3);
}
```

Reading:

- `IProcessManager` opens a process by name or ID, as an `ITargetProcess`: its modules, its window and its one reader.
- `IMemoryReader` reads values, pointers and regions, and searches memory for bytes, for pointers to or into a block, and
  for structures that point back to one. A read that did not get every byte throws `MemoryReadException`; nothing is
  filled with zeros.
- `BytePattern` and `ModuleScanner` find code by its shape. `ModuleScanResult.IsConclusive` is false when part of the
  image could not be read, so "not found" is never confused with "not looked at".
- A reader may also implement `IReadPasses`, which reuses what one pass of reads already read, and `IMemoryReadCounter`.
- `RegionSearch` holds the searches themselves, over any reader's regions, for an `IMemoryReader` of your own.
- `IWindow` gives a window's title and layout, says whether it is minimized, brings it to the foreground, and moves and
  sizes it with `Place`. A minimized window's layout is not a place to send input to.

Input:

- `IPointer` and `IKeyboard` move, click and press. Points are `DiscretePoint`s in virtual-screen pixels;
  `WindowLayout` gives the client area's origin.
- `IInputSurface`, implemented by `ChordedInput`, is both as one, and holds a modifier key around a click or a press. It
  refuses a gesture it cannot make whole.
- `InputKey` names the keys there are.
- `InputTransport` names the ways of sending input, and `InputTransportSpelling` reads one from a command line.
