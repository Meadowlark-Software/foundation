using System.Diagnostics.CodeAnalysis;

namespace Meadowlark.Foundation.Processes.Input;

/// <summary>Represents an input surface over one transport's pointer and keyboard.</summary>
/// <remarks>
/// <para>
/// A modified click both holds the modifier keys and sets the modifier flags on the click, because the injected
/// transport reads real key state and a posted click reads only the flags.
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
            // Reverse order, as the modified click unwinds, so a failure never leaves a modifier down.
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
                $"This click carries {modifiers}, and a modified click is the modifier held through the click as well " +
                "as named in it: this session holds no keyboard, so sending the flag alone would be a different " +
                "gesture to the target. Refuse it by name, or ask HoldsKeys before the gesture");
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
            // Reverse order, so a chord built as Ctrl+Shift unwinds as Shift+Ctrl: the same discipline a person's
            // fingers have, and the one that keeps a failure from leaving a modifier down.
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
    /// A flag without a key is refused, not dropped, because the posted transport could honor a flag the injected one
    /// cannot, and the gesture would mean different things on the two.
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
                    "no key is mapped to this modifier, so the chord cannot be held around the click"),
            });
        }

        return keys;
    }
}
