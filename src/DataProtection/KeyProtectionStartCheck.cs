using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>
/// Fails the host's start when the <c>DataProtection</c> settings are unusable: it checks them, makes the chosen way's
/// encryptor, which reads that way's settings, and loads the certificates set to decrypt with. A host that is only built,
/// such as one a test builds to check its composition, never runs it.
/// </summary>
/// <remarks>
/// ASP.NET reads the key ring as the host starts, but only logs a failure, so without this a misconfigured service would
/// start, answer its readiness probe, and fail every request that protects or reads a value. It reaches no outside
/// service: a Key Vault key is first used when a key is wrapped or unwrapped.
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
