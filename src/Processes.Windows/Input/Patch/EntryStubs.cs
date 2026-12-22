using System.Buffers.Binary;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Provides the x64 machine code that a patch writes over a function's entry point.</summary>
/// <remarks>
/// Three stubs replace their function. The <c>TrackMouseEvent</c> patch, <see cref="ShiftMouseLeavePatch"/>, clears a
/// flag and then runs the bytes it displaced. <see cref="IPeImageReader"/> refuses 32-bit images.
/// </remarks>
public static class EntryStubs
{
    /// <summary>The offset of <c>dwFlags</c>, the second field of <c>TRACKMOUSEEVENT</c>.</summary>
    private const int MouseLeaveFlagsDisplacement = 4;

    /// <summary>The length of an <c>FF 25</c> thunk, which the mouse-leave patch relocates.</summary>
    private const int ThunkLength = 6;

    /// <summary>The number of displaced bytes the mouse-leave patch carries over.</summary>
    private const int RelocatedLength = ThunkLength;

    /// <summary>Gets a stub that does nothing and returns success: <c>mov eax, 1; ret</c>.</summary>
    public static ReadOnlyMemory<byte> ReturnTrue { get; } = new byte[] { 0xB8, 0x01, 0x00, 0x00, 0x00, 0xC3 };

    /// <summary>Builds a stub that writes a fixed point to the caller's <c>POINT*</c> and returns success.</summary>
    /// <param name="x">The x-coordinate to report, in the caller's coordinate space; screen pixels for <c>GetCursorPos</c>.</param>
    /// <param name="y">The y-coordinate to report.</param>
    /// <returns>The stub's machine code.</returns>
    /// <remarks>
    /// The point is part of the instructions, so the stub must be rebuilt for each move. A <see langword="null"/>
    /// <c>POINT*</c> faults rather than failing.
    /// </remarks>
    public static ReadOnlyMemory<byte> ReturnPoint(int x, int y)
    {
        byte[] stub =
        [
            0x50,                                                       // push rax
            0x48, 0x89, 0xC8,                                           // mov  rax, rcx
            0xC7, 0x00, 0x00, 0x00, 0x00, 0x00,                         // mov  dword ptr [rax], x
            0xC7, 0x40, 0x04, 0x00, 0x00, 0x00, 0x00,                   // mov  dword ptr [rax+4], y
            0x58,                                                       // pop  rax
            0xB0, 0x01,                                                 // mov  al, 1
            0xC3,                                                       // ret
        ];

        BinaryPrimitives.WriteInt32LittleEndian(stub.AsSpan(6), x);
        BinaryPrimitives.WriteInt32LittleEndian(stub.AsSpan(13), y);

        return stub;
    }

    /// <summary>Builds a key-state stub that reports one key as down and every other key as up.</summary>
    /// <param name="virtualKey">The virtual-key code to report as down.</param>
    /// <returns>The stub's machine code.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="virtualKey"/> is negative or greater than 0xFF.</exception>
    public static ReadOnlyMemory<byte> HoldKeyState(int virtualKey)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(virtualKey);

