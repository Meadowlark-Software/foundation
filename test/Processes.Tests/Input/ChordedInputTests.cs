using System.Diagnostics.CodeAnalysis;
using NSubstitute;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Tests.Input;

/// <summary>
/// The chorded click: the modifier held through the click and named in it, released whatever the click did, and refused
/// by name when the surface holds no keyboard.
/// </summary>
/// <remarks>
/// The injected transport reads real key state and the posted one reads the flag, so a caller that does only one
/// halves the gesture and cannot be told.
/// </remarks>
[SuppressMessage(
    "Reliability",
    "CA2012:Use ValueTasks correctly",
    Justification = "NSubstitute configures a ValueTask member by calling it; the call is recorded, never awaited.")]
public sealed class ChordedInputTests
{
    private static readonly DiscretePoint Screen = new(100, 200);

    [Fact]
    public async Task APlainClickHoldsNoKey()
    {
        var pointer = Substitute.For<IPointer>();
        var keyboard = Pressing();

        await new ChordedInput(pointer, keyboard).Click();

        await pointer.Received(1).Click(PointerModifiers.None);
        await keyboard.DidNotReceive().KeyDown(Arg.Any<InputKey>());
    }

    [Fact]
    public async Task AModifiedClickHoldsTheKeyThroughTheClickAndNamesIt()
    {
        var pointer = Substitute.For<IPointer>();
        var keyboard = Pressing();

        await new ChordedInput(pointer, keyboard).Click(PointerModifiers.Ctrl);

        // Both halves of the gesture, in the order the target reads them: the key down, the flagged click, the key up.
        Received.InOrder(() =>
        {
            keyboard.KeyDown(InputKey.Ctrl);
            pointer.Click(PointerModifiers.Ctrl);
            keyboard.KeyUp(InputKey.Ctrl);
        });
    }

    [Fact]
    public async Task AClickThatThrowsStillReleasesTheKey()
    {
        // A modifier left down turns every later click in the session into the same gesture, so the release cannot be
        // on the success path only.
        var pointer = Substitute.For<IPointer>();
        pointer.Click(Arg.Any<PointerModifiers>()).Returns(
            _ => throw new InvalidOperationException("the transport refused"));

        var keyboard = Pressing();
        var surface = new ChordedInput(pointer, keyboard);

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await surface.Click(PointerModifiers.Ctrl));

        await keyboard.Received(1).KeyUp(InputKey.Ctrl);
    }

    [Fact]
    public async Task AChordWithoutAKeyboardIsRefusedNamingTheModifier()
    {
        var pointer = Substitute.For<IPointer>();
        var surface = new ChordedInput(pointer, NoKeyboard.Instance);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await surface.Click(PointerModifiers.Ctrl));

        Assert.Contains("Ctrl", exception.Message, StringComparison.Ordinal);
        await pointer.DidNotReceive().Click(Arg.Any<PointerModifiers>());
    }

    [Fact]
    public async Task APlainClickWorksWithoutAKeyboard()
    {
        // The capability gate is on the chord, not on the surface: a session with no keyboard still aims and clicks.
        var pointer = Substitute.For<IPointer>();
        var surface = new ChordedInput(pointer, NoKeyboard.Instance);

        await surface.Click();

        await pointer.Received(1).Click(PointerModifiers.None);
        Assert.False(surface.HoldsKeys);
    }

    [Fact]
    public async Task TheSurfaceAsksTheKeyboardWhatItCanDo()
    {
        var pointer = Substitute.For<IPointer>();

        Assert.True(new ChordedInput(pointer, Pressing()).HoldsKeys);
        Assert.False(new ChordedInput(pointer, NoKeyboard.Instance).HoldsKeys);

        await Task.CompletedTask;
    }

    [Fact]
    public async Task MoveAndPressReachTheSeamsTheyName()
    {
        var pointer = Substitute.For<IPointer>();
        var keyboard = Pressing();
        var surface = new ChordedInput(pointer, keyboard);

        await surface.MoveTo(Screen);
        await surface.Press(InputKey.Escape, TimeSpan.FromMilliseconds(50));

        await pointer.Received(1).MoveTo(Screen);
        await keyboard.Received(1).Press(InputKey.Escape, TimeSpan.FromMilliseconds(50));
    }

    private static IKeyboard Pressing()
    {
        var keyboard = Substitute.For<IKeyboard>();
        keyboard.CanPress.Returns(true);

        return keyboard;
    }
}

/// <summary>
/// The substitute keyboard: it answers that it cannot press and refuses every member, so a session with no keyboard
/// fails where it acts rather than reporting an action that never reached the target.
/// </summary>
public sealed class NoKeyboardTests
{
    [Fact]
    public void ItAnswersThatItCannotPress() => Assert.False(NoKeyboard.Instance.CanPress);

    [Fact]
    public async Task PressingRefusesNamingTheKey() =>
        await AssertRefuses(() => NoKeyboard.Instance.Press(InputKey.Digit1), "Digit1");

    [Fact]
    public async Task HoldingRefusesNamingTheKey() =>
        await AssertRefuses(() => NoKeyboard.Instance.KeyDown(InputKey.Ctrl), "Ctrl");

    [Fact]
    public async Task ReleasingRefusesNamingTheKey() =>
        await AssertRefuses(() => NoKeyboard.Instance.KeyUp(InputKey.Ctrl), "Ctrl");

    private static async Task AssertRefuses(Func<ValueTask> action, string key)
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () => await action());

        Assert.Contains(key, exception.Message, StringComparison.Ordinal);
        Assert.Contains("no keyboard", exception.Message, StringComparison.Ordinal);
    }
}
