using System.ComponentModel;
using Meadowlark.Foundation.Processes.Windows.Input.Patch;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Tests that one patch that cannot be restored does not keep the others from being restored.</summary>
public sealed class PatchRestoreTests
{
    private readonly List<string> _restored = [];

    [Fact]
    public void AFailedRestoreIsThrownAfterTheOthersHaveRun()
    {
        var failure = new Win32Exception(5);

        var thrown = Assert.Throws<Win32Exception>(
            () => PatchRestore.All(() => _restored.Add("first"), () => throw failure, () => _restored.Add("last")));

        Assert.Same(failure, thrown);
        Assert.Equal(["first", "last"], _restored);
    }

    [Fact]
    public void TheFirstOfSeveralFailuresIsThrown()
    {
        Win32Exception[] failures = [new(5), new(6)];

        var thrown = Assert.Throws<Win32Exception>(
            () => PatchRestore.All(() => throw failures[0], () => _restored.Add("between"), () => throw failures[1]));

        Assert.Same(failures[0], thrown);
        Assert.Equal(["between"], _restored);
    }
}
