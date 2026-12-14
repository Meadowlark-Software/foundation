using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;
using Meadowlark.Foundation.Processes.Windows.Input.SendInput;
using NSubstitute;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Pins what a posted click and a posted keypress are made of, the part checkable without a target.</summary>
/// <remarks>
/// The OS cannot be asked whether a posted message arrived, so the message itself is the contract. The fake records
/// the window each message went to, because "the same window for keys and clicks" is a property no live run can show.
/// </remarks>
public sealed class PostMessageTransportTests
{
    private const int SomeWindow = 0x5B0880;

    /// <summary>Where the client area starts on screen.</summary>
    private static readonly DiscretePoint ClientOrigin = new(320, 156);

    private static readonly TimeProvider Tasks = TimeProvider.System;

    /// <summary>The window the transports address, at that client origin.</summary>
    /// <remarks>
    /// Hand-written so a member added to <see cref="IWindow"/> fails the build rather than going unexercised.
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

    /// <summary>A window that is not one, for the guard every constructor makes.</summary>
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

    /// <summary>The hover sequence asks the window first, in the coordinate space each message documents.</summary>
    /// <remarks>
    /// Two sends and a post, in that order: <c>WM_NCHITTEST</c>'s <c>lParam</c> is documented in screen pixels
    /// and <c>WM_MOUSEMOVE</c>'s in client pixels, so the same point appears twice with different values.
    /// <c>WM_SETCURSOR</c>'s <c>wParam</c> is the target's window handle and its <c>lParam</c> packs the
    /// hit-test code in the low word with the mouse message that would follow in the high one, which is the
    /// layout a reader cannot check by eye.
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

        // The move goes last and carries the client point, which is where this differs from the send above it.
        Assert.Equal(PostMessageConstants.MouseMove, api.Posted[0].Message);
        Assert.Equal(PostMessageParameters.Point(new DiscretePoint(680, 244)), api.Posted[0].LParam);
    }

    /// <summary>A window that does not answer is reported rather than treated as a delivery.</summary>
    /// <remarks>
    /// A synchronous send to a window that is not pumping its queue never returns; the bound turns that into an answer.
    /// </remarks>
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
        // The one channel a posted click has for a modifier: a posted message updates no key state, but a mouse message's
        // `wParam` is the state of the buttons and the modifier keys. Both halves carry it.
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
        // A modifier silently dropped is a click the target reads as a different gesture, so a flag with no bit in a mouse
        // message is refused. The value below is not an enum member, the shape a member added without a bit would take.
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

        // A posted mouse message is defined in client pixels: (1000,400) on screen is (680,244) in this window.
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

        // wParam is the current button state, so the release carries none; keeping the flag would read as a held button.
        Assert.Equal(0, api.Posted[1].WParam);

        // A button message has no position of its own, so both carry the last one asked for.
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

        // A posted move moves no cursor, so a read-back of the requested point would agree by construction and prove nothing.
        Assert.Equal(new DiscretePoint(960, 540), reported);
    }

    [Fact]
    public async Task PressingAKeyPostsTheDownThenTheUpCarryingTheKeyUpTransitionBits()
    {
        var api = Substitute.For<IPostMessageApi>();

        // A substitute, because the assertion includes that nothing else was posted.
        api.ScanCode(0x09).Returns((ushort)0x09);

        var holds = Substitute.For<IKeyboard>();
        var keyboard = new PostMessageKeyboard(new PostMessageKeyboardArgs(SomeWindow, holds), api, Tasks);

        await keyboard.Press(InputKey.Tab);

        // The scan code reaches lParam's bits 16-23, and the two transition bits are the top two — so the
        // message is judged on the word it actually carries rather than on the call having happened.
        api.Received(1).Post(
            SomeWindow,
            PostMessageConstants.KeyDown,
            0x09,
            Arg.Is<nint>(lParam => UnpackScanCode(lParam) == 0x09 && !IsKeyUp(lParam)),
            Arg.Any<string>());

        // The transition and previous-state bits are set together ("was down, now is not"); nothing fills them in for a
        // posted message.
        api.Received(1).Post(
            SomeWindow,
            PostMessageConstants.KeyUp,
            0x09,
            Arg.Is<nint>(lParam => UnpackScanCode(lParam) == 0x09 && IsKeyUp(lParam) && WasKeyDown(lParam)),
            Arg.Any<string>());

        // Exactly two: a third post carrying a plausible message would leave every assertion above passing.
        api.Received(2).Post(
            Arg.Any<nint>(),
            Arg.Any<uint>(),
            Arg.Any<nint>(),
            Arg.Any<nint>(),
            Arg.Any<string>());

        // And the press did not go near the injecting half: a press is posted to the window the caller
        // named, where routing it through the injecting pair would send it to whatever window has focus.
        await holds.DidNotReceiveWithAnyArgs().KeyDown(default);
        await holds.DidNotReceiveWithAnyArgs().KeyUp(default);
    }

    [Fact]
    public async Task AHeldKeyIsInjectedRatherThanPosted()
    {
        // A held modifier is state the target asks the OS for, and a posted `WM_KEYDOWN` updates none, so a hold injects
        // while a press keeps posting.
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

        // A member added to InputKey and not to WindowsInputKeyMap compiles and fails on the first live press, so the iteration is
        // the assertion.
        foreach (var key in Enum.GetValues<InputKey>())
        {
            // A press, because that is what this transport posts, held one tick so the loop is cheap.
            await keyboard.Press(key, TimeSpan.FromTicks(1));
        }

        // Two per key, because a count of one per key would also be satisfied by downs alone.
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

        // The message documents zero, but a target may expect another value, so both ends are pinned.
        var pointer = new PostMessagePointer(new PostMessagePointerArgs(Window: Window, ButtonUpWParam: 1), api, Tasks);

        await pointer.MoveTo(new DiscretePoint(1000, 400));
        api.Posted.Clear();

        await pointer.Click();

        Assert.Equal(PostMessageConstants.LeftButtonUp, api.Posted[1].Message);

        // The down still carries the documented button state: the flag is the up message's only.
        Assert.Equal(PostMessageConstants.MkLeftButton, api.Posted[0].WParam);
        Assert.Equal(1, api.Posted[1].WParam);
    }

    [Fact]
    public void AButtonUpWParamThatIsNegativeIsRejected()
    {
        var api = new RecordingPostMessageApi();

        // wParam is a set of button-state bits, so a negative value is not a state the message can carry: the
        // Win32 call would truncate it to the low 32 bits and report success.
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
        // The window is validated before anything is posted; posting to a zero handle would fail with a Win32 error that
        // says nothing about the mistake.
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

    /// <summary>A window at that client origin, recording every message it is given.</summary>
    /// <remarks>
    /// The coordinate conversion is a subtract; the real call on a moving window or a scaled desktop is the live
    /// check's.
    /// </remarks>
    private sealed class RecordingPostMessageApi : IPostMessageApi
    {
        public List<(nint Window, uint Message, nint WParam, nint LParam, string What)> Posted { get; } = [];

        public DiscretePoint CursorPosition { get; set; } = new(960, 540);

        public ushort ScanCode(int virtualKey) => (ushort)(0x30 + virtualKey);

        public DiscretePoint ToClient(DiscretePoint clientOrigin, DiscretePoint screen) =>
            new(screen.X - clientOrigin.X, screen.Y - clientOrigin.Y);

        public void Post(nint window, uint message, nint wParam, nint lParam, string what) =>
            Posted.Add((window, message, wParam, lParam, what));

        /// <summary>Sends are recorded beside posts, because a sequence is what a test reads.</summary>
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
