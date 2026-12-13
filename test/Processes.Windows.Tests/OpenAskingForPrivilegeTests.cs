namespace Meadowlark.Foundation.Processes.Windows.Tests;

public sealed class OpenAskingForPrivilegeTests
{
    private const int AccessDenied = 5;
    private const int InvalidParameter = 87;

    private int _opens;
    private int _asks;

    [Fact]
    public void ARefusalStaysAccessDeniedWhenThePrivilegeIsNotGranted()
    {
        var result = WindowsProcessManager.OpenAskingForPrivilege(Opens((0, AccessDenied)), Grants(false));

        Assert.Equal((0, AccessDenied, "asked"), result);
        Assert.Equal((1, 1), (_opens, _asks));
    }

    [Fact]
    public void ARefusalIsTriedAgainOnceThePrivilegeIsGranted()
    {
        var result = WindowsProcessManager.OpenAskingForPrivilege(Opens((0, AccessDenied), (42, 0)), Grants(true));

        Assert.Equal((42, 0, "asked"), result);
        Assert.Equal((2, 1), (_opens, _asks));
    }

    [Fact]
    public void AFailureOfTheSecondTryIsTheOneReported()
    {
        var result = WindowsProcessManager.OpenAskingForPrivilege(Opens((0, AccessDenied), (0, InvalidParameter)), Grants(true));

        Assert.Equal((0, InvalidParameter, "asked"), result);
    }

    [Theory]
    [InlineData(42, 0)]
    [InlineData(0, InvalidParameter)]
    public void ThePrivilegeIsNotAskedForUnlessAccessWasDenied(int handle, int error)
    {
        var result = WindowsProcessManager.OpenAskingForPrivilege(Opens((handle, error)), Grants(true));

        Assert.Equal((handle, error, "SeDebugPrivilege was not needed."), result);
        Assert.Equal((1, 0), (_opens, _asks));
    }

    private Func<(nint Handle, int Error)> Opens(params (nint Handle, int Error)[] results) => () => results[_opens++];

    private WindowsProcessManager.EnablePrivilege Grants(bool granted) => (out string note) =>
    {
        _asks++;
        note = "asked";
        return granted;
    };
}
