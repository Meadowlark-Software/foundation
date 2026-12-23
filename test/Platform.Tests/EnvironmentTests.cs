using Meadowlark.Foundation.Platform.Testing;

namespace Meadowlark.Foundation.Platform.Tests;

public sealed class EnvironmentTests
{
    private const string VariableName = "FOUNDATION_TEST_VARIABLE";
    private const string VariableValue = "set";
    private const string FolderPath = "/home/tester";

    [Fact]
    public void TheProcessEnvironmentReportsTheSameVariablesOneByOneAndAllAtOnce()
    {
        var environment = new ProcessEnvironment();

        var variables = environment.GetVariables();

        Assert.NotEmpty(variables);
        Assert.All(variables, variable => Assert.Equal(variable.Value, environment.GetVariable(variable.Key)));
    }

    [Fact]
    public void TheProcessEnvironmentReportsRootedDirectoriesAndEndsTheBaseAndTempOnesInASeparator()
    {
        var environment = new ProcessEnvironment();

        Assert.True(Path.IsPathRooted(environment.CurrentDirectory));
        Assert.True(Path.IsPathRooted(environment.BaseDirectory));
        Assert.True(Path.EndsInDirectorySeparator(environment.BaseDirectory));
        Assert.True(Path.IsPathRooted(environment.TempDirectory));
        Assert.True(Path.EndsInDirectorySeparator(environment.TempDirectory));
    }

    [Fact]
    public void TheProcessEnvironmentsBaseDirectoryHoldsTheApplicationsOwnFiles()
    {
        var assembly = $"{typeof(EnvironmentTests).Assembly.GetName().Name}.dll";

        Assert.True(new PhysicalFileSystem().Files.Exists(Path.Combine(new ProcessEnvironment().BaseDirectory, assembly)));
    }

    [Fact]
    public void TheProcessEnvironmentReportsTheRunningProcess()
    {
        var environment = new ProcessEnvironment();

        Assert.True(environment.ProcessId > 0);
        Assert.True(environment.ProcessorCount > 0);
        Assert.Equal(IntPtr.Size == 8, environment.Is64BitProcess);
        Assert.True(Path.IsPathRooted(environment.ProcessPath));
    }

    [Fact]
    public void TheProcessEnvironmentReportsTheMachineAndItsUser()
    {
        var environment = new ProcessEnvironment();

        Assert.NotEmpty(environment.MachineName);
        Assert.NotEmpty(environment.UserName);
        Assert.NotEmpty(environment.UserDomainName);
        Assert.Equal(OperatingSystem.IsWindows(), environment.OsVersion.Platform == PlatformID.Win32NT);
        Assert.True(environment.Is64BitOperatingSystem || !environment.Is64BitProcess, "A 64-bit process needs a 64-bit operating system.");
    }

    [Fact]
    public void AnInMemoryEnvironmentReportsTheMachineAndUserItWasGiven()
    {
        var windows = new OperatingSystem(PlatformID.Win32NT, new Version(10, 0));
        var environment = new InMemoryEnvironment(new InMemoryEnvironmentOptions
        {
            ProcessPath = "/tool/run",
            Is64BitOperatingSystem = false,
            OsVersion = windows,
            MachineName = "workshop",
            UserName = "ada",
            UserDomainName = "guild",
        });

        Assert.Equal("/tool/run", environment.ProcessPath);
        Assert.False(environment.Is64BitOperatingSystem);
        Assert.Same(windows, environment.OsVersion);
        Assert.Equal("workshop", environment.MachineName);
        Assert.Equal("ada", environment.UserName);
        Assert.Equal("guild", environment.UserDomainName);
    }

    [Fact]
    public void AnInMemoryEnvironmentReportsTheProcessFactsItWasGiven()
    {
        var environment = new InMemoryEnvironment(new InMemoryEnvironmentOptions
        {
            ProcessId = 42,
            ProcessorCount = 8,
            Is64BitProcess = false,
        });

        Assert.Equal(42, environment.ProcessId);
        Assert.Equal(8, environment.ProcessorCount);
        Assert.False(environment.Is64BitProcess);
    }

    [Fact]
    public void AnInMemoryEnvironmentDoesNotDependOnTheMachineByDefault()
    {
        var environment = new InMemoryEnvironment();

        Assert.Equal(1, environment.ProcessId);
        Assert.Equal(1, environment.ProcessorCount);
        Assert.True(environment.Is64BitProcess);
        Assert.Null(environment.ProcessPath);
        Assert.True(environment.Is64BitOperatingSystem);
        Assert.Equal(PlatformID.Unix, environment.OsVersion.Platform);
        Assert.Equal("machine", environment.MachineName);
        Assert.Equal("user", environment.UserName);
        Assert.Equal("machine", environment.UserDomainName);
    }

    [Fact]
    public void AnInMemoryEnvironmentReportsTheVariablesItWasGiven()
    {
        var environment = new InMemoryEnvironment(new InMemoryEnvironmentOptions
        {
            Variables = new Dictionary<string, string>(StringComparer.Ordinal) { [VariableName] = VariableValue },
        });

        Assert.Equal(VariableValue, environment.GetVariable(VariableName));
        Assert.Null(environment.GetVariable("UNSET_VARIABLE"));
        Assert.Equal(VariableValue, Assert.Single(environment.GetVariables()).Value);
    }

    [Fact]
    public void AnInMemoryEnvironmentReportsAMissingFolderAsEmpty()
    {
        var environment = new InMemoryEnvironment(new InMemoryEnvironmentOptions
        {
            Folders = new Dictionary<Environment.SpecialFolder, string> { [Environment.SpecialFolder.UserProfile] = FolderPath },
        });

        Assert.Equal(FolderPath, environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        Assert.Equal(string.Empty, environment.GetFolderPath(Environment.SpecialFolder.MyMusic));
    }

    [Fact]
    public void AnInMemoryBaseOrTempDirectoryGainsATrailingSeparator()
    {
        var environment = new InMemoryEnvironment(new InMemoryEnvironmentOptions { BaseDirectory = "/tool", TempDirectory = "/scratch" });

        Assert.Equal("/tool" + Path.DirectorySeparatorChar, environment.BaseDirectory);
        Assert.Equal("/scratch" + Path.DirectorySeparatorChar, environment.TempDirectory);
    }
}
