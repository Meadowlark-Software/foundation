using System.Runtime.InteropServices;
using Meadowlark.Foundation.Processes.Windows.Input.Patch;
using NSubstitute;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Tests that a session's target reads the cursor position the session aims at and the keys it holds.</summary>
/// <remarks>
/// The tests patch this process and call its own exports.
/// </remarks>
[Collection(PatchedUser32CollectionDefinition.Name)]
public sealed partial class PatchedInputSessionTests
{
    /// <remarks>The test calls <c>GetCursorPos</c>, because comparing bytes cannot show what the call returns.</remarks>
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

        // The pointer reports the aim, not the position of the mouse.
        Assert.Equal(new DiscretePoint(1111, 222), await session.Pointer.GetPosition());
    }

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

            // Check that something is patched; otherwise, a session that did nothing would pass.
            Assert.True(GetCursorPos(out var patched));
            Assert.Equal(10, patched.X);
        }

        var restored = ReadExports(readOnly, user32);
        foreach (var (name, bytes) in pristine)
        {
            Assert.Equal(bytes, restored[name]);
        }
    }

    [Fact]
    public void ASessionThatOwnsItsProcessClosesItOnceTheTargetIsRestored()
    {
        using var readOnly = Inputs.Processes(TestProcesses.Manager).Open(TestProcesses.SelfId);
        var user32 = readOnly.Module("user32.dll");
        var pristine = ReadExports(readOnly, user32);
        var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);

        using (var session = Inputs.Patches().Apply(
            target, Substitute.For<IPointer>(), Substitute.For<IKeyboard>(), new DiscretePoint(10, 20)))
        {
            session.CloseWhenRestored(target);
        }

        var restored = ReadExports(readOnly, user32);
        Assert.All(pristine, export => Assert.Equal(export.Value, restored[export.Key]));
        Assert.Throws<ObjectDisposedException>(() => target.Modules());
    }

    /// <remarks>
    /// The test compares <see cref="PatchedInputSession.Applied"/> with the bytes that changed. A session patches
    /// <c>GetKeyState</c> only while a key is pressed or held.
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

    /// <remarks>Every session shares the list, so a caller that could change it would change it for them all.</remarks>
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

    /// <remarks>
    /// A diagnostic uses such a session to separate the effect of the cursor position from that of the mouse-leave flag, so
    /// it must still aim.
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

    /// <remarks>The test calls the export, because comparing bytes cannot show which key it reports.</remarks>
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

    /// <remarks>
    /// The first session stays open, which leaves the target as a terminated session would. This process is the target, so
    /// it has no unpatched copy to restore from.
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

        // The message names a patched export and the process. Another process would have been repaired instead.
        Assert.Contains("GetCursorPos", refused.Message, StringComparison.Ordinal);
        Assert.Contains(TestProcesses.SelfId.ToString(System.Globalization.CultureInfo.InvariantCulture), refused.Message, StringComparison.Ordinal);
        Assert.Contains("the target is this process", refused.Message, StringComparison.Ordinal);

        // The refusal did not affect the first session.
        Assert.True(GetCursorPos(out var aimed));
        Assert.Equal(11, aimed.X);
        Assert.Equal(22, aimed.Y);
    }

    /// <summary>Reads the first bytes of each export a session may patch.</summary>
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
