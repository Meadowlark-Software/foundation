using Meadowlark.Foundation.Processes.Windows.Input.SendInput;
using Meadowlark.Foundation.Processes;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>Composes a <see cref="PostMessagePointer"/> and <see cref="PostMessageKeyboard"/> for one window.</summary>
/// <remarks>
/// The window is a per-call argument rather than configuration, and composing here avoids an
/// <see cref="IPointer"/> registration that would collide with the injected one.
/// </remarks>
public sealed class PostMessageInputComposer
{
    private readonly IPostMessageApi _api;
    private readonly TimeProvider _timeProvider;

    /// <summary>The injected keyboard a <i>hold</i> goes through: a hold is state and has to be real.</summary>
    /// <remarks>
    /// The concrete send-input keyboard rather than the graph's <c>IKeyboard</c>, because in a patched session that
    /// <i>is</i> this transport, so resolving it here would ask this type to build itself.
    /// </remarks>
    private readonly IKeyboard _holds;

    /// <summary>Creates the composer.</summary>
    /// <param name="api">Posts and sends the messages.</param>
    /// <param name="timeProvider">Times how long a click or a press is held.</param>
    /// <param name="holds">The keyboard a held key goes through.</param>
    public PostMessageInputComposer(
        IPostMessageApi api,
        TimeProvider timeProvider,
        SendInputKeyboard holds)
    {
        _api = api;
        _timeProvider = timeProvider;
        _holds = holds;
    }

    /// <summary>The pointer and keyboard that post to <paramref name="window"/>.</summary>
    /// <param name="window">The target window, whose client origin the posted points are measured from.</param>
    /// <param name="hold">How long a click and a press stay down; the default is <see cref="InputConstants.DefaultHold"/>.</param>
    /// <param name="synchronousButtons">
    /// Whether a button is sent and waited for instead of posted (see <see cref="PostMessagePointer"/>).
    /// </param>
    /// <param name="buttonUpWParam">
    /// What the button-<i>up</i> message carries in <c>wParam</c>: zero is documented, a non-zero value
    /// suits a target that expects another (see
    /// <see cref="PostMessagePointer.LeftUp(Processes.Input.PointerModifiers)"/>).
    /// </param>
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

    /// <summary>The hover sequence for <paramref name="window"/>, which is a separate claim from a move.</summary>
    /// <param name="window">The target window, whose client origin the posted points are measured from.</param>
    public PostMessageHover HoverFor(IWindow window) => new PostMessageHover(window, _api);
}
