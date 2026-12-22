using System.Diagnostics.CodeAnalysis;

namespace Meadowlark.Foundation.Processes.Input;

/// <summary>Represents an input surface over one transport's pointer and keyboard.</summary>
/// <remarks>
/// <para>
/// A click with modifiers both holds the modifier keys and sets the modifier flags on the click. The injected transport
/// reads real key state, and a posted click reads only the flags.
/// </para>
/// <para>
/// Held keys are released in reverse order, even if the click or press fails.
/// </para>
/// </remarks>
[SuppressMessage(
    "Naming",
    "CA1720:Identifier contains type name",
    Justification = "Pointer is the mouse pointer, a domain word rather than a type name.")]
public sealed class ChordedInput : IInputSurface
{
    private readonly IPointer _pointer;
    private readonly IKeyboard _keyboard;

    /// <summary>Initializes a new instance of the <see cref="ChordedInput"/> class.</summary>
    /// <param name="pointer">The pointer that moves and clicks.</param>
    /// <param name="keyboard">The keyboard that presses and holds keys.</param>
    public ChordedInput(IPointer pointer, IKeyboard keyboard)
    {
        _pointer = pointer;
        _keyboard = keyboard;
    }

    /// <inheritdoc />
    public bool HoldsKeys => _keyboard.CanPress;

    /// <inheritdoc />
    public ValueTask MoveTo(DiscretePoint screen) => _pointer.MoveTo(screen);

    /// <inheritdoc />
    [SuppressMessage(
        "ApiDesign",
        "RS0027:API with optional parameter(s) should have the most parameters amongst its public overloads",
        Justification = "The overloads differ in their second parameter's type, so a call never changes which it means.")]
    public ValueTask Press(InputKey key, TimeSpan? hold = null) => _keyboard.Press(key, hold);

    /// <inheritdoc />
    public async ValueTask Press(InputKey key, PointerModifiers modifiers)
    {
        var keys = KeysOf(modifiers);
        var held = new List<InputKey>(keys.Count);

        try
        {
            foreach (var modifier in keys)
            {
                await _keyboard.KeyDown(modifier).ConfigureAwait(false);
                held.Add(modifier);
            }

            await _keyboard.Press(key).ConfigureAwait(false);
        }
        finally
        {
            // Runs after a failure too, so no modifier key stays down.
            for (var index = held.Count - 1; index >= 0; index--)
            {
                await _keyboard.KeyUp(held[index]).ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc />
    public async ValueTask Click(PointerModifiers modifiers = PointerModifiers.None)
    {
        if (modifiers == PointerModifiers.None)
        {
            await _pointer.Click().ConfigureAwait(false);

            return;
        }

        var keys = KeysOf(modifiers);

        if (!_keyboard.CanPress)
        {
            throw new InvalidOperationException(
                $"A click with {modifiers} held needs a keyboard, but this surface cannot press keys. Check HoldsKeys " +
                "before the click.");
        }

        var held = new List<InputKey>(keys.Count);

        try
        {
            foreach (var key in keys)
            {
                await _keyboard.KeyDown(key).ConfigureAwait(false);
                held.Add(key);
            }

            await _pointer.Click(modifiers).ConfigureAwait(false);
        }
        finally
        {
            // Runs after a failure too, so no modifier key stays down.
            for (var index = held.Count - 1; index >= 0; index--)
            {
                await _keyboard.KeyUp(held[index]).ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc />
    public ValueTask RightClick() => _pointer.RightClick();

    /// <summary>Gets the keys a set of modifiers names, and throws for a flag that has no key.</summary>
    /// <remarks>
    /// Dropping a flag without a key would give the click a different meaning on the posted transport, which reads the
    /// flags, than on the injected one, which reads the keys.
    /// </remarks>
    private static List<InputKey> KeysOf(PointerModifiers modifiers)
    {
        var keys = new List<InputKey>(1);

        foreach (var flag in Enum.GetValues<PointerModifiers>())
        {
            if (flag == PointerModifiers.None || !modifiers.HasFlag(flag))
            {
                continue;
            }

            keys.Add(flag switch
            {
                PointerModifiers.Ctrl => InputKey.Ctrl,
                PointerModifiers.Shift => InputKey.Shift,
                _ => throw new ArgumentOutOfRangeException(
                    nameof(modifiers),
                    flag,
                    "No key is mapped to this modifier."),
            });
        }

        return keys;
    }
}
