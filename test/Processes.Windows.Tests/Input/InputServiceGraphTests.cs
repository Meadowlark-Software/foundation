using Meadowlark.Foundation.Processes.Windows.DependencyInjection;
using Meadowlark.Foundation.Platform.DependencyInjection;
using Meadowlark.Foundation.Processes.Windows.Input.Cursor;
using Meadowlark.Foundation.Processes.Windows.Input.DependencyInjection;
using Meadowlark.Foundation.Processes.Windows.Input.Patch;
using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;
using Meadowlark.Foundation.Processes.Windows.Input.SendInput;
using Microsoft.Extensions.DependencyInjection;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Tests that a container can resolve the input services.</summary>
/// <remarks>
/// A registration whose own dependency is missing throws only when it is resolved, and here only on Windows.
/// </remarks>
public sealed class InputServiceGraphTests
{
    [Fact]
    public void EveryServiceTheInputProjectRegistersResolves()
    {
        using var provider = new ServiceCollection()
            .AddPlatformServices()
            // The patched transport opens its target through `IProcessManager`.
            .AddWindowsProcessServices()
            .AddWindowsInputServices()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        Assert.NotNull(provider.GetRequiredService<ISendInputApi>());
        Assert.NotNull(provider.GetRequiredService<IPointer>());
        Assert.Same(provider.GetRequiredService<SendInputKeyboard>(), provider.GetRequiredService<IKeyboard>());

        // The posted-message transport.
        Assert.NotNull(provider.GetRequiredService<IPostMessageApi>());
        Assert.NotNull(provider.GetRequiredService<PostMessageInputComposer>());

        // The concrete cursor mover is registered as itself, so nothing else would fail without its registration.
        Assert.NotNull(provider.GetRequiredService<ICursorMover>());
        Assert.NotNull(provider.GetRequiredService<SetCursorPosCursorMover>());

        // `ValidateOnBuild` does not run the factory of the opener's delegate, which resolves services.
        Assert.NotNull(provider.GetRequiredService<IRemoteProcessOpener>());

        // The patched transport is not registered as `IPointer`, so that a consumer cannot get the write path by accident.
        Assert.NotNull(provider.GetRequiredService<PatchedInputComposer>());
    }
}
