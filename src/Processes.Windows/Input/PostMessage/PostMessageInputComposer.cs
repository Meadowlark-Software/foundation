using Meadowlark.Foundation.Processes.Windows.Input.SendInput;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>Provides methods that create posted input for a window.</summary>
/// <remarks>
/// Posted input needs no focus and leaves the user's mouse where it is, except that holding a key injects it, which needs
/// focus. A program that asks Windows where the cursor is, or whether a key is down, ignores what a posted message says;
/// <see cref="Meadowlark.Foundation.Processes.Windows.Input.Patch.PatchedInputComposer"/> makes it read what the
/// messages mean.
/// </remarks>
public sealed class PostMessageInputComposer
{
    private readonly IPostMessageApi _api;
    private readonly TimeProvider _timeProvider;

    /// <summary>The injected keyboard that holds a key, because a held key is state a posted message cannot set.</summary>
    /// <remarks>The concrete <see cref="SendInputKeyboard"/>, because <see cref="IKeyboard"/> may resolve to posted input.</remarks>
    private readonly IKeyboard _holds;

    /// <summary>Initializes a new instance of the <see cref="PostMessageInputComposer"/> class.</summary>
    /// <param name="api">The API that posts and sends the messages.</param>
    /// <param name="timeProvider">The time provider that times how long a click or a key press is held.</param>
    /// <param name="holds">The injected keyboard that holds a key down.</param>
    public PostMessageInputComposer(
        IPostMessageApi api,
        TimeProvider timeProvider,
        SendInputKeyboard holds)
    {
        _api = api;
        _timeProvider = timeProvider;
        _holds = holds;
    }

    /// <summary>Creates a pointer and keyboard that post input to a window.</summary>
    /// <param name="window">The target window.</param>
    /// <param name="hold">
    /// How long a click or a key press holds down, or <see langword="null"/> for <see cref="InputConstants.DefaultHold"/>.
    /// </param>
    /// <param name="synchronousButtons">
    /// <see langword="true"/> to send button messages and wait for the window to process them; <see langword="false"/> to
    /// post them.
    /// </param>
    /// <param name="buttonUpWParam">
    /// The <c>wParam</c> of a button-up message. Windows documents zero; use another value for a target that expects it.
    /// </param>
    /// <returns>The pointer and keyboard.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The handle of <paramref name="window"/> is zero, <paramref name="hold"/> is zero or negative, or
    /// <paramref name="buttonUpWParam"/> is negative.
    /// </exception>
    /// <remarks>
    /// A sent button message that the window does not answer before the timeout throws <see cref="TimeoutException"/>.
    /// </remarks>
    public PostMessageInput For(
        IWindow window,
        TimeSpan? hold = null,
        bool synchronousButtons = false,
        nint buttonUpWParam = 0) =>
        new(
            new PostMessagePointer(
                new PostMessagePointerArgs(
                    Window: window,
                    Hold: hold,
                    SynchronousButtons: synchronousButtons,
                    ButtonUpWParam: buttonUpWParam),
                _api,
                _timeProvider),
            new PostMessageKeyboard(new PostMessageKeyboardArgs(window.Handle, _holds), _api, _timeProvider));

    /// <summary>Creates the hover messages for a window.</summary>
    /// <param name="window">The target window.</param>
    /// <returns>The hover messages for <paramref name="window"/>.</returns>
    public PostMessageHover HoverFor(IWindow window) => new PostMessageHover(window, _api);
}
