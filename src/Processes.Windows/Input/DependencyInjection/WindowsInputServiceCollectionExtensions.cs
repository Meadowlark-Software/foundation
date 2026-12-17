using Meadowlark.Foundation.Platform.DependencyInjection;
using Meadowlark.Foundation.Processes.Input;
using Meadowlark.Foundation.Processes.Windows.Input.Cursor;
using Meadowlark.Foundation.Processes.Windows.Input.Patch;
using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;
using Meadowlark.Foundation.Processes.Windows.Input.SendInput;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Meadowlark.Foundation.Processes.Windows.Input.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register the Windows input services: injected, posted, and patched.</summary>
public static class WindowsInputServiceCollectionExtensions
{
    /// <summary>
    /// Registers the injected, posted, and patched input services, with injected input as <see cref="IPointer"/> and
    /// <see cref="IKeyboard"/>.
    /// </summary>
    /// <param name="services">The service collection to add the services to.</param>
    /// <returns>The same service collection, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// Requires Platform's <c>IEnvironment</c> and <see cref="IProcessManager"/>, and adds
    /// <see cref="TimeProvider.System"/> if no <see cref="TimeProvider"/> is registered. Registering writes nothing into
    /// any process; only opening a patched session does.
    /// </para>
    /// <para>
    /// Injected input goes to the focused window and moves the user's mouse. <see cref="PostMessageInputComposer"/> posts
    /// input to a window without focus, and <see cref="PatchedInputComposer"/> also patches the target to read what the
    /// messages mean. <see cref="ICursorMover"/> is an injected move, and <see cref="SetCursorPosCursorMover"/> is
    /// registered as itself. Windows drops input sent to a program running at a higher integrity level than this one.
    /// </para>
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
