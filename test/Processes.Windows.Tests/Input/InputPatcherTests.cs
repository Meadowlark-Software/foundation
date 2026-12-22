using Meadowlark.Foundation.Processes.Input;
using Meadowlark.Foundation.Processes.Windows.Input.Patch;
using NSubstitute;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Tests which module's image an export is checked against, over a target whose modules are byte arrays.</summary>
public sealed class InputPatcherTests
{
    private const int ImageSize = 64;
    private const byte User32 = 1;
    private const byte Forwarded = 2;

    [Fact]
    public void AForwardedExportIsCheckedAgainstTheModuleThatHoldsIt()
    {
        var patches = Substitute.For<IRemotePatcher>();
        var patcher = new InputPatcher(patches, new NoExecutableSections(), Substitute.For<IStaleStubRepair>());
        using var target = new RemoteProcess(1, writeHandle: 0, ProcessWithTwoModules(), new ForwardingExports());

        var refused = Assert.Throws<InvalidOperationException>(() => patcher.Apply(
            target, Substitute.For<IPointer>(), Substitute.For<IKeyboard>(), new DiscretePoint(1, 2)));

        Assert.Contains($"checked image {Forwarded}", refused.Message, StringComparison.Ordinal);
        Assert.Empty(patches.ReceivedCalls());
    }

    /// <summary>Creates a manager of a process with two modules, whose images start with <see cref="User32"/> and <see cref="Forwarded"/>.</summary>
    private static IProcessManager ProcessWithTwoModules()
    {
        LoadedModule[] modules =
        [
            new(new ModuleImage("user32.dll", 0x1000, ImageSize), Build: null),
            new(new ModuleImage("other.dll", 0x2000, ImageSize), Build: null),
        ];

        var reader = Substitute.For<IMemoryReader>();
        reader.ReadBytes(0x1000, ImageSize).Returns(Image(User32));
        reader.ReadBytes(0x2000, ImageSize).Returns(Image(Forwarded));

        var process = Substitute.For<ITargetProcess>();
        process.Modules.Returns(modules);
        process.Executable.Returns(modules[0]);
        process.OpenReader(Arg.Any<LoadedModule>(), Arg.Any<int?>(), Arg.Any<int?>()).Returns(reader);

        var manager = Substitute.For<IProcessManager>();
        manager.OpenById(1).Returns(process);

        return manager;
    }

    private static byte[] Image(byte first)
    {
        var image = new byte[ImageSize];
        image[0] = first;

        return image;
    }

    /// <summary>Forwards every export of <c>user32.dll</c> to <c>other.dll</c>.</summary>
    private sealed class ForwardingExports : IPeImageExports
    {
        public bool TryFind(ReadOnlySpan<byte> image, string exportName, out ExportTarget target)
        {
            target = image[0] == User32 ? new ExportTarget(0, $"other.{exportName}") : new ExportTarget(0x10, Forwarder: null);

            return true;
        }
    }

    /// <summary>Finds no executable code, and describes which image it was given.</summary>
    private sealed class NoExecutableSections : IPeImageSections
    {
        public bool ContainsExecutableCode(ReadOnlySpan<byte> image, uint rva) => false;

        public string Describe(ReadOnlySpan<byte> image, uint rva) => $"checked image {image[0]}";
    }
}
