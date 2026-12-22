using System.ComponentModel;
using System.Runtime.ExceptionServices;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Restores several patches, so that one that cannot be restored does not leave the others in the target.</summary>
internal static class PatchRestore
{
    /// <summary>Runs every restore in order, then throws the first failure, if any.</summary>
    /// <param name="restores">The methods that each restore one patch.</param>
    /// <exception cref="Win32Exception">At least one restore failed.</exception>
    public static void All(params ReadOnlySpan<Action> restores)
    {
        Win32Exception? first = null;

        foreach (var restore in restores)
        {
            try
            {
                restore();
            }
            catch (Win32Exception failure)
            {
                first ??= failure;
            }
        }

        if (first is not null)
        {
            ExceptionDispatchInfo.Throw(first);
        }
    }
}
