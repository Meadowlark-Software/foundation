using Meadowlark.Foundation.Processes.Windows.Input.Patch;
using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;
using NSubstitute;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>
/// Tests the two positions of the patched pointer: the one the target reads, and the one its button messages carry.
/// </summary>
/// <remarks>
/// If a move changed only the patched position, button messages would carry the position the user's mouse had when the
/// session started.
/// </remarks>
public sealed class PatchedPointerTests
{
    private const int SomeWindow = 0x5B0880;

    /// <summary>Represents the window that input is posted to, with its client origin at the screen origin.</summary>
    /// <remarks>
    /// With a zero origin, screen and client coordinates are equal. The class is hand-written so that a new
    /// <see cref="IWindow"/> member fails the build.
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

        // A button message carries the last point its pointer moved to.
        await buttons.Received(1).MoveTo(Target);
    }

    [Fact]
    public async Task AClickWithModifiersIsForwardedToTheComposedPointer()
    {
        // The posted pointer sends the click, and only the message's `wParam` can carry the modifier.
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
        // A diagnostic leaves the pair out to measure the effect of the stub alone.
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

        // WM_NCHITTEST takes screen pixels.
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
        // The posted pointer reports the desktop cursor, which is not where this pointer clicks.
        var cursor = new RecordingCursor();
        var pointer = new PatchedPointer(Substitute.For<IPointer>(), cursor);

        await pointer.MoveTo(Target);

        Assert.Equal(Target, await pointer.GetPosition());
    }

    /// <summary>Represents a patched cursor that records every point it is aimed at.</summary>
    /// <remarks>
    /// The class is hand-written because NSubstitute cannot substitute an <c>internal</c> interface unless the library
    /// grants the proxy assembly access.
    /// </remarks>
    private sealed class RecordingCursor : IPatchedCursor
    {
        /// <summary>Gets every point this cursor was aimed at, in order.</summary>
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
