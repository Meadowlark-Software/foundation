using System.Security.Cryptography.X509Certificates;
using Azure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Starling.Host.Persistence;

// How the data protection keys are encrypted before they are stored, chosen by DataProtection:Protection, so reading the
// keys table, or a backup of it, is not enough to forge a session or read one. To protect them another way, add an entry
// to Ways that reads its own settings from the section.
internal static class KeyProtection
{
    public const string SectionName = "DataProtection";
    public const string ProtectionKey = "Protection";

    private static readonly Dictionary<string, Action<IDataProtectionBuilder, IConfigurationSection>> Ways =
        new(StringComparer.OrdinalIgnoreCase)
        {
            // DataProtection:CertificatePath names a PFX file, such as a mounted secret; DataProtection:CertificatePassword
            // is its password, if it has one.
            ["Certificate"] = (protection, section) => protection.ProtectKeysWithCertificate(
                X509CertificateLoader.LoadPkcs12FromFile(Required(section, "CertificatePath"), section["CertificatePassword"])),

            // DataProtection:KeyId names an RSA key in Azure Key Vault, such as https://<vault>.vault.azure.net/keys/<name>,
            // which the API's identity may wrap and unwrap with.
            ["AzureKeyVault"] = (protection, section) => protection.ProtectKeysWithAzureKeyVault(
                new Uri(Required(section, "KeyId")), new DefaultAzureCredential()),
        };

    // Outside development the keys must be protected, so a deployment without the setting refuses to start rather than
    // store them in the clear. The API and the migration job both call this, and need the same settings. The settings are
    // read only when data protection is registered with the result, which the build that writes the OpenAPI document
    // never does: it has none of them, and keeps its keys in memory.
    public static Action<IDataProtectionBuilder> For(IHostApplicationBuilder builder) =>
        protection => Protect(builder, protection);

    private static void Protect(IHostApplicationBuilder builder, IDataProtectionBuilder protection)
    {
        var section = builder.Configuration.GetSection(SectionName);
        var name = section[ProtectionKey];
        if (string.IsNullOrEmpty(name))
        {
            if (builder.Environment.IsDevelopment())
            {
                return;
            }

            throw new InvalidOperationException(
                $"{SectionName}:{ProtectionKey} is not set; outside development the data protection keys must be encrypted. Set it to one of: {string.Join(", ", Ways.Keys)}.");
        }

        if (!Ways.TryGetValue(name, out var protect))
        {
            throw new InvalidOperationException(
                $"{SectionName}:{ProtectionKey} is {name}, which is none of: {string.Join(", ", Ways.Keys)}.");
        }

        protect(protection, section);
    }

    private static string Required(IConfigurationSection section, string key) =>
        section[key] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"{section.Path}:{key} is not set, and {section.Path}:{ProtectionKey} needs it.");
}
