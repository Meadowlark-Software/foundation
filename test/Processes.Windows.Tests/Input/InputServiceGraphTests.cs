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

/// <summary>Keeps the input graph resolvable from a container.</summary>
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

        // The concrete cursor mover is registered as itself rather than as the interface, so nothing else would fail if its
        // registration were dropped.
        Assert.NotNull(provider.GetRequiredService<ICursorMover>());
        Assert.NotNull(provider.GetRequiredService<SetCursorPosCursorMover>());

        // The opener's delegate resolves its services when it is first resolved, which `ValidateOnBuild` does not run.
        Assert.NotNull(provider.GetRequiredService<IRemoteProcessOpener>());

        // The patched transport is resolved and never bound to `IPointer`, so a consumer that wants a pointer
        // cannot accidentally acquire the write path.
        Assert.NotNull(provider.GetRequiredService<PatchedInputComposer>());
    }
}
