using Meadowlark.Foundation.Platform.DependencyInjection;
using Meadowlark.Foundation.Processes.Input;
using Meadowlark.Foundation.Processes.Windows.Input.Cursor;
using Meadowlark.Foundation.Processes.Windows.Input.Patch;
using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;
using Meadowlark.Foundation.Processes.Windows.Input.SendInput;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Meadowlark.Foundation.Processes.Windows.Input.DependencyInjection;

/// <summary>Registers the input mechanisms: injected, posted and patched.</summary>
public static class WindowsInputServiceCollectionExtensions
{
    /// <summary>
    /// Registers the three mechanisms, with the injected one as <see cref="IPointer"/> and <see cref="IKeyboard"/>.
    /// </summary>
    /// <param name="services">The services to add to.</param>
    /// <remarks>
    /// Needs Platform's <c>IEnvironment</c> and <see cref="IProcessManager"/>; adds the system's
    /// <see cref="TimeProvider"/> if none is registered. Registering changes nothing in any process: only opening a
    /// patched session writes.
    /// </remarks>
    public static IServiceCollection AddWindowsInputServices(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ISendInputApi, SendInputApi>();
        services.AddSingleton<IPointer, SendInputPointer>();
        services.TryAddSingleton<SendInputKeyboard>();
        services.Forward<IKeyboard, SendInputKeyboard>();

        services.AddSingleton<ICursorMover, SendInputCursorMover>();
        services.AddSingleton<SetCursorPosCursorMover>();

        services.AddSingleton<IPostMessageApi, PostMessageApi>();
        services.AddSingleton<PostMessageInputComposer>();

        services.AddSingleton<IPeImageReader, PeImageReader>();
        services.AddSingleton<IPeImageExports, PeImageExports>();
        services.AddSingleton<IPeImageSections, PeImageSections>();
        services.AddSingleton<IRemoteProcessOpener, RemoteProcessOpener>();
        services.AddSingleton<CreateRemoteProcess>(provider =>
        {
            var processes = provider.GetRequiredService<IProcessManager>();
            var exports = provider.GetRequiredService<IPeImageExports>();

            return (processId, writeHandle) => new RemoteProcess(processId, writeHandle, processes, exports);
        });
        services.AddSingleton<IRemotePatcher, RemotePatcher>();
        services.AddSingleton<IStaleStubRepair, OwnImageStubRepair>();
        services.AddSingleton<IInputPatcher, InputPatcher>();
        services.AddSingleton<PatchedInputComposer>();

        return services;
    }
}
