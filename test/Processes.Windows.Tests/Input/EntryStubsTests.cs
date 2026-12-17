using System.Runtime.InteropServices;
using Meadowlark.Foundation.Processes.Windows.Input.Patch;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Pins the four stubs: what their bytes are, and that a patched entry point answers as the stub says.</summary>
/// <remarks>
/// The bytes are pinned as bytes, because a mistake in them is a jump into nonsense rather than an exception, and
/// the patched functions are also called, because a stub whose bytes match and whose behaviour does not is what a
/// byte comparison cannot see. Nothing here moves or consults the real cursor: it belongs to whoever is at the
/// machine.
/// </remarks>
[Collection(PatchedUser32CollectionDefinition.Name)]
public sealed partial class EntryStubsTests
{
    /// <summary>The four heads this build of <c>user32.dll</c> has.</summary>
    /// <remarks>
    /// Recorded because they decide which patches are shape-checked rather than replaced: <c>SetCursorPos</c> and
    /// <c>TrackMouseEvent</c> are <c>FF 25</c> thunks, <c>GetKeyState</c> is real code, and <c>GetCursorPos</c>
    /// is a <c>mov edx, 1</c> followed by a seven-byte rip-relative jump.
    /// </remarks>
    private const uint ThunkDisp32 = 0x0004_A962;

    [Fact]
    public void TheNoOpStubIsMovEaxOneThenReturn()
    {
        Assert.Equal(new byte[] { 0xB8, 0x01, 0x00, 0x00, 0x00, 0xC3 }, EntryStubs.ReturnTrue.ToArray());
    }

    /// <summary>The point is baked into the instruction stream at the two displacements the encoding uses.</summary>
    /// <remarks>
    /// The stub writes the caller's <c>POINT</c> through <c>rax</c>, so the x is the immediate of a
    /// <c>mov dword ptr [rax]</c> at byte offset 6 and the y the immediate of a <c>mov dword ptr [rax+4]</c> at
    /// 13. An assertion on anything but the offsets would not notice the two being swapped.
    /// </remarks>
    [Fact]
    public void TheCursorStubCarriesItsPointAtTheEncodingsOwnDisplacements()
    {
        var stub = EntryStubs.ReturnPoint(0x11223344, 0x55667788).ToArray();

        Assert.Equal(21, stub.Length);

        // push rax; mov rax, rcx — the argument is the POINT*, and it arrives in rcx.
        Assert.Equal(new byte[] { 0x50, 0x48, 0x89, 0xC8 }, stub[..4]);

        // mov dword ptr [rax], x
        Assert.Equal(new byte[] { 0xC7, 0x00 }, stub[4..6]);
        Assert.Equal(0x11223344, BitConverter.ToInt32(stub, 6));

        // mov dword ptr [rax+4], y
        Assert.Equal(new byte[] { 0xC7, 0x40, 0x04 }, stub[10..13]);
        Assert.Equal(0x55667788, BitConverter.ToInt32(stub, 13));

        // pop rax; mov al, 1; ret — the caller's rax is preserved and the call reports success.
        Assert.Equal(new byte[] { 0x58, 0xB0, 0x01, 0xC3 }, stub[17..]);
    }

    [Fact]
    public void TheKeyStateStubComparesTheKeyItWasBuiltFor()
    {
        var stub = EntryStubs.HoldKeyState(0x10).ToArray();

        Assert.Equal(11, stub.Length);
        Assert.Equal(new byte[] { 0x80, 0xF9, 0x10 }, stub[..3]);
        Assert.Equal(new byte[] { 0x0F, 0x94, 0xC0, 0x66, 0xC1, 0xE0, 0x0F, 0xC3 }, stub[3..]);
    }

