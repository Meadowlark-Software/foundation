using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>Clicks by posting mouse messages to a window instead of injecting input.</summary>
/// <remarks>
/// <para>
/// It needs no focus, and <see cref="PostMessageInputComposer"/> creates it for one window. A posted message updates no
/// key or cursor state, is not seen by hooks, and cannot replace <c>WM_INPUT</c>. A refused post throws, but a message
/// Windows drops for a higher-integrity target does not.
/// </para>
/// <para>
/// This class is not thread-safe.
/// </para>
/// </remarks>
internal sealed class PostMessagePointer : IPointer
{
    private readonly IWindow _window;

    /// <summary>The origin of the window's client area, read once at construction.</summary>
    private readonly DiscretePoint _clientOrigin;
    private readonly IPostMessageApi _api;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _hold;
    private readonly bool _synchronousButtons;
    private readonly nint _buttonUpWParam;

    /// <summary>The last point passed to <see cref="MoveTo"/>, in virtual-screen pixels.</summary>
    /// <remarks>A button message carries this point; before the first move, it is the desktop cursor's position.</remarks>
    private DiscretePoint _requested;

    /// <summary>Initializes a new instance of the <see cref="PostMessagePointer"/> class.</summary>
    /// <param name="args">The window, and how its clicks are held and sent.</param>
    /// <param name="api">The API that posts and sends the messages.</param>
    /// <param name="timeProvider">The time provider that times how long a click is held.</param>
    public PostMessagePointer(PostMessagePointerArgs args, IPostMessageApi api, TimeProvider timeProvider)
    {
        var (window, hold, synchronousButtons, buttonUpWParam) = args;

        // A zero handle is not a window that refused a message, and posting to it would fail with a
        // Win32 error that says nothing about the actual mistake.
        if (window.Handle == 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(args),
                "A posted message needs a window; this handle is zero.");
        }

