using System.Buffers.Binary;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>
/// The machine code a patch writes into an entry point, and the shape checks that must hold before it does.
/// </summary>
/// <remarks>
/// <para>
/// x64 encodings whose mistakes are jumps into nonsense, so each is a named function a test pins; <see cref="IPeImageReader"/>
/// refuses PE32 images.
/// </para>
/// <para>
/// Three stubs replace their function; <c>TrackMouseEvent</c>'s must clear a flag and then run the displaced bytes,
/// hence <see cref="ShiftMouseLeavePatch"/> and its shape requirement.
/// </para>
/// </remarks>
public static class EntryStubs
{
    /// <summary>The caller's structure offset the mouse-leave patch clears a bit in.</summary>
    /// <remarks><c>dwFlags</c> is the second field of <c>TRACKMOUSEEVENT</c>, so this is four bytes in.</remarks>
    private const int MouseLeaveFlagsDisplacement = 4;

    /// <summary>The length of a <c>FF 25</c> thunk, which is what the mouse-leave patch relocates.</summary>
    private const int ThunkLength = 6;

    /// <summary>How many bytes of the displaced head the mouse-leave patch needs to carry over.</summary>
    private const int RelocatedLength = ThunkLength;

    /// <summary><c>mov eax, 1; ret</c> — an entry point that does nothing and reports success.</summary>
    public static ReadOnlyMemory<byte> ReturnTrue { get; } = new byte[] { 0xB8, 0x01, 0x00, 0x00, 0x00, 0xC3 };

    /// <summary>
    /// An entry point that reports a fixed cursor position, which is the position half a posted click cannot
    /// supply.
    /// </summary>
    /// <param name="x">The position's x, in the coordinate space the caller expects — screen pixels for
    /// <c>GetCursorPos</c>.</param>
    /// <param name="y">The position's y.</param>
    /// <remarks>
    /// The point is baked into the instructions, so the stub is rebuilt on every move. A null <c>POINT*</c> faults rather
    /// than failing, which is accepted because a fault is loud.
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

    /// <summary>
    /// An entry point that reports one key held and every other key released, which is the half a posted key
    /// message cannot supply.
    /// </summary>
    /// <param name="virtualKey">The virtual-key code to report as held.</param>
    /// <remarks>Any other key answers zero (not held).</remarks>
    public static ReadOnlyMemory<byte> HoldKeyState(int virtualKey)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(virtualKey);

