using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Meadowlark.Foundation.Processes.Windows.Tests.Input;

namespace Meadowlark.Foundation.Processes.Windows.Tests;

/// <summary>Tests the modules of an opened process, by opening this test process.</summary>
[SuppressMessage(
    "ApiDesign",
    "RS0030:Do not use banned APIs",
    Justification = "The builds are compared with those Windows reports for this process's own modules.")]
public sealed class ModuleListTests
{
    [Fact]
    public void EachModuleHasTheBuildItsFileNames()
    {
        using var self = Process.GetCurrentProcess();
        var target = TestProcesses.Manager.OpenById(TestProcesses.SelfId);

        try
        {
            var expected = self.Modules.Cast<ProcessModule>().ToDictionary(module => module.BaseAddress, module => module.FileVersionInfo);
            var kernel = target.RequireModule("kernel32.dll");
            Assert.Equal(expected[kernel.Image.BaseAddress].FileVersion, kernel.Build);

            Assert.All(target.Modules.Where(module => expected.ContainsKey(module.Image.BaseAddress)), module =>
            {
                var version = expected[module.Image.BaseAddress];
                var build = (version.FileVersion ?? version.ProductVersion)?.Trim();
                Assert.Equal(string.IsNullOrEmpty(build) ? null : build, module.Build);
            });
        }
        finally
        {
            target.Dispose();
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData(@"C:\no such folder\no such module.dll")]
    public void AModuleFileThatCannotBeReadHasNoBuild(string path) =>
        Assert.Null(WindowsProcessManager.BuildOf(path));
}
