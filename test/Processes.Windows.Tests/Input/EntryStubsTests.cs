using System.Runtime.InteropServices;
using Meadowlark.Foundation.Processes.Windows.Input.Patch;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Tests the bytes of the entry stubs, and what a patched function returns when it is called.</summary>
/// <remarks>
/// A wrong byte would execute arbitrary code rather than throw, so the tests compare the bytes. They also call the patched
/// functions, because a comparison cannot show that the code works. No test moves the user's cursor.
/// </remarks>
[Collection(PatchedUser32CollectionDefinition.Name)]
public sealed partial class EntryStubsTests
{
    /// <summary>The displacement of the <c>FF 25</c> thunk that the tests relocate.</summary>
    private const uint ThunkDisp32 = 0x0004_A962;

    [Fact]
    public void TheNoOpStubIsMovEaxOneThenReturn()
    {
        Assert.Equal(new byte[] { 0xB8, 0x01, 0x00, 0x00, 0x00, 0xC3 }, EntryStubs.ReturnTrue.ToArray());
    }

    /// <remarks>
    /// The x-coordinate is the immediate at offset 6 and the y-coordinate the immediate at offset 13. Only a check of the
    /// offsets detects that the two are swapped.
    /// </remarks>
    [Fact]
    public void TheCursorStubCarriesItsPointAtTheEncodingsOwnDisplacements()
    {
        var stub = EntryStubs.ReturnPoint(0x11223344, 0x55667788).ToArray();

        Assert.Equal(21, stub.Length);

        // push rax; mov rax, rcx. The argument, the POINT*, is in rcx.
        Assert.Equal(new byte[] { 0x50, 0x48, 0x89, 0xC8 }, stub[..4]);

        // mov dword ptr [rax], x
        Assert.Equal(new byte[] { 0xC7, 0x00 }, stub[4..6]);
        Assert.Equal(0x11223344, BitConverter.ToInt32(stub, 6));

        // mov dword ptr [rax+4], y
        Assert.Equal(new byte[] { 0xC7, 0x40, 0x04 }, stub[10..13]);
        Assert.Equal(0x55667788, BitConverter.ToInt32(stub, 13));

        // pop rax; mov al, 1; ret. The call reports success.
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

    /// <summary>A virtual-key code that does not fit in a byte is refused, not truncated.</summary>
    [Fact]
    public void AKeyStateStubForAnUnencodableKeyIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EntryStubs.HoldKeyState(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => EntryStubs.HoldKeyState(0x100));
    }

    /// <remarks>
    /// The patch puts seven bytes before a <c>rip</c>-relative jump, so the displacement must be seven less to reach the
    /// same target. The expected value is written by hand, independently of the code's arithmetic.
    /// </remarks>
    [Fact]
    public void TheMouseLeavePatchClearsTheFlagAndCorrectsTheDisplacedJump()
    {
        byte[] head = [0xFF, 0x25, 0x62, 0xA9, 0x04, 0x00, 0xCC, 0xCC];

        var patch = EntryStubs.ShiftMouseLeavePatch(head).ToArray();

        Assert.Equal(13, patch.Length);

        // and dword ptr [rcx+4], 0xFFFFFFFD: clears TME_LEAVE in the second field of TRACKMOUSEEVENT.
        Assert.Equal(new byte[] { 0x81, 0x61, 0x04, 0xFD, 0xFF, 0xFF, 0xFF }, patch[..7]);

        // The displaced thunk, unchanged except for its displacement.
        Assert.Equal(new byte[] { 0xFF, 0x25 }, patch[7..9]);
        Assert.Equal((int)ThunkDisp32 - 7, BitConverter.ToInt32(patch, 9));
    }

