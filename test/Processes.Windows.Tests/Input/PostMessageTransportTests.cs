using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;
using Meadowlark.Foundation.Processes.Windows.Input.SendInput;
using NSubstitute;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Tests the messages of a posted click and a posted key press.</summary>
/// <remarks>
/// Windows cannot report whether a posted message arrived, so the tests check the message itself and the window it is
/// posted to.
/// </remarks>
public sealed class PostMessageTransportTests
{
    private const int SomeWindow = 0x5B0880;

    /// <summary>The position of the client area on the screen.</summary>
    private static readonly DiscretePoint ClientOrigin = new(320, 156);

    private static readonly TimeProvider Tasks = TimeProvider.System;

    /// <summary>Represents the window that input is posted to, with its client area at <see cref="ClientOrigin"/>.</summary>
    /// <remarks>
    /// The class is hand-written so that a new <see cref="IWindow"/> member fails the build.
    /// </remarks>
    private sealed class WindowAtClientOrigin : IWindow
    {
        public nint Handle => SomeWindow;

        public WindowLayout GetLayout() =>
            new(WindowLeft: 300, WindowTop: 100, WindowWidth: 1300, WindowHeight: 800,
                ClientLeft: ClientOrigin.X, ClientTop: ClientOrigin.Y, ClientWidth: 1280, ClientHeight: 720);

        public bool IsMinimized() => false;

        public bool Place(int left, int top, int width, int height, bool ignoreSizeLimits = false) => true;

        public string GetTitle() => "Test window";

        public void BringToForeground() { }

        public bool ForceForeground() => true;

        public bool IsForeground() => true;
    }

    private static readonly IWindow Window = new WindowAtClientOrigin();

    /// <summary>Represents a window with a zero handle, which every constructor refuses.</summary>
    private sealed class WindowWithoutAHandle : IWindow
    {
        public nint Handle => 0;

        public WindowLayout GetLayout() =>
            new(
                WindowLeft: 0,
                WindowTop: 0,
                WindowWidth: 0,
                WindowHeight: 0,
                ClientLeft: 0,
                ClientTop: 0,
                ClientWidth: 0,
                ClientHeight: 0);

        public bool IsMinimized() => false;

        public bool Place(int left, int top, int width, int height, bool ignoreSizeLimits = false) => false;

        public string GetTitle() => string.Empty;

        public void BringToForeground() { }

        public bool ForceForeground() => false;

        public bool IsForeground() => false;
    }

    private static readonly IWindow ZeroWindow = new WindowWithoutAHandle();

    /// <remarks>
    /// The <c>lParam</c> of <c>WM_NCHITTEST</c> is in screen pixels and that of <c>WM_MOUSEMOVE</c> in client pixels, so the
    /// same point has two values. The <c>wParam</c> of <c>WM_SETCURSOR</c> is the window handle, and its <c>lParam</c> has
    /// the hit-test code in the low word and the mouse message in the high word.
    /// </remarks>
    [Fact]
    public void HoveringAsksTheWindowInScreenPixelsThenPostsTheMoveInClientPixels()
    {
        var api = new RecordingPostMessageApi();
        var hover = new PostMessageHover(Window, api);

        var (answered, hitTest) = hover.Hover(new DiscretePoint(1000, 400));

        Assert.True(answered);
        Assert.Equal(PostMessageConstants.HtClient, hitTest);

        Assert.Equal(2, api.Sent.Count);
        Assert.Single(api.Posted);

        var (window, message, wParam, lParam, _) = api.Sent[0];

        Assert.Equal(PostMessageConstants.HitTest, message);
        Assert.Equal(SomeWindow, window);
        Assert.Equal(0, wParam);
        Assert.Equal(PostMessageParameters.Point(new DiscretePoint(1000, 400)), lParam);

        var setCursor = api.Sent[1];

        Assert.Equal(PostMessageConstants.SetCursor, setCursor.Message);
        Assert.Equal(SomeWindow, setCursor.WParam);
        Assert.Equal(
            unchecked((nint)((PostMessageConstants.MouseMove << 16) | PostMessageConstants.HtClient)),
            setCursor.LParam);

        // The move is posted last, with the client point.
        Assert.Equal(PostMessageConstants.MouseMove, api.Posted[0].Message);
        Assert.Equal(PostMessageParameters.Point(new DiscretePoint(680, 244)), api.Posted[0].LParam);
    }

