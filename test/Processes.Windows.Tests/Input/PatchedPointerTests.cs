using Meadowlark.Foundation.Processes.Windows.Input.Patch;
using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;
using NSubstitute;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>
/// The patched pointer's two position channels: the stub the target polls, and the point its button messages carry.
/// </summary>
/// <remarks>
/// A past bug: a patched move wrote the <c>GetCursorPos</c> stub and left the button transport's remembered
/// point alone, so every button message carried where the user's mouse was when the session started.
/// </remarks>
public sealed class PatchedPointerTests
{
    private const int SomeWindow = 0x5B0880;

    /// <summary>The window the posted transport addresses, with its client origin at the screen origin.</summary>
    /// <remarks>
    /// The origin is zero so the posted conversion is the identity and a failure names the channel rather than the
    /// offset; hand-written so a new <see cref="IWindow"/> member fails the build.
    /// </remarks>
    private sealed class WindowAtScreenOrigin : IWindow
    {
        public nint Handle => SomeWindow;

        public WindowLayout GetLayout() => new(
            WindowLeft: 0,
            WindowTop: 0,
            WindowWidth: 0,
            WindowHeight: 0,
            ClientLeft: 0,
            ClientTop: 0,
            ClientWidth: 0,
            ClientHeight: 0);

        public bool IsMinimized() => false;

        public bool Place(int left, int top, int width, int height, bool ignoreSizeLimits = false) => true;

        public string GetTitle() => "Test window";

        public void BringToForeground() { }

        public bool ForceForeground() => true;

        public bool IsForeground() => true;
    }

    private static readonly IWindow Window = new WindowAtScreenOrigin();

    private static readonly DiscretePoint Target = new(1000, 400);

    [Fact]
    public async Task AMoveAimsTheStubAndTheButtonTransportAtTheSamePoint()
    {
        var buttons = Substitute.For<IPointer>();
        var cursor = new RecordingCursor();
        var pointer = new PatchedPointer(buttons, cursor);

        await pointer.MoveTo(Target);

        Assert.Equal([Target], cursor.Aims);

        // A posted button message has no position of its own, so it presses wherever its transport last moved.
        await buttons.Received(1).MoveTo(Target);
    }

    [Fact]
    public async Task AClickWithModifiersIsForwardedToTheComposedPointer()
    {
        // The patch supplies the position and the posting pointer sends the click, so the modifier is forwarded here: a
        // posted click carries it only in the message's own `wParam`.
        var buttons = Substitute.For<IPointer>();
        var pointer = new PatchedPointer(buttons, new RecordingCursor());

        await pointer.Click(PointerModifiers.Ctrl);
        await pointer.Click();

        await buttons.Received(1).Click(PointerModifiers.Ctrl);
        await buttons.Received(1).Click();
    }

    [Fact]
    public async Task APointerWithoutTheHoverPairSendsNoMessageOfItsOwn()
    {
        // Leaving the pair out is how a diagnostic measures the stub alone.
        var api = Substitute.For<IPostMessageApi>();
        var pointer = new PatchedPointer(Substitute.For<IPointer>(), new RecordingCursor());

        await pointer.MoveTo(Target);

        api.DidNotReceiveWithAnyArgs().Send(default, default, default, default, default!);
        api.DidNotReceiveWithAnyArgs().Post(default, default, default, default, default!);
    }

    [Fact]
    public async Task AMoveWithTheFieldPairAsksTheWindowAndStillMovesTheButton()
    {
        var buttons = Substitute.For<IPointer>();
        var api = Substitute.For<IPostMessageApi>();

        api.Send(default, default, default, default, default!)
            .ReturnsForAnyArgs((PostMessageConstants.HtClient, true));

        var pointer = new PatchedPointer(
            buttons,
            new RecordingCursor(),
            new PostMessageHover(Window, api));

        await pointer.MoveTo(Target);

        // The window is asked in the screen pixels WM_NCHITTEST documents and told to set its cursor for the answer, as
        // the field does before every move.
        api.Received(1).Send(
            SomeWindow,
            PostMessageConstants.HitTest,
            0,
            PostMessageParameters.Point(Target),
            Arg.Any<string>());

        api.Received(1).Send(
            SomeWindow,
            PostMessageConstants.SetCursor,
            SomeWindow,
            Arg.Any<nint>(),
            Arg.Any<string>());

        await buttons.Received(1).MoveTo(Target);
    }

    [Fact]
    public async Task ThePositionReadBackIsTheAimRatherThanTheOperatorsMouse()
    {
        // A caller reading this back is checking what the target was told. Answering with the posted pointer's own
        // cursor read would agree with the desktop and disagree with every click this pointer sends.
        var cursor = new RecordingCursor();
        var pointer = new PatchedPointer(Substitute.For<IPointer>(), cursor);

        await pointer.MoveTo(Target);

        Assert.Equal(Target, await pointer.GetPosition());
    }

    /// <summary>The patched read, as a recorder — the aim and every point it was re-aimed at.</summary>
    /// <remarks>
    /// Hand-written because NSubstitute refuses an <c>internal</c> interface unless the library grants the proxy
    /// assembly access, and the assertion is the sequence of aims.
    /// </remarks>
    private sealed class RecordingCursor : IPatchedCursor
    {
        /// <summary>Every point this cursor was re-aimed at, in order.</summary>
        internal List<DiscretePoint> Aims { get; } = [];

        /// <inheritdoc />
        public DiscretePoint Aim { get; private set; }

        /// <inheritdoc />
        public void AimCursorAt(DiscretePoint screen)
        {
            Aim = screen;
            Aims.Add(screen);
        }
    }
}