        if (virtualKey > byte.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(virtualKey),
                virtualKey,
                "A virtual-key code is a byte in a key message, so one above 0xFF cannot be " +
                "expressed in the stub's comparison and would silently report the wrong key.");
        }

        return new byte[]
        {
            0x80, 0xF9, (byte)virtualKey,       // cmp  cl, key
            0x0F, 0x94, 0xC0,                   // sete al
            0x66, 0xC1, 0xE0, 0x0F,             // shl  ax, 15
            0xC3,                               // ret
        };
    }

    /// <summary>How many keys <see cref="HoldKeyState(IReadOnlyList{int})"/> can report held at once.</summary>
    /// <remarks>Shift, Control and Alt around a fourth key.</remarks>
    public const int MaxHeldKeys = 4;

    /// <summary>
    /// An entry point that reports every key in a set held and every other key released, so a modifier stays down
    /// through the key it modifies.
    /// </summary>
    /// <param name="virtualKeys">The virtual-key codes to report as held: one to <see cref="MaxHeldKeys"/>.</param>
    /// <returns>
    /// <see cref="MaxHeldKeys"/> comparisons, each but the last followed by a <c>je</c> to the shared tail of
    /// <see cref="HoldKeyState(int)"/>, which sets the result from the zero flag. A shorter set repeats its last key, so
    /// every set is the same length and a patch holding one can be replaced by another in place.
    /// </returns>
    public static ReadOnlyMemory<byte> HoldKeyState(IReadOnlyList<int> virtualKeys)
    {
        if (virtualKeys.Count is 0 or > MaxHeldKeys)
        {
            throw new ArgumentOutOfRangeException(
                nameof(virtualKeys),
                virtualKeys.Count,
                $"A held set is one to {MaxHeldKeys} key(s), which is the room the stub has for its comparisons.");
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
                // je to the tail: past the comparisons still to come, each a cmp and a je but the last.
                var ahead = ((MaxHeldKeys - slot - 2) * (Compare + Jump)) + Compare;

                stub.Add(0x74);
                stub.Add((byte)ahead);
            }
        }

        stub.AddRange(HoldKeyState(0).Span[Compare..]);         // sete al; shl ax, 15; ret

        return stub.ToArray();
    }

    /// <summary>
    /// Clears <c>TME_LEAVE</c> in the caller's structure and then runs the function it displaced.
    /// </summary>
    /// <param name="displaced">
    /// The bytes at the function's head, at least the first six — which must be a <c>FF 25</c> thunk.
    /// </param>
    /// <returns>
    /// The seven-byte <c>and</c>, followed by the displaced thunk with its displacement corrected.
    /// </returns>
    /// <exception cref="PeImageException">
    /// The displaced head is not a <c>FF 25</c> thunk, so the correction below would move the jump somewhere
    /// else.
    /// </exception>
    /// <remarks>
    /// The patch runs seven bytes ahead of the displaced instructions, so their <c>rip</c>-relative displacement is reduced
    /// by seven. That is valid only for <c>FF 25</c> (the loader's forwarded-export thunk); anything else is refused rather
    /// than relocated by guess.
    /// </remarks>
    public static ReadOnlyMemory<byte> ShiftMouseLeavePatch(ReadOnlySpan<byte> displaced)
    {
        if (displaced.Length < RelocatedLength)
        {
            throw new PeImageException(
                $"The entry point's head is {displaced.Length} byte(s), and this patch has to carry the first " +
                $"{RelocatedLength} of them over. A head shorter than that is not code this patch can prefix.");
        }

        if (displaced[0] != 0xFF || displaced[1] != 0x25)
        {
            throw new PeImageException(
                $"The entry point begins {displaced[0]:X2} {displaced[1]:X2} where FF 25 was expected — a " +
                "rip-relative indirect jump, which is what a forwarded export's head is and what this patch's " +
                "correction of -7 is arithmetic for. Relocating any other form would move its jump somewhere " +
                "else, so this is refused rather than guessed at.");
        }

        var patch = new byte[7 + RelocatedLength];

        // and dword ptr [rcx+4], 0xFFFFFFFD — clears bit 1 (TME_LEAVE) in the caller's dwFlags. The register is
        // the first argument, which is where the TRACKMOUSEEVENT* arrives.
        patch[0] = 0x81;
        patch[1] = 0x61;
        patch[2] = MouseLeaveFlagsDisplacement;
        BinaryPrimitives.WriteUInt32LittleEndian(patch.AsSpan(3), 0xFFFFFFFD);

        displaced[..RelocatedLength].CopyTo(patch.AsSpan(7));

        // The displaced thunk's displacement, moved with it.
        var displacement = BinaryPrimitives.ReadInt32LittleEndian(patch.AsSpan(9));

        BinaryPrimitives.WriteInt32LittleEndian(patch.AsSpan(9), displacement - 7);

        return patch;
    }

    /// <summary>
    /// How many bytes of an entry point's head <see cref="IsStubbed"/> needs to answer.
    /// </summary>
    /// <remarks>The longest stub, the position one, is twenty-one bytes.</remarks>
    public const int SignatureLength = 21;

    /// <summary>
    /// Whether an entry point's head already holds one of these stubs.
    /// </summary>
    /// <param name="head">The bytes at the function's head; anything shorter than a signature answers <c>false</c>.</param>
    /// <remarks>
    /// A session that did not restore leaves its stubs, which would later read as the image's own code. Each
    /// signature is derived from its builder, so the two cannot drift.
    /// </remarks>
    public static bool IsStubbed(ReadOnlySpan<byte> head)
    {
        // `mov eax, 1; ret`, whole.
        if (head.Length >= ReturnTrue.Length && head[..ReturnTrue.Length].SequenceEqual(ReturnTrue.Span))
        {
            return true;
        }

        // The position stub: the coordinates are baked in, so its fixed head and tail identify it while the two
        // immediates between them are expected to differ from any canonical build.
        var position = ReturnPoint(0, 0).Span;

        if (head.Length >= position.Length &&
            head[..6].SequenceEqual(position[..6]) &&
            head[17..].SequenceEqual(position[17..]))
        {
            return true;
        }

        // The key-state stub: the key byte at index 2 is what varies, so the head either side of it identifies it.
        var keyState = HoldKeyState(0).Span;

        if (head.Length >= keyState.Length &&
            head[..2].SequenceEqual(keyState[..2]) &&
            head[3..keyState.Length].SequenceEqual(keyState[3..]))
        {
            return true;
        }

        // The held set's stub: a comparison, a short je, and the next comparison, whatever the keys.
        if (head.Length >= 7 &&
            head[..2].SequenceEqual(keyState[..2]) &&
            head[3] == 0x74 &&
            head[5..7].SequenceEqual(keyState[..2]))
        {
            return true;
        }

        // The mouse-leave patch: seven bytes of `and` followed by the six-byte thunk it displaced. The `and` is the
        // same for every head, so it is asked for rather than spelled; what follows must still be a thunk, because
        // that is the only form this patch ever carries over.
        var mouseLeave = ShiftMouseLeavePatch([0xFF, 0x25, 0x00, 0x00, 0x00, 0x00]).Span;

        return head.Length >= mouseLeave.Length &&
            head[..7].SequenceEqual(mouseLeave[..7]) &&
            head[7] == 0xFF &&
            head[8] == 0x25;
    }
}