    /// <remarks>Without a timeout, a send to a window that is not processing messages would never return.</remarks>
    [Fact]
    public void AHoverWhoseWindowDoesNotAnswerIsReportedRatherThanThrown()
    {
        var api = new RecordingPostMessageApi { Answer = false };
        var hover = new PostMessageHover(Window, api);

        Assert.False(hover.Hover(new DiscretePoint(1000, 400)).Answered);
    }

    [Fact]
    public void AWindowHandleOfZeroHasNothingToAsk()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PostMessageHover(ZeroWindow, new RecordingPostMessageApi()));
    }

    [Fact]
    public async Task ClickingWithAModifierCarriesTheBitInBothButtonMessages()
    {
        // A posted message updates no key state, so only the `wParam` of the button messages can carry a modifier.
        var api = new RecordingPostMessageApi();
        var pointer = new PostMessagePointer(new PostMessagePointerArgs(Window: Window), api, Tasks);

        await pointer.MoveTo(new DiscretePoint(1000, 400));
        api.Posted.Clear();

        await pointer.Click(PointerModifiers.Ctrl);

        Assert.Equal(2, api.Posted.Count);
        Assert.Equal(PostMessageConstants.LeftButtonDown, api.Posted[0].Message);
        Assert.Equal(PostMessageConstants.MkLeftButton | PostMessageConstants.MkControl, api.Posted[0].WParam);
        Assert.Equal(PostMessageConstants.LeftButtonUp, api.Posted[1].Message);
        Assert.Equal(PostMessageConstants.MkControl, api.Posted[1].WParam);

        api.Posted.Clear();

        await pointer.Click();

        Assert.Equal(PostMessageConstants.MkLeftButton, api.Posted[0].WParam);
        Assert.Equal(0, api.Posted[1].WParam);
    }

    [Fact]
    public async Task AFlagThisTransportCannotCarryIsRefusedRatherThanPostedUnmodified()
    {
        // The target would treat a click whose modifier was dropped as a different gesture. The value is not an enum member,
        // like a member added later that has no bit in a mouse message.
        var pointer = new PostMessagePointer(new PostMessagePointerArgs(Window: Window), new RecordingPostMessageApi(), Tasks);

        var refusal = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await pointer.Click((PointerModifiers)8));

        Assert.Contains("modifiers", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MovingPostsAMouseMoveCarryingTheClientPointNotTheScreenPoint()
    {
        var api = new RecordingPostMessageApi();
        var pointer = new PostMessagePointer(new PostMessagePointerArgs(Window: Window), api, Tasks);

        await pointer.MoveTo(new DiscretePoint(1000, 400));

        var message = Assert.Single(api.Posted);
        Assert.Equal(PostMessageConstants.MouseMove, message.Message);
        Assert.Equal(SomeWindow, message.Window);

        // A posted mouse message is in client pixels: (1000,400) on the screen is (680,244) in this window.
        Assert.Equal(new DiscretePoint(680, 244), UnpackPoint(message.LParam));
    }

    [Fact]
    public async Task ClickingPostsADownAndAnUpWithTheButtonStateOnlyOnTheDown()
    {
        var api = new RecordingPostMessageApi();
        var pointer = new PostMessagePointer(new PostMessagePointerArgs(Window: Window), api, Tasks);

        await pointer.MoveTo(new DiscretePoint(1000, 400));
        api.Posted.Clear();

        await pointer.Click();

        Assert.Equal(2, api.Posted.Count);
        Assert.Equal(PostMessageConstants.LeftButtonDown, api.Posted[0].Message);
        Assert.Equal(PostMessageConstants.MkLeftButton, api.Posted[0].WParam);
        Assert.Equal(PostMessageConstants.LeftButtonUp, api.Posted[1].Message);

        // wParam is the current button state, and no button is down after the release.
        Assert.Equal(0, api.Posted[1].WParam);

        // Both button messages carry the last point moved to.
        Assert.Equal(new DiscretePoint(680, 244), UnpackPoint(api.Posted[0].LParam));
        Assert.Equal(new DiscretePoint(680, 244), UnpackPoint(api.Posted[1].LParam));
    }

    [Fact]
    public async Task GetPositionReportsTheOsCursorWhichAPostedMoveNeverMoves()
    {
        var api = new RecordingPostMessageApi { CursorPosition = new DiscretePoint(960, 540) };
        var pointer = new PostMessagePointer(new PostMessagePointerArgs(Window: Window), api, Tasks);

        await pointer.MoveTo(new DiscretePoint(1000, 400));
        var reported = await pointer.GetPosition();

        // A posted move does not move the cursor, so the requested point must not be reported.
        Assert.Equal(new DiscretePoint(960, 540), reported);
    }

    [Fact]
    public async Task PressingAKeyPostsTheDownThenTheUpCarryingTheKeyUpTransitionBits()
    {
        var api = Substitute.For<IPostMessageApi>();

        // The scan code that the messages must carry.
        api.ScanCode(0x09).Returns((ushort)0x09);

        var holds = Substitute.For<IKeyboard>();
        var keyboard = new PostMessageKeyboard(new PostMessageKeyboardArgs(SomeWindow, holds), api, Tasks);

        await keyboard.Press(InputKey.Tab);

        // The scan code is in bits 16-23 of lParam, and the previous-state and transition bits are the top two.
        api.Received(1).Post(
            SomeWindow,
            PostMessageConstants.KeyDown,
            0x09,
            Arg.Is<nint>(lParam => UnpackScanCode(lParam) == 0x09 && !IsKeyUp(lParam)),
            Arg.Any<string>());

        // Windows does not set the previous-state and transition bits of a posted message, so the sender must set both.
        api.Received(1).Post(
            SomeWindow,
            PostMessageConstants.KeyUp,
            0x09,
            Arg.Is<nint>(lParam => UnpackScanCode(lParam) == 0x09 && IsKeyUp(lParam) && WasKeyDown(lParam)),
            Arg.Any<string>());

        // Nothing else was posted.
        api.Received(2).Post(
            Arg.Any<nint>(),
            Arg.Any<uint>(),
            Arg.Any<nint>(),
            Arg.Any<nint>(),
            Arg.Any<string>());

        // Nothing was injected; injected input would go to the focused window instead of this one.
        await holds.DidNotReceiveWithAnyArgs().KeyDown(default);
        await holds.DidNotReceiveWithAnyArgs().KeyUp(default);
    }

    [Fact]
    public async Task AHeldKeyIsInjectedRatherThanPosted()
    {
        // A posted `WM_KEYDOWN` does not update the key state that a target reads, so a hold must inject.
        var api = Substitute.For<IPostMessageApi>();
        var holds = Substitute.For<IKeyboard>();
        var keyboard = new PostMessageKeyboard(new PostMessageKeyboardArgs(SomeWindow, holds), api, Tasks);

        await keyboard.KeyDown(InputKey.Ctrl);
        await keyboard.KeyUp(InputKey.Ctrl);

        await holds.Received(1).KeyDown(InputKey.Ctrl);
        await holds.Received(1).KeyUp(InputKey.Ctrl);

        api.DidNotReceiveWithAnyArgs().Post(default, default, default, default, default!);
    }

    [Fact]
    public async Task EveryInputKeyHasAVirtualKeyCode()
    {
        var api = new RecordingPostMessageApi();
        var keyboard = new PostMessageKeyboard(new PostMessageKeyboardArgs(SomeWindow, Substitute.For<IKeyboard>()), api, Tasks);

        // A member added to InputKey but not to WindowsInputKeyMap compiles, but throws here.
        foreach (var key in Enum.GetValues<InputKey>())
        {
            // One tick keeps the loop fast.
            await keyboard.Press(key, TimeSpan.FromTicks(1));
        }

        // A down and an up for each key.
        Assert.Equal(Enum.GetValues<InputKey>().Length * 2, api.Posted.Count);

        var keyboardMessages = api.Posted.Where(post => post.Message is PostMessageConstants.KeyDown or PostMessageConstants.KeyUp).ToList();
        Assert.Equal(api.Posted.Count, keyboardMessages.Count);
        Assert.All(
            keyboardMessages.Chunk(2),
            pair =>
            {
                Assert.Equal(PostMessageConstants.KeyDown, pair[0].Message);
                Assert.Equal(PostMessageConstants.KeyUp, pair[1].Message);
                Assert.Equal(pair[0].WParam, pair[1].WParam);
            });
    }

    [Fact]
    public async Task AButtonUpCarriesTheWParamTheCallerGives()
    {
        var api = new RecordingPostMessageApi();

        // Windows documents zero, but a target may expect another value.
        var pointer = new PostMessagePointer(new PostMessagePointerArgs(Window: Window, ButtonUpWParam: 1), api, Tasks);

        await pointer.MoveTo(new DiscretePoint(1000, 400));
        api.Posted.Clear();

        await pointer.Click();

        Assert.Equal(PostMessageConstants.LeftButtonUp, api.Posted[1].Message);

        // The value applies only to the up message.
        Assert.Equal(PostMessageConstants.MkLeftButton, api.Posted[0].WParam);
        Assert.Equal(1, api.Posted[1].WParam);
    }

    [Fact]
    public void AButtonUpWParamThatIsNegativeIsRejected()
    {
        var api = new RecordingPostMessageApi();

        // The value is a set of button bits. Windows would truncate a negative value rather than refuse it.
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new PostMessagePointer(new PostMessagePointerArgs(Window: Window, ButtonUpWParam: -1), api, Tasks));
    }

    [Fact]
    public void APointerWhoseHoldIsNotPositiveIsRejected()
    {
        var api = new RecordingPostMessageApi();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new PostMessagePointer(new PostMessagePointerArgs(Window: Window, Hold: TimeSpan.Zero), api, Tasks));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new PostMessagePointer(new PostMessagePointerArgs(
                Window: Window,
                Hold: TimeSpan.FromMilliseconds(-40)), api, Tasks));
    }

    [Fact]
    public async Task AKeyboardWhoseHoldIsNotPositiveIsRejected()
    {
        var api = Substitute.For<IPostMessageApi>();
        var keyboard = new PostMessageKeyboard(new PostMessageKeyboardArgs(SomeWindow, Substitute.For<IKeyboard>()), api, Tasks);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => keyboard.Press(InputKey.Tab, TimeSpan.Zero).AsTask());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => keyboard.Press(InputKey.Tab, TimeSpan.FromMilliseconds(-40)).AsTask());
    }

    [Fact]
    public void ATransportWithNoWindowIsRejected()
    {
        // PostMessage does not fail for a zero handle: it posts to the calling thread's own queue.
        var api = Substitute.For<IPostMessageApi>();

        Assert.Throws<ArgumentOutOfRangeException>(() => new PostMessagePointer(new PostMessagePointerArgs(Window: ZeroWindow), api, Tasks));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PostMessageKeyboard(new PostMessageKeyboardArgs(0, Substitute.For<IKeyboard>()), api, Tasks));
    }

    [Fact]
    public void TheFactoryBuildsBothTransportsForTheSameWindow()
    {
        var factory = Inputs.Posted(Substitute.For<IPostMessageApi>(), Tasks, Substitute.For<ISendInputApi>());

        var input = factory.For(Window);

        Assert.NotNull(input.Pointer);
        Assert.NotNull(input.Keyboard);
    }

    private static DiscretePoint UnpackPoint(nint lParam)
    {
        var value = (int)lParam;
        return new DiscretePoint((short)(value & 0xFFFF), (short)((value >> 16) & 0xFFFF));
    }

    private static int UnpackScanCode(nint lParam) => ((int)lParam >> 16) & 0xFF;

    private static bool IsKeyUp(nint lParam) => ((int)lParam & (1 << 31)) != 0;

    private static bool WasKeyDown(nint lParam) => ((int)lParam & (1 << 30)) != 0;

    /// <summary>Represents an API that records every message instead of posting or sending it.</summary>
    private sealed class RecordingPostMessageApi : IPostMessageApi
    {
        public List<(nint Window, uint Message, nint WParam, nint LParam, string What)> Posted { get; } = [];

        public DiscretePoint CursorPosition { get; set; } = new(960, 540);

        public ushort ScanCode(int virtualKey) => (ushort)(0x30 + virtualKey);

        public DiscretePoint ToClient(DiscretePoint clientOrigin, DiscretePoint screen) =>
            new(screen.X - clientOrigin.X, screen.Y - clientOrigin.Y);

        public void Post(nint window, uint message, nint wParam, nint lParam, string what) =>
            Posted.Add((window, message, wParam, lParam, what));

        /// <summary>Gets the messages sent, in order, separately from those posted.</summary>
        public List<(nint Window, uint Message, nint WParam, nint LParam, string What)> Sent { get; } = [];

        public bool Answer { get; set; } = true;

        public nint AnswerWith { get; set; } = PostMessageConstants.HtClient;

        public (nint Result, bool Answered) Send(nint window, uint message, nint wParam, nint lParam, string what)
        {
            Sent.Add((window, message, wParam, lParam, what));

            return (AnswerWith, Answer);
        }
    }
}
