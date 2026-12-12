# Meadowlark.Foundation.Processes.Windows

Implements `Meadowlark.Foundation.Processes` on 64-bit Windows: reads another process's memory, finds its window, and
sends it keyboard and mouse input.

## Reading

```csharp
services.AddPlatformServices().AddWindowsProcessServices();
```

This registers `IProcessManager`. It opens a process with read access only, and asks for the debug privilege only when
Windows denies that. It refuses a 32-bit target, and a name that several processes share unless only one has a window.

## Input

`services.AddWindowsInputServices()` adds three ways of sending input. Reading needs none of it.

| Way | Reached through | Needs focus | Moves the user's mouse | Writes into the target |
| --- | --- | --- | --- | --- |
| Injected, with `SendInput` | `IPointer` and `IKeyboard` | Yes | Yes | No |
| Posted window messages | `PostMessageInputComposer.For(window)` | No, except for a held key | No | No |
| Patched | `PatchedInputComposer.Open(...)` | No | No | Yes |

A program that asks Windows where the cursor is, or whether a key is down, ignores what a posted message says. The
patched way posts the same messages and, while its session lasts, replaces the target's own copies of `GetCursorPos`,
`SetCursorPos`, `TrackMouseEvent` and, during a key press, `GetKeyState`, so the target reads the position and key the
messages mean:

```csharp
var (writable, session) = composer.Open(processes, window, aim: new DiscretePoint(400, 300));

using (writable)
using (session)
{
    await session.Pointer.MoveTo(new DiscretePoint(640, 360));
    await session.Pointer.Click();
}
```

- Dispose the session before the process it writes through. Disposing restores the replaced code.
- A session that is killed leaves its target patched until the target exits. The next session restores it first, from
  this process's own copy of `user32.dll`, and lists what it restored in `Repaired`.
- It changes a running program's code, so use it only on a program you may change. Security software may block it or
  report it.

Nothing is written into a process until a caller opens it for write, and only the `Input` namespaces hold code that can.

`ICursorMover` is the injected move; `SetCursorPosCursorMover`, registered as itself, sets the position without an input
event. Windows drops input sent to a program running at a higher integrity level than yours.
