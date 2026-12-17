using Microsoft.AspNetCore.DataProtection.Repositories;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>Represents the previous key store, whose keys and revocations are copied once into the new one.</summary>
internal sealed record KeyImport(IXmlRepository Source);
