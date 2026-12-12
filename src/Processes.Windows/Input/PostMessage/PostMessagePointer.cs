using Meadowlark.Foundation.Processes;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>
/// Issues clicks by posting window messages to the target's window instead of injecting input.
/// </summary>
/// <remarks>
/// <para>
/// Needs no focus. Never what <see cref="IPointer"/> resolves to from the container: made by
/// <see cref="PostMessageInputComposer"/> for one window.
/// </para>
/// <para>
/// A posted message is not input: it updates no key or cursor state, no <c>WH_KEYBOARD</c> hook sees it, and it cannot
/// stand in for <c>WM_INPUT</c>. A refused post throws, but one UIPI drops returns success.
/// </para>
/// <para>
/// Points are converted from virtual-screen to client pixels through the window's origin, which is why this is not an
/// <c>ISendInputApi</c>. Not thread-safe.
/// </para>
/// </remarks>
internal sealed class PostMessagePointer : IPointer
{
    private readonly IWindow _window;

    /// <summary>The client area's own origin, read once at construction.</summary>
    /// <remarks>
    /// Read once rather than per click: a window's client origin does not move while the transport is
    /// driven, and threading <c>IWindow</c> means the layout comes from the seam that already owns the
    /// answer.
    /// </remarks>
    private readonly DiscretePoint _clientOrigin;
    private readonly IPostMessageApi _api;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _hold;
    private readonly bool _synchronousButtons;
    private readonly nint _buttonUpWParam;

    /// <summary>The last point a caller asked for, in virtual-screen pixels.</summary>
    /// <remarks>
    /// A button message has to carry a position and this transport can observe none, so a click with
    /// no preceding <see cref="MoveTo"/> presses wherever the last request put the pointer, starting
    /// from the OS cursor's position.
    /// </remarks>
    private DiscretePoint _requested;

    /// <param name="args">The window and how its clicks are held and sent.</param>
    /// <param name="api">Posts and sends the messages.</param>
    /// <param name="timeProvider">Times how long a click is held.</param>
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
        ArgumentOutOfRangeException.ThrowIfNegative(buttonUpWParam, nameof(buttonUpWParam));

        _window = window;
        _clientOrigin = new DiscretePoint(window.GetLayout().ClientLeft, window.GetLayout().ClientTop);
        _api = api;
        _timeProvider = timeProvider;
        _hold = hold ?? InputConstants.DefaultHold;
        _synchronousButtons = synchronousButtons;
        _buttonUpWParam = buttonUpWParam;
        _requested = api.CursorPosition;
    }

    /// <summary>
    /// Where the OS cursor is, which this transport never moves and a posted message never changes.
    /// </summary>
    /// <remarks>
    /// Deliberately not the last posted point, which would agree by construction; the miss is the reading.
    /// </remarks>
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

    /// <summary>Presses the left button, with the modifier bits in the message's own <c>wParam</c>.</summary>
    /// <param name="modifiers">Which modifiers the target is to read from this message.</param>
    /// <exception cref="ArgumentOutOfRangeException">A flag this transport cannot carry.</exception>
    private ValueTask LeftDown(PointerModifiers modifiers)
    {
        var client = _api.ToClient(_clientOrigin, _requested);

        return Button(
            PostMessageConstants.LeftButtonDown,
            PostMessageConstants.MkLeftButton | Bits(modifiers),
            PostMessageParameters.Point(client),
            $"left button down at ({_requested.X},{_requested.Y})" + ModifierNote(modifiers));
    }

    /// <summary>Releases the left button, with the modifier bits in the message's own <c>wParam</c>.</summary>
    /// <param name="modifiers">Which modifiers the target is to read from this message.</param>
    /// <exception cref="ArgumentOutOfRangeException">A flag this transport cannot carry.</exception>
    /// <remarks>
    /// Carries the modifiers too, since <c>wParam</c> is the state at that moment; <see cref="_buttonUpWParam"/> is OR'd in.
    /// That word is a parameter: the message documents zero, but a target may expect another value.
    /// </remarks>
    private ValueTask LeftUp(PointerModifiers modifiers)
    {
        var client = _api.ToClient(_clientOrigin, _requested);

        return Button(
            PostMessageConstants.LeftButtonUp,
            _buttonUpWParam | Bits(modifiers),
            PostMessageParameters.Point(client),
            $"left button up at ({_requested.X},{_requested.Y})" + ModifierNote(modifiers));
    }

    /// <summary>The <c>MK_*</c> bits a set of modifiers is worth, or a refusal for one this word cannot carry.</summary>
    /// <param name="modifiers">The modifiers a click was given.</param>
    /// <returns>The bits to OR into the message's <c>wParam</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A flag with no bit in a mouse message.</exception>
    /// <remarks>
    /// Refused rather than dropped: an ignored modifier is a different gesture to the target.
    /// </remarks>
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

    /// <summary>The modifiers a message carried, for the transcript line.</summary>
    private static string ModifierNote(PointerModifiers modifiers) =>
        modifiers == PointerModifiers.None ? string.Empty : FormattableString.Invariant($" with {modifiers}");

    /// <inheritdoc />
    /// <remarks>
    /// The hold is for the target's polling, not the transport's latency. Modifiers ride both button messages but not the
    /// preceding move, since they are known only at the click.
    /// </remarks>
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
    /// <remarks>
    /// The hold is the left click's, for <see cref="Click"/>'s reason.
    /// </remarks>
    public async ValueTask RightClick()
    {
        await RightDown();

        await Task.Delay(_hold, _timeProvider);

        await RightUp();
    }

    /// <summary>
    /// Delivers a button message, posted or sent according to how this pointer was built.
    /// </summary>
    /// <remarks>
    /// A posted button is queued and forgotten; a sent one is answered before returning. An unanswered send throws: a button
    /// nobody answered is a click that did not happen.
    /// </remarks>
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
