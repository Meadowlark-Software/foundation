# Meadowlark.Foundation.Processes.Windows

Implements `Meadowlark.Foundation.Processes` on 64-bit Windows: reads another process's memory, finds its window, and
sends it keyboard and mouse input.

```csharp
services.AddPlatformServices().AddWindowsProcessServices();
```

## Reading

`AddWindowsProcessServices` registers `IProcessManager`. It opens a process with read access only, and enables the debug
privilege only when Windows denies access. It refuses a 32-bit target, and a name that several processes share unless
only one of them has a window.

## Input

`services.AddWindowsInputServices()` registers three ways to send input. Reading needs none of them.

| Way | Reached through | Needs focus | Moves the user's mouse | Writes into the target |
| --- | --- | --- | --- | --- |
| Injected, with `SendInput` | `IPointer` and `IKeyboard` | Yes | Yes | No |
| Posted window messages | `PostMessageInputComposer.For(window)` | No, except to hold a key | No | No |
| Patched | `PatchedInputComposer.Open(...)` | No | No | Yes |

A program that asks Windows where the cursor is, or whether a key is down, ignores what a posted message says. Patched
input posts the same messages and, for the session's lifetime, replaces the target's `GetCursorPos`, `SetCursorPos`,
`TrackMouseEvent` and, during a key press, `GetKeyState`, so the target reads the position and key the messages mean:

```csharp
var (writable, session) = composer.Open(processes, window, aim: new DiscretePoint(400, 300));

using (writable)
using (session)
{
    await session.Pointer.MoveTo(new DiscretePoint(640, 360));
    await session.Pointer.Click();
}
```

- Dispose the session before the process it writes through. Disposing the session restores the replaced code.
- A session that is terminated leaves its target patched until the target exits. The next session restores the target
  first, from this process's own copy of `user32.dll`, and lists what it restored in `Repaired`.
- Patching changes a running program's code, so use it only on a program you may change. Security software may block or
  report it.

Nothing is written into a process until a caller opens it for writing, and only the `Input` namespaces contain code
that can.

`ICursorMover` is registered as an injected move. `SetCursorPosCursorMover`, registered as itself, sets the position
without an input event. Windows drops input sent to a program running at a higher integrity level than yours.
