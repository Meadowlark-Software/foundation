using System.Runtime.InteropServices;
using Meadowlark.Foundation.Processes.Windows.Input.Patch;
using NSubstitute;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Pins the patched reads: the cursor reports what the session aimed at, and <c>GetKeyState</c> a held key.</summary>
/// <remarks>
/// The session is applied to this process and its own exports are then called: if the cursor reports where the mouse
/// is, every later reading is about a click that went to the wrong place.
/// </remarks>
[Collection(PatchedUser32CollectionDefinition.Name)]
public sealed partial class PatchedInputSessionTests
{
    /// <summary>A session aimed at a point makes the target's own cursor read report it, and re-aiming is one write.</summary>
    /// <remarks>Read by calling <c>GetCursorPos</c>, because bytes can match while the call answers differently.</remarks>
    [Fact]
    public async Task ASessionMakesTheTargetsOwnCursorReadReportItsAim()
    {
        using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);

        using var session = Inputs.Patches().Apply(
            target,
            Substitute.For<IPointer>(),
            Substitute.For<IKeyboard>(),
            new DiscretePoint(4321, 876));

        Assert.Equal(new DiscretePoint(4321, 876), session.Aim);

        Assert.True(GetCursorPos(out var aimed));
        Assert.Equal(4321, aimed.X);
        Assert.Equal(876, aimed.Y);

        session.AimCursorAt(new DiscretePoint(1111, 222));

        Assert.True(GetCursorPos(out var reaimed));
        Assert.Equal(1111, reaimed.X);
        Assert.Equal(222, reaimed.Y);

