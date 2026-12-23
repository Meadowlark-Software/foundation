using Meadowlark.Foundation.Processes.Windows.Input.Patch;
using NSubstitute;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Tests that a press posts messages and patches the key state, and that a hold patches only the key state.</summary>
public sealed class PatchedKeyboardTests
{
    [Fact]
    public async Task APressHoldsTheKeyStateAroundThePostedPair()
    {
        // The state must be held before the posted down and released after the posted up, so that a target that polls while
        // it handles either message sees the key as down.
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
        // A posted key message would not set the key state that the target reads while it handles a click.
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
        // KeyStatePatch ignores the release of a key that is not held. This checks that the keyboard names the right key.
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

    /// <summary>Represents the state of one key, which ignores the release of any other, as <see cref="KeyStatePatch"/> does.</summary>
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