    /// <summary>A virtual-key code above a byte cannot be encoded, so it is refused rather than truncated.</summary>
    [Fact]
    public void AKeyStateStubForAnUnencodableKeyIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EntryStubs.HoldKeyState(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => EntryStubs.HoldKeyState(0x100));
    }

    /// <summary>The relocating patch clears the flag and moves the displaced thunk with it.</summary>
    /// <remarks>
    /// Inserting seven bytes in front of a <c>rip</c>-relative jump moves the instruction pointer by seven at
    /// execution, so the displacement must come down by seven to reach the same place. The expected value is
    /// computed by hand from the encoding, so a change to the arithmetic cannot update the test and the code
    /// together.
    /// </remarks>
    [Fact]
    public void TheMouseLeavePatchClearsTheFlagAndCorrectsTheDisplacedJump()
    {
        byte[] head = [0xFF, 0x25, 0x62, 0xA9, 0x04, 0x00, 0xCC, 0xCC];

        var patch = EntryStubs.ShiftMouseLeavePatch(head).ToArray();

        Assert.Equal(13, patch.Length);

        // and dword ptr [rcx+4], 0xFFFFFFFD — the second field of TRACKMOUSEEVENT, with TME_LEAVE cleared.
        Assert.Equal(new byte[] { 0x81, 0x61, 0x04, 0xFD, 0xFF, 0xFF, 0xFF }, patch[..7]);

        // The displaced thunk, unchanged but for its displacement.
        Assert.Equal(new byte[] { 0xFF, 0x25 }, patch[7..9]);
        Assert.Equal((int)ThunkDisp32 - 7, BitConverter.ToInt32(patch, 9));
    }

    /// <summary>A head that already holds one of the stubs is recognized, and every real image head is not.</summary>
    /// <remarks>
    /// The true cases are the builders' own output, with a point no real build would use because the coordinates are
    /// baked in. The false cases are this build's four real heads; a recognizer that accepted any of them would refuse
    /// every session on a clean machine.
    /// </remarks>
    [Fact]
    public void AHeadHoldingOneOfThisArtifactsStubsIsRecognizedAndTheImagesOwnIsNot()
    {
        Assert.True(EntryStubs.IsStubbed(EntryStubs.ReturnTrue.Span));
        Assert.True(EntryStubs.IsStubbed(EntryStubs.ReturnPoint(0x0BADF00D, 0x0BADF00D).Span));

        // The mouse-leave patch, built from the thunk this build really has and read back the way the target holds
        // it: thirteen bytes, the `and` then the displaced jump.
        byte[] thunk = [0xFF, 0x25, 0x62, 0xA9, 0x04, 0x00, 0xCC, 0xCC];
        Assert.True(EntryStubs.IsStubbed(EntryStubs.ShiftMouseLeavePatch(thunk).Span));

        // The image's own heads, as Windows ships them.
        byte[][] image =
        [
            [0xBA, 0x01, 0x00, 0x00, 0x00, 0x48, 0xFF, 0x25],   // GetCursorPos
            [0xFF, 0x25, 0x62, 0xA9, 0x04, 0x00, 0xCC, 0xCC],   // SetCursorPos — a thunk, and not a stub
            [0x40, 0x53, 0x48, 0x83, 0xEC, 0x20, 0x65, 0x48],   // GetKeyState — real code
            [0xFF, 0x25, 0xAA, 0xA3, 0x04, 0x00, 0xCC, 0xCC],   // TrackMouseEvent
        ];

        foreach (var head in image)
        {
            Assert.False(EntryStubs.IsStubbed(head));
        }

        // And a head too short to hold a signature answers rather than reading past its end.
        Assert.False(EntryStubs.IsStubbed([0xB8, 0x01]));
        Assert.False(EntryStubs.IsStubbed([]));
    }

    /// <summary>A head this patch cannot relocate is refused by name rather than guessed at.</summary>
    /// <remarks>
    /// <c>GetKeyState</c>'s head is real code with a <c>sub rsp</c> prologue and no rip-relative jump to correct.
    /// Relocating it with the same arithmetic would leave the stack unbalanced and the return address wrong, so
    /// the refusal is the whole safety property of this one stub.
    /// </remarks>
    [Fact]
    public void AHeadThatIsNotARelocatableThunkIsRefused()
    {
        var realCode = new byte[] { 0x40, 0x53, 0x48, 0x83, 0xEC, 0x20, 0x65, 0x48 };

        var refused = Assert.Throws<PeImageException>(() => EntryStubs.ShiftMouseLeavePatch(realCode));

        Assert.Contains("FF 25", refused.Message, StringComparison.Ordinal);

        Assert.Throws<PeImageException>(() => EntryStubs.ShiftMouseLeavePatch([0xFF, 0x25, 0x00]));
    }

    /// <summary>A patched <c>GetCursorPos</c> reports the injected point, the position half of a background click.</summary>
    /// <remarks>
    /// Needs no other process: the stub is written over this process's own export and then called.
    /// </remarks>
    [Fact]
    public void APatchedGetCursorPosReportsTheInjectedPoint()
    {
        using var readOnly = Inputs.Processes(TestProcesses.Manager).Open(TestProcesses.SelfId);
        var export = readOnly.Resolve(readOnly.Module("user32.dll"), "GetCursorPos");

        using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);
        using var patch = Inputs.Patcher().Apply(
            target, export.Address, EntryStubs.ReturnPoint(1234, 567).Span, "user32!GetCursorPos");

        Assert.True(GetCursorPos(out var injected));
        Assert.Equal(1234, injected.X);
        Assert.Equal(567, injected.Y);

        patch.Restore();

        // Asserted as bytes: the real position is wherever the user's mouse is.
        Assert.Equal(patch.Original.ToArray(), readOnly.Read(export.Address, patch.Length));
        Assert.True(GetCursorPos(out _));
    }

    /// <summary>A patched <c>GetKeyState</c> reports the named key held and every other key released.</summary>
    /// <remarks>
    /// The high bit is what <c>GetKeyState</c> sets for a key that is down, so <c>0x8000</c> is the reading and
    /// <c>0</c> for another key is the other half of the claim: a stub that reported <i>every</i> key held would
    /// be as wrong as one that reported none.
    /// </remarks>
    [Fact]
    public void APatchedGetKeyStateReportsTheNamedKeyHeldAndOthersReleased()
    {
        const int LeftShift = 0x10;
        const int LeftControl = 0x11;

        using var readOnly = Inputs.Processes(TestProcesses.Manager).Open(TestProcesses.SelfId);
        var export = readOnly.Resolve(readOnly.Module("user32.dll"), "GetKeyState");

        using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);
        using var patch = Inputs.Patcher().Apply(
            target, export.Address, EntryStubs.HoldKeyState(LeftShift).Span, "user32!GetKeyState");

        Assert.Equal(0x8000, GetKeyState(LeftShift) & 0x8000);
        Assert.Equal(0, GetKeyState(LeftControl) & 0x8000);

        patch.Restore();

        Assert.Equal(patch.Original.ToArray(), readOnly.Read(export.Address, patch.Length));
    }

    /// <summary>A held set's stub compares each key, jumping to the one-key stub's tail on a match.</summary>
    /// <remarks>
    /// The jumps are computed by hand from the encoding: five bytes a slot, so the first <c>je</c> skips two slots and
    /// the last comparison, thirteen bytes, and the third skips only the last comparison.
    /// </remarks>
    [Fact]
    public void AHeldSetsStubComparesEveryKeyAndSharesTheOneKeyTail()
    {
        var stub = EntryStubs.HoldKeyState([0x10, 0x34]).ToArray();
        byte[] tail = [0x0F, 0x94, 0xC0, 0x66, 0xC1, 0xE0, 0x0F, 0xC3];

        Assert.Equal(26, stub.Length);
        Assert.Equal(new byte[] { 0x80, 0xF9, 0x10, 0x74, 13 }, stub[..5]);
        Assert.Equal(new byte[] { 0x80, 0xF9, 0x34, 0x74, 8 }, stub[5..10]);
        Assert.Equal(new byte[] { 0x80, 0xF9, 0x34, 0x74, 3 }, stub[10..15]);
        Assert.Equal(new byte[] { 0x80, 0xF9, 0x34 }, stub[15..18]);
        Assert.Equal(tail, stub[18..]);
        Assert.Equal(stub.Length, EntryStubs.HoldKeyState([0x10]).Length);
    }

    /// <summary>A held set is one key to the stub's room, never none and never more.</summary>
    [Fact]
    public void AHeldSetTheStubHasNoRoomForIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EntryStubs.HoldKeyState([]));
        Assert.Throws<ArgumentOutOfRangeException>(() => EntryStubs.HoldKeyState([1, 2, 3, 4, 5]));
    }

    /// <summary>Both key-state stubs are recognized in a head read at the signature's length, as a repair reads it.</summary>
    [Fact]
    public void AKeyStateStubIsRecognizedInAHeadReadAtTheSignaturesLength()
    {
        static byte[] Head(ReadOnlyMemory<byte> stub)
        {
            var head = new byte[EntryStubs.SignatureLength];

            stub.Span[..Math.Min(stub.Length, head.Length)].CopyTo(head);

            return head;
        }

        Assert.True(EntryStubs.IsStubbed(Head(EntryStubs.HoldKeyState(0x10))));
        Assert.True(EntryStubs.IsStubbed(Head(EntryStubs.HoldKeyState([0x10, 0x34]))));
    }

    /// <summary>
    /// A modifier held around a pressed key stays down through it, and releasing the key leaves the modifier held.
    /// </summary>
    /// <remarks>
    /// The case that failed in a game: Shift held for a chord, then the digit pressed, read as the bare digit because the
    /// stub reported one key at a time.
    /// </remarks>
    [Fact]
    public void APatchedGetKeyStateReportsEveryHeldKeyUntilTheLastIsReleased()
    {
        const int Shift = 0x10;
        const int Digit4 = 0x34;
        const int Control = 0x11;

        using var readOnly = Inputs.Processes(TestProcesses.Manager).Open(TestProcesses.SelfId);
        var export = readOnly.Resolve(readOnly.Module("user32.dll"), "GetKeyState");
        var original = readOnly.Read(export.Address, 32);

        using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);
        using var patch = new KeyStatePatch(target, export, Inputs.Patcher());

        patch.Hold(Shift);
        patch.Hold(Digit4);

        Assert.Equal(0x8000, GetKeyState(Shift) & 0x8000);
        Assert.Equal(0x8000, GetKeyState(Digit4) & 0x8000);
        Assert.Equal(0, GetKeyState(Control) & 0x8000);

        patch.Release(Digit4);

        Assert.Equal(0x8000, GetKeyState(Shift) & 0x8000);
        Assert.Equal(0, GetKeyState(Digit4) & 0x8000);

        patch.Release(Shift);

        Assert.False(patch.IsApplied);
        Assert.Equal(original, readOnly.Read(export.Address, 32));
    }

    /// <summary>A patched <c>SetCursorPos</c> is the no-op stub, reports success, and restores.</summary>
    /// <remarks>
    /// "Moves nothing" is asserted on the code, not the machine: comparing cursor positions before and after fails
    /// whenever the user touches the mouse, as it did while the patch worked.
    /// </remarks>
    [Fact]
    public void APatchedSetCursorPosReportsSuccessAndCarriesTheNoOpStub()
    {
        using var readOnly = Inputs.Processes(TestProcesses.Manager).Open(TestProcesses.SelfId);
        var export = readOnly.Resolve(readOnly.Module("user32.dll"), "SetCursorPos");

        // The position asked for is the one the cursor already has, so the test never moves the user's mouse.
        Assert.True(GetCursorPos(out var before));

        using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);
        using var patch = Inputs.Patcher().Apply(
            target, export.Address, EntryStubs.ReturnTrue.Span, "user32!SetCursorPos");

        // The bytes at the head are the stub, which is the whole of "this export now moves nothing".
        Assert.Equal(
            EntryStubs.ReturnTrue.ToArray(),
            readOnly.Read(export.Address, patch.Length));

        // And calling through it returns, reporting success rather than faulting in a stub written wrong.
        Assert.True(SetCursorPos(before.X, before.Y));

        patch.Restore();

        Assert.Equal(patch.Original.ToArray(), readOnly.Read(export.Address, patch.Length));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;

        public int Y;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out NativePoint point);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetCursorPos(int x, int y);

    [LibraryImport("user32.dll")]
    private static partial short GetKeyState(int virtualKey);
}