        // The pointer answers with the aim rather than with the mouse.
        Assert.Equal(new DiscretePoint(1111, 222), await session.Pointer.GetPosition());
    }

    /// <summary>Disposing the session puts every patched export back to the bytes the image shipped.</summary>
    /// <remarks>
    /// Asserted as bytes, so a restore that wrote the right length of the wrong bytes fails here rather than leaving a
    /// stub behind.
    /// </remarks>
    [Fact]
    public void DisposingASessionRestoresEveryExportItPatched()
    {
        using var readOnly = Inputs.Processes(TestProcesses.Manager).Open(TestProcesses.SelfId);
        var user32 = readOnly.Module("user32.dll");
        var pristine = ReadExports(readOnly, user32);

        using (var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId))
        {
            using var session = Inputs.Patches().Apply(
                target,
                Substitute.For<IPointer>(),
                Substitute.For<IKeyboard>(),
                new DiscretePoint(10, 20));

            // Something is patched while the session is alive, or the assertions after it would pass on a session
            // that did nothing.
            Assert.True(GetCursorPos(out var patched));
            Assert.Equal(10, patched.X);
        }

        var restored = ReadExports(readOnly, user32);
        foreach (var (name, bytes) in pristine)
        {
            Assert.Equal(bytes, restored[name]);
        }
    }

    /// <summary>A session patches exactly the exports it says it patched, and leaves the fourth alone.</summary>
    /// <remarks>
    /// A past bug: the applied set was a slice of the four names that took <c>GetKeyState</c> and omitted
    /// <c>TrackMouseEvent</c>, so the image's bytes are read rather than the claimed list. <c>GetKeyState</c> is untouched
    /// only at start: a session patches it for the duration of a key press or hold.
    /// </remarks>
    [Fact]
    public void ASessionPatchesExactlyWhatItSaysItPatched()
    {
        using var readOnly = Inputs.Processes(TestProcesses.Manager).Open(TestProcesses.SelfId);
        var user32 = readOnly.Module("user32.dll");
        var pristine = ReadExports(readOnly, user32);

        using (var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId))
        {
            using var session = Inputs.Patches().Apply(
                target,
                Substitute.For<IPointer>(),
                Substitute.For<IKeyboard>(),
                new DiscretePoint(7, 9));

            var patched = ReadExports(readOnly, user32);
            var changed = PatchedInputSession.PatchedExports
                .Where(name => !patched[name].AsSpan().SequenceEqual(pristine[name]))
                .ToList();

            Assert.Equal(session.Applied, changed);
            Assert.DoesNotContain("GetKeyState", changed);
        }

        var restored = ReadExports(readOnly, user32);
        foreach (var (name, bytes) in pristine)
        {
            Assert.Equal(bytes, restored[name]);
        }
    }

    /// <summary>What a session says it applied cannot be changed by whoever reads it.</summary>
    /// <remarks>A past bug: it was the array every session shares, so a caller that cast it back could change them all.</remarks>
    [Fact]
    public void TheAppliedExportsCannotBeChangedThroughTheListASessionGives()
    {
        using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);
        using var session = Inputs.Patches().Apply(
            target,
            Substitute.For<IPointer>(),
            Substitute.For<IKeyboard>(),
            new DiscretePoint(5, 6));

        var applied = Assert.IsType<IList<string>>(session.Applied, exactMatch: false);

        Assert.Throws<NotSupportedException>(() => applied[0] = "GetKeyState");
    }

    /// <summary>A session asked for the position half alone leaves <c>TrackMouseEvent</c> exactly as the image shipped it.</summary>
    /// <remarks>
    /// This is a measurement's control: a three-stub session changes the position read and the mouse-leave flag at once,
    /// so a run that separates them must leave <c>TrackMouseEvent</c> alone. The aim is asserted too, because a subset that
    /// stopped aiming would make the separator measure nothing.
    /// </remarks>
    [Fact]
    public void ASessionWithoutTheMouseLeavePatchLeavesTrackMouseEventAloneAndStillAims()
    {
        using var readOnly = Inputs.Processes(TestProcesses.Manager).Open(TestProcesses.SelfId);
        var user32 = readOnly.Module("user32.dll");
        var pristine = ReadExports(readOnly, user32);

        using (var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId))
        {
            using var session = Inputs.Patches().Apply(
                target,
                Substitute.For<IPointer>(),
                Substitute.For<IKeyboard>(),
                new DiscretePoint(1357, 2468),
                patchMouseLeave: false);

            Assert.Equal(["GetCursorPos", "SetCursorPos"], session.Applied);

            var patched = ReadExports(readOnly, user32);
            var changed = PatchedInputSession.PatchedExports
                .Where(name => !patched[name].AsSpan().SequenceEqual(pristine[name]))
                .ToList();

            Assert.Equal(session.Applied, changed);
            Assert.DoesNotContain("TrackMouseEvent", changed);
            Assert.DoesNotContain("GetKeyState", changed);

            Assert.True(GetCursorPos(out var aimed));
            Assert.Equal(1357, aimed.X);
            Assert.Equal(2468, aimed.Y);
        }

        var restored = ReadExports(readOnly, user32);
        foreach (var (name, bytes) in pristine)
        {
            Assert.Equal(bytes, restored[name]);
        }
    }

    /// <summary>A held key makes the target's own <c>GetKeyState</c> report it down, and releasing it restores the read.</summary>
    /// <remarks>
    /// A posted <c>WM_KEYDOWN</c> is an event, while a program that polls <c>GetKeyState</c> sees only the real keyboard. The
    /// export is called after each transition, because a stub present but answering the wrong key passes a byte check.
    /// </remarks>
    [Fact]
    public async Task AHeldKeyPatchesGetKeyStateAndRestoresIt()
    {
        using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);

        using var session = Inputs.Patches().Apply(
            target,
            Substitute.For<IPointer>(),
            Substitute.For<IKeyboard>(),
            new DiscretePoint(1, 2));

        var before = GetKeyState(F1);

        await session.Keyboard.KeyDown(InputKey.F1);

        Assert.Equal(0x8000, GetKeyState(F1) & 0x8000);
        Assert.Equal(0, GetKeyState(F2) & 0x8000);
        Assert.Contains("GetKeyState", session.Applied);

        await session.Keyboard.KeyUp(InputKey.F1);

        Assert.Equal(before, GetKeyState(F1));
        Assert.DoesNotContain("GetKeyState", session.Applied);
    }

    /// <summary>A session applied to a target this process already patched is refused by name.</summary>
    /// <remarks>
    /// A killed session leaves this state, and without the check it read as a Windows update: the mouse-leave relocation
    /// read its own stub as the code to move. The stubs are the patcher's own bytes; in this process no pristine copy exists. The
    /// first session is left alive on purpose, the state a person meets.
    /// </remarks>
    [Fact]
    public void ASessionOnATargetThisProcessPatchedIsRefusedBecauseNoPristineCopyExists()
    {
        using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);

        using var first = Inputs.Patches().Apply(
            target,
            Substitute.For<IPointer>(),
            Substitute.For<IKeyboard>(),
            new DiscretePoint(11, 22));

        var refused = Assert.Throws<InvalidOperationException>(() => Inputs.Patches().Apply(
            target,
            Substitute.For<IPointer>(),
            Substitute.For<IKeyboard>(),
            new DiscretePoint(33, 44)));

        // The refusal names the export it found and the process; another process would have been repaired instead.
        Assert.Contains("GetCursorPos", refused.Message, StringComparison.Ordinal);
        Assert.Contains(TestProcesses.SelfId.ToString(System.Globalization.CultureInfo.InvariantCulture), refused.Message, StringComparison.Ordinal);
        Assert.Contains("the target is this process", refused.Message, StringComparison.Ordinal);

        // And the first session still aims, so the refusal was about the second one.
        Assert.True(GetCursorPos(out var aimed));
        Assert.Equal(11, aimed.X);
        Assert.Equal(22, aimed.Y);
    }

    /// <summary>The first bytes of each export a session may patch, as the process holds them now.</summary>
    private static Dictionary<string, byte[]> ReadExports(RemoteProcess process, RemoteModule user32) =>
        PatchedInputSession.PatchedExports.ToDictionary(
            name => name,
            name => process.Read(process.Resolve(user32, name).Address, 32),
            StringComparer.Ordinal);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;

        public int Y;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out NativePoint point);

    [LibraryImport("user32.dll")]
    private static partial short GetKeyState(int virtualKey);

    private const int F1 = 0x70;

    private const int F2 = 0x71;
}
