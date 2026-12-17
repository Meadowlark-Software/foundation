namespace Meadowlark.Foundation.Hosting;

/// <summary>Defines settings that check their own values when the host starts.</summary>
/// <remarks>
/// <c>AddSettings</c> and <see cref="SettingsReader"/> call <see cref="Check"/> after binding, and the host fails to start
/// if it records a problem.
/// </remarks>
public interface ICheckedSettings
{
    /// <summary>Records each invalid value with <see cref="SettingsCheck.Require"/>.</summary>
    /// <param name="check">The check that collects the problems.</param>
    void Check(SettingsCheck check);
}
