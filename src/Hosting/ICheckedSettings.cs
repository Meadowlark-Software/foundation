namespace Meadowlark.Foundation.Hosting;

/// <summary>
/// Settings that say which of their values are wrong, such as a limit below what a source allows, so
/// <c>AddSettings</c> stops the start naming each, rather than the service misbehaving later.
/// </summary>
public interface ICheckedSettings
{
    /// <summary>Tells <paramref name="check"/> what each value must be, with <see cref="SettingsCheck.Require"/>.</summary>
    void Check(SettingsCheck check);
}
