# Meadowlark.Foundation.Processes.Windows

Implements `Meadowlark.Foundation.Processes` on 64-bit Windows: reads another process's memory, finds its window, and
sends it keyboard and mouse input.

```csharp
services.AddPlatformServices().AddWindowsProcessServices().AddWindowsInputServices();
```

## Reading

`AddWindowsProcessServices` registers `IProcessManager`, which opens a process for reading only. Reading needs none of
the input services.

## Input

`AddWindowsInputServices` registers three ways to send input, which `InputTransport` names:

| Way | Reached through | Use when |
| --- | --- | --- |
| Injected | `IPointer` and `IKeyboard` | The target can have focus and the user's mouse can move. |
| Posted | `PostMessageInputComposer.For(window)` | The target can stay in the background and reads its messages. |
| Patched | `PatchedInputComposer.Open(...)` | The target also asks Windows where the cursor is or which key is down. |

```csharp
var input = postedComposer.For(window);
await input.Pointer.MoveTo(new DiscretePoint(640, 360));
await input.Pointer.Click();
```

## Patched input

A `PatchedInputSession` posts the same messages as posted input and patches the target's `user32.dll` so it reads the
position and key they mean. Nothing is written into a process until it is opened for writing, as `Open` does. Dispose
the session before the process it writes through, and use it only on a program you may change.

```csharp
var (writable, session) = patchedComposer.Open(processOpener, window, aim: new DiscretePoint(400, 300));

using (writable)
using (session)
{
    await session.Pointer.MoveTo(new DiscretePoint(640, 360));
    await session.Pointer.Click();
}
```