    /// <remarks>
    /// If an original head were recognized as a stub, every session on an unpatched target would try to repair it.
    /// </remarks>
    [Fact]
    public void AHeadHoldingOneOfThisArtifactsStubsIsRecognizedAndTheImagesOwnIsNot()
    {
        Assert.True(EntryStubs.IsStubbed(EntryStubs.ReturnTrue.Span));
        Assert.True(EntryStubs.IsStubbed(EntryStubs.ReturnPoint(0x0BADF00D, 0x0BADF00D).Span));

        // The mouse-leave patch, built from a real thunk: thirteen bytes, the `and` and then the displaced jump.
        byte[] thunk = [0xFF, 0x25, 0x62, 0xA9, 0x04, 0x00, 0xCC, 0xCC];
        Assert.True(EntryStubs.IsStubbed(EntryStubs.ShiftMouseLeavePatch(thunk).Span));

        // The original heads in one build of user32.dll.
        byte[][] image =
        [
            [0xBA, 0x01, 0x00, 0x00, 0x00, 0x48, 0xFF, 0x25],   // GetCursorPos
            [0xFF, 0x25, 0x62, 0xA9, 0x04, 0x00, 0xCC, 0xCC],   // SetCursorPos: a thunk, not a stub
            [0x40, 0x53, 0x48, 0x83, 0xEC, 0x20, 0x65, 0x48],   // GetKeyState: real code
            [0xFF, 0x25, 0xAA, 0xA3, 0x04, 0x00, 0xCC, 0xCC],   // TrackMouseEvent
        ];

        foreach (var head in image)
        {
            Assert.False(EntryStubs.IsStubbed(head));
        }

        // A head shorter than any stub is not read past its end.
        Assert.False(EntryStubs.IsStubbed([0xB8, 0x01]));
        Assert.False(EntryStubs.IsStubbed([]));
    }

    /// <summary>A head that the patch cannot relocate is refused.</summary>
    /// <remarks>
    /// The head of <c>GetKeyState</c> is real code: a <c>sub rsp</c> prologue with no <c>rip</c>-relative jump to correct.
    /// Relocating it would corrupt the target's stack, so only this check makes the patch safe.
    /// </remarks>
    [Fact]
    public void AHeadThatIsNotARelocatableThunkIsRefused()
    {
        var realCode = new byte[] { 0x40, 0x53, 0x48, 0x83, 0xEC, 0x20, 0x65, 0x48 };

        var refused = Assert.Throws<PeImageException>(() => EntryStubs.ShiftMouseLeavePatch(realCode));

        Assert.Contains("FF 25", refused.Message, StringComparison.Ordinal);

        Assert.Throws<PeImageException>(() => EntryStubs.ShiftMouseLeavePatch([0xFF, 0x25, 0x00]));
    }

    /// <remarks>The test patches this process's own export and then calls it, so it needs no other process.</remarks>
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

        // Compare the bytes, because the real position depends on the user's mouse.
        Assert.Equal(patch.Original.ToArray(), readOnly.Read(export.Address, patch.Length));
        Assert.True(GetCursorPos(out _));
    }

    /// <remarks><c>GetKeyState</c> sets the high bit, <c>0x8000</c>, for a key that is down.</remarks>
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

    /// <remarks>
    /// The expected jumps are written by hand. A slot is five bytes and the last comparison three, so the first <c>je</c>
    /// skips two slots and the last comparison, thirteen bytes, and the third skips only the last comparison.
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

    /// <summary>A held set must have from one to <see cref="EntryStubs.MaxHeldKeys"/> keys.</summary>
    [Fact]
    public void AHeldSetTheStubHasNoRoomForIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EntryStubs.HoldKeyState([]));
        Assert.Throws<ArgumentOutOfRangeException>(() => EntryStubs.HoldKeyState([1, 2, 3, 4, 5]));
    }

    /// <summary>Both key-state stubs are recognized in a head of the length that a repair reads.</summary>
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

    /// <remarks>If the stub reported only one key, a target would read Shift and a digit as the digit alone.</remarks>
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

    /// <remarks>
    /// The test compares the code rather than the cursor's position, which changes whenever the user moves the mouse.
    /// </remarks>
    [Fact]
    public void APatchedSetCursorPosReportsSuccessAndCarriesTheNoOpStub()
    {
        using var readOnly = Inputs.Processes(TestProcesses.Manager).Open(TestProcesses.SelfId);
        var export = readOnly.Resolve(readOnly.Module("user32.dll"), "SetCursorPos");

        // Request the cursor's current position, so that the test never moves the user's mouse.
        Assert.True(GetCursorPos(out var before));

        using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);
        using var patch = Inputs.Patcher().Apply(
            target, export.Address, EntryStubs.ReturnTrue.Span, "user32!SetCursorPos");

        Assert.Equal(
            EntryStubs.ReturnTrue.ToArray(),
            readOnly.Read(export.Address, patch.Length));

        // The stub also runs and reports success.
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
