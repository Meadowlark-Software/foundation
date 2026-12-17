using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// Represents a hosted service that fails the host's start if the <c>DataProtection</c> settings are unusable, by
/// validating them, creating the chosen way's encryptor, and loading the decryption certificates.
/// </summary>
/// <remarks>
/// A host that is built but not started never runs it. ASP.NET only logs a failure to read the key ring on start, so
/// without this check a misconfigured service would pass its readiness probe and fail every request that protects or
/// reads a value. It calls no external service: a Key Vault key is first used when a key is wrapped or unwrapped.
/// </remarks>
internal sealed class KeyProtectionStartCheck : IHostedService
{
    private readonly KeyProtectionCheck _check;
    private readonly ChosenWayEncryptor _encryptor;
    private readonly ConfiguredCertificate? _certificates;

    public KeyProtectionStartCheck(KeyProtectionCheck check, ChosenWayEncryptor encryptor, ConfiguredCertificate? certificates)
    {
        _check = check;
        _encryptor = encryptor;
        _certificates = certificates;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (_check.Chosen() is not null)
        {
            _encryptor.Prepare();
        }

        _ = _certificates?.All;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
