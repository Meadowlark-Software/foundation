using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Processes;
using Meadowlark.Foundation.Processes.Windows.Input.Patch;
using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;
using Meadowlark.Foundation.Processes.Windows.Input.SendInput;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>The input openers, patchers and composers, wired as the container wires them.</summary>
internal static class Inputs
{
    public static RemoteProcessOpener Processes(IProcessManager processes) =>
        new((processId, writeHandle) => new(processId, writeHandle, processes, new PeImageExports(new PeImageReader())));

    public static RemotePatcher Patcher() => new();

    public static InputPatcher Patches() =>
        new(
            Patcher(),
            new PeImageSections(new PeImageReader()),
            new OwnImageStubRepair(Processes(TestProcesses.Manager), new ProcessEnvironment()));

    public static PostMessageInputComposer Posted(IPostMessageApi api, TimeProvider timeProvider, ISendInputApi injections) =>
        new(api, timeProvider, new SendInputKeyboard(injections));
}
