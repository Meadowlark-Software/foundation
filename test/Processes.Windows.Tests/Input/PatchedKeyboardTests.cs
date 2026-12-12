using Meadowlark.Foundation.Processes.Windows.Input.Patch;
using NSubstitute;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>The patched keyboard: a press keeps the posted event and adds the polled state, and a hold is state alone.</summary>
public sealed class PatchedKeyboardTests
{
    [Fact]
    public async Task APressHoldsTheKeyStateAroundThePostedPair()
    {
        // The order is the mechanism: the state is down before the posted down, and restored after the posted up, so
        // a target that polls while it handles either message sees the key held.
        var presses = Substitute.For<IKeyboard>();
        var state = new RecordingState();
        var keyboard = new PatchedKeyboard(presses, state);

        await keyboard.Press(InputKey.F1);

        Assert.Equal(2, state.Calls.Count);
        Assert.Equal(("hold", 0x70), state.Calls[0]);
        Assert.Equal(("release", 0x70), state.Calls[1]);
        await presses.Received(1).Press(InputKey.F1, Arg.Any<TimeSpan?>());
    }

    [Fact]
    public async Task AKeyDownAndUpSupplyStateWithoutPostingAnything()
    {
        // A hold is not an event: the modifier around a click is read by the target while it handles the click, and a
        // posted key message would set no state.
        var presses = Substitute.For<IKeyboard>();
        var state = new RecordingState();
        var keyboard = new PatchedKeyboard(presses, state);

        await keyboard.KeyDown(InputKey.Ctrl);
        await keyboard.KeyUp(InputKey.Ctrl);

        Assert.Equal(2, state.Calls.Count);
        Assert.Equal(("hold", 0x11), state.Calls[0]);
        Assert.Equal(("release", 0x11), state.Calls[1]);
        await presses.DidNotReceive().Press(Arg.Any<InputKey>(), Arg.Any<TimeSpan?>());
        await presses.DidNotReceive().KeyDown(Arg.Any<InputKey>());
        await presses.DidNotReceive().KeyUp(Arg.Any<InputKey>());
    }

    [Fact]
    public async Task AReleaseForAKeyOtherThanTheOneHeldIsIgnored()
    {
        // One stub reports one key, so a second caller's release must not end the first's hold. The session's own
        // Release enforces the same rule; this is the keyboard half that keeps the call shapes honest.
        var state = new RecordingSessionState();
        var keyboard = new PatchedKeyboard(Substitute.For<IKeyboard>(), state);

        await keyboard.KeyDown(InputKey.Ctrl);
        await keyboard.KeyUp(InputKey.F1);

        Assert.Equal(0x11, state.Held);
        Assert.False(state.Released);

        await keyboard.KeyUp(InputKey.Ctrl);

        Assert.True(state.Released);
    }

    private sealed class RecordingState : IPatchedKeyState
    {
        public List<(string Call, int Key)> Calls { get; } = [];

        public void Hold(int virtualKey) => Calls.Add(("hold", virtualKey));

        public void Release(int virtualKey) => Calls.Add(("release", virtualKey));
    }

    /// <summary>A state that answers the way the session does: one key at a time, and a foreign release is ignored.</summary>
    private sealed class RecordingSessionState : IPatchedKeyState
    {
        public int? Held { get; private set; }

        public bool Released { get; private set; }

        public void Hold(int virtualKey) => Held = virtualKey;

        public void Release(int virtualKey)
        {
            if (Held == virtualKey)
            {
                Held = null;
                Released = true;
            }
        }
    }
}