        // SendInputPointer's guard, for the same reason: a hold of zero or less puts the button's down
        // and up events inside one poll of the target, which it may see as neither.
        if (hold is { } requested)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(requested, TimeSpan.Zero, nameof(hold));
        }

        // A button-state word is a set of bits, so a negative one is not a state the message can carry and
        // would be truncated to the low 32 bits by the Win32 call rather than refused by it.
        ArgumentOutOfRangeException.ThrowIfNegative(buttonUpWParam);

        _window = window;
        _clientOrigin = new DiscretePoint(window.GetLayout().ClientLeft, window.GetLayout().ClientTop);
        _api = api;
        _timeProvider = timeProvider;
        _hold = hold ?? InputConstants.DefaultHold;
        _synchronousButtons = synchronousButtons;
        _buttonUpWParam = buttonUpWParam;
        _requested = api.CursorPosition;
    }

    /// <summary>Gets the position of the desktop cursor, which posted messages do not move.</summary>
    /// <remarks>This is not the last posted point.</remarks>
    public ValueTask<DiscretePoint> GetPosition() => ValueTask.FromResult(_api.CursorPosition);

    /// <inheritdoc />
    public ValueTask MoveTo(DiscretePoint screen)
    {
        _requested = screen;
        var client = _api.ToClient(_clientOrigin, screen);

        // A click holds its button only between its own two messages, so a move never carries a button state.
        return Post(
            PostMessageConstants.MouseMove,
            0,
            PostMessageParameters.Point(client),
            $"move to ({screen.X},{screen.Y})");
    }

    /// <summary>Presses the left button, with the modifier bits in the message's <c>wParam</c>.</summary>
    /// <param name="modifiers">The modifiers the message carries.</param>
    /// <exception cref="ArgumentOutOfRangeException">A modifier has no bit in a mouse message.</exception>
    private ValueTask LeftDown(PointerModifiers modifiers)
    {
        var client = _api.ToClient(_clientOrigin, _requested);

        return Button(
            PostMessageConstants.LeftButtonDown,
            PostMessageConstants.MkLeftButton | Bits(modifiers),
            PostMessageParameters.Point(client),
            $"left button down at ({_requested.X},{_requested.Y})" + ModifierNote(modifiers));
    }

    /// <summary>Releases the left button, with the modifier bits in the message's <c>wParam</c>.</summary>
    /// <param name="modifiers">The modifiers the message carries.</param>
    /// <exception cref="ArgumentOutOfRangeException">A modifier has no bit in a mouse message.</exception>
    /// <remarks>The <c>wParam</c> also includes <see cref="_buttonUpWParam"/>.</remarks>
    private ValueTask LeftUp(PointerModifiers modifiers)
    {
        var client = _api.ToClient(_clientOrigin, _requested);

        return Button(
            PostMessageConstants.LeftButtonUp,
            _buttonUpWParam | Bits(modifiers),
            PostMessageParameters.Point(client),
            $"left button up at ({_requested.X},{_requested.Y})" + ModifierNote(modifiers));
    }

    /// <summary>Gets the <c>MK_*</c> bits for a set of modifiers.</summary>
    /// <param name="modifiers">The modifiers of a click.</param>
    /// <returns>The bits to include in the message's <c>wParam</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A modifier has no bit in a mouse message.</exception>
    private static nint Bits(PointerModifiers modifiers) => modifiers switch
    {
        PointerModifiers.None => 0,
        PointerModifiers.Ctrl => PostMessageConstants.MkControl,
        PointerModifiers.Shift => PostMessageConstants.MkShift,
        _ => throw new ArgumentOutOfRangeException(
            nameof(modifiers),
            modifiers,
            "this transport carries a click's modifiers in the message's own button-state word, which has a bit for " +
            "Control and for Shift and none for Alt — so a flag outside the set is refused rather than posted as an " +
            "unmodified click"),
    };

    /// <summary>Describes the modifiers a message carries, for an exception message.</summary>
    private static string ModifierNote(PointerModifiers modifiers) =>
        modifiers == PointerModifiers.None ? string.Empty : FormattableString.Invariant($" with {modifiers}");

    /// <inheritdoc />
    /// <remarks>The modifiers are carried by both button messages, but not by a preceding move.</remarks>
    public async ValueTask Click(PointerModifiers modifiers = PointerModifiers.None)
    {
        await LeftDown(modifiers);

        await Task.Delay(_hold, _timeProvider);

        await LeftUp(modifiers);
    }

    /// <summary>Presses the right button.</summary>
    private ValueTask RightDown()
    {
        var client = _api.ToClient(_clientOrigin, _requested);

        return Button(
            PostMessageConstants.RightButtonDown,
            PostMessageConstants.MkRightButton,
            PostMessageParameters.Point(client),
            $"right button down at ({_requested.X},{_requested.Y})");
    }

    /// <summary>Releases the right button.</summary>
    private ValueTask RightUp()
    {
        var client = _api.ToClient(_clientOrigin, _requested);

        return Button(
            PostMessageConstants.RightButtonUp,
            _buttonUpWParam,
            PostMessageParameters.Point(client),
            $"right button up at ({_requested.X},{_requested.Y})");
    }

    /// <inheritdoc />
    /// <remarks>The button is held as long as in <see cref="Click"/>.</remarks>
    public async ValueTask RightClick()
    {
        await RightDown();

        await Task.Delay(_hold, _timeProvider);

        await RightUp();
    }

    /// <summary>Posts or sends a button message, as this pointer was configured.</summary>
    /// <exception cref="TimeoutException">A sent message is not answered before the timeout.</exception>
    private ValueTask Button(uint message, nint wParam, nint lParam, string what)
    {
        if (!_synchronousButtons)
        {
            return Post(message, wParam, lParam, what);
        }

        var (_, answered) = _api.Send(_window.Handle, message, wParam, lParam, what);

        if (!answered)
        {
            throw new TimeoutException(
                $"The window did not answer a sent {what} within {PostMessageConstants.SendTimeoutMilliseconds} " +
                "ms. A sent button is answered before the call returns, so no answer means no click — and a move " +
                "recorded from it would be a move the target was never told to make.");
        }

        return ValueTask.CompletedTask;
    }

    private ValueTask Post(uint message, nint wParam, nint lParam, string what)
    {
        _api.Post(_window.Handle, message, wParam, lParam, what);

        return ValueTask.CompletedTask;
    }
}