        if (virtualKey > byte.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(virtualKey),
                virtualKey,
                "The virtual-key code must be from 0 to 0xFF.");
        }

        return new byte[]
        {
            0x80, 0xF9, (byte)virtualKey,       // cmp  cl, key
            0x0F, 0x94, 0xC0,                   // sete al
            0x66, 0xC1, 0xE0, 0x0F,             // shl  ax, 15
            0xC3,                               // ret
        };
    }

    /// <summary>The maximum number of keys <see cref="HoldKeyState(IReadOnlyList{int})"/> can report as down at once.</summary>
    /// <remarks>Four keys allow Shift, Ctrl, and Alt to be held around one other key.</remarks>
    public const int MaxHeldKeys = 4;

    /// <summary>Builds a key-state stub that reports each key in a set as down and every other key as up.</summary>
    /// <param name="virtualKeys">The virtual-key codes to report as down, from one to <see cref="MaxHeldKeys"/> of them.</param>
    /// <returns>The stub's machine code, which has the same length for every set.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="virtualKeys"/> is empty, has more than <see cref="MaxHeldKeys"/> keys, or contains a key that is
    /// negative or greater than 0xFF.
    /// </exception>
    /// <remarks>
    /// The stub makes <see cref="MaxHeldKeys"/> comparisons. Each but the last is followed by a <c>je</c> to the tail of
    /// <see cref="HoldKeyState(int)"/>, which sets the result from the zero flag. A shorter set repeats its last key, so
    /// that the stub for one set can replace the stub for another in place.
    /// </remarks>
    public static ReadOnlyMemory<byte> HoldKeyState(IReadOnlyList<int> virtualKeys)
    {
        if (virtualKeys.Count is 0 or > MaxHeldKeys)
        {
            throw new ArgumentOutOfRangeException(
                nameof(virtualKeys),
                virtualKeys.Count,
                $"The number of held keys must be from 1 to {MaxHeldKeys}.");
        }

        const int Compare = 3;
        const int Jump = 2;
        var stub = new List<byte>((MaxHeldKeys * (Compare + Jump)) - Jump + 8);

        for (var slot = 0; slot < MaxHeldKeys; slot++)
        {
            var key = HoldKeyState(virtualKeys[Math.Min(slot, virtualKeys.Count - 1)]).Span;

            stub.AddRange(key[..Compare]);                      // cmp  cl, key

            if (slot < MaxHeldKeys - 1)
            {
                // je to the tail, past the remaining comparisons. Each is a cmp and a je, except the last, which has no je.
                var ahead = ((MaxHeldKeys - slot - 2) * (Compare + Jump)) + Compare;

                stub.Add(0x74);
                stub.Add((byte)ahead);
            }
        }

        stub.AddRange(HoldKeyState(0).Span[Compare..]);         // sete al; shl ax, 15; ret

        return stub.ToArray();
    }

    /// <summary>Builds a patch that clears <c>TME_LEAVE</c> in the caller's structure and then runs the displaced code.</summary>
    /// <param name="displaced">The bytes at the function's head; the first six must be an <c>FF 25</c> thunk.</param>
    /// <returns>A seven-byte <c>and</c> instruction followed by the displaced thunk, with its displacement corrected.</returns>
    /// <exception cref="PeImageException">
    /// <paramref name="displaced"/> is shorter than six bytes or does not begin with an <c>FF 25</c> thunk.
    /// </exception>
    /// <remarks>
    /// The displaced thunk moves seven bytes, so its <c>rip</c>-relative displacement is reduced by seven. Only the
    /// <c>FF 25</c> form of a forwarded export can be relocated this way.
    /// </remarks>
    public static ReadOnlyMemory<byte> ShiftMouseLeavePatch(ReadOnlySpan<byte> displaced)
    {
        if (displaced.Length < RelocatedLength)
        {
            throw new PeImageException(
                $"The function's head is {displaced.Length} byte(s), but the patch must relocate its first {RelocatedLength}.");
        }

        if (displaced[0] != 0xFF || displaced[1] != 0x25)
        {
            throw new PeImageException(
                $"The function begins with {displaced[0]:X2} {displaced[1]:X2}, but the patch can relocate only an " +
                "FF 25 indirect jump.");
        }

        var patch = new byte[7 + RelocatedLength];

        // and dword ptr [rcx+4], 0xFFFFFFFD: clears bit 1 (TME_LEAVE) in the caller's dwFlags. The first argument,
        // the TRACKMOUSEEVENT*, is in rcx.
        patch[0] = 0x81;
        patch[1] = 0x61;
        patch[2] = MouseLeaveFlagsDisplacement;
        BinaryPrimitives.WriteUInt32LittleEndian(patch.AsSpan(3), 0xFFFFFFFD);

        displaced[..RelocatedLength].CopyTo(patch.AsSpan(7));

        // The thunk runs seven bytes later, so its rip-relative displacement is seven less.
        var displacement = BinaryPrimitives.ReadInt32LittleEndian(patch.AsSpan(9));

        BinaryPrimitives.WriteInt32LittleEndian(patch.AsSpan(9), displacement - 7);

        return patch;
    }

    /// <summary>The number of bytes of a function's head that <see cref="IsStubbed"/> needs to recognize any stub.</summary>
    public const int SignatureLength = 21;

    /// <summary>Determines whether a function's head already holds one of these stubs.</summary>
    /// <param name="head">The first <see cref="SignatureLength"/> bytes at the function's head.</param>
    /// <returns>
    /// <see langword="true"/> if <paramref name="head"/> begins with one of these stubs; otherwise, <see langword="false"/>,
    /// including when it is shorter than the stub.
    /// </returns>
    /// <remarks>A session that did not restore its patches leaves its stubs behind.</remarks>
    public static bool IsStubbed(ReadOnlySpan<byte> head)
    {
        // The no-op stub.
        if (head.Length >= ReturnTrue.Length && head[..ReturnTrue.Length].SequenceEqual(ReturnTrue.Span))
        {
            return true;
        }

        // The position stub. Its coordinates are part of the instructions, so only the bytes before and after them are
        // compared.
        var position = ReturnPoint(0, 0).Span;

        if (head.Length >= position.Length &&
            head[..6].SequenceEqual(position[..6]) &&
            head[17..].SequenceEqual(position[17..]))
        {
            return true;
        }

        // The one-key stub. The byte at index 2 is the key, so it is not compared.
        var keyState = HoldKeyState(0).Span;

        if (head.Length >= keyState.Length &&
            head[..2].SequenceEqual(keyState[..2]) &&
            head[3..keyState.Length].SequenceEqual(keyState[3..]))
        {
            return true;
        }

        // The held-set stub: a comparison, a short je, and the next comparison, for any keys.
        if (head.Length >= 7 &&
            head[..2].SequenceEqual(keyState[..2]) &&
            head[3] == 0x74 &&
            head[5..7].SequenceEqual(keyState[..2]))
        {
            return true;
        }

        // The mouse-leave patch: a seven-byte `and`, the same in every patch, followed by the FF 25 thunk it displaced,
        // whose displacement varies.
        var mouseLeave = ShiftMouseLeavePatch([0xFF, 0x25, 0x00, 0x00, 0x00, 0x00]).Span;

        return head.Length >= mouseLeave.Length &&
            head[..7].SequenceEqual(mouseLeave[..7]) &&
            head[7] == 0xFF &&
            head[8] == 0x25;
    }
}
