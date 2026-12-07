using Microsoft.AspNetCore.DataProtection.Repositories;

namespace Meadowlark.Foundation.DataProtection;

/// <summary>The store the keys were kept in before, whose keys and revocations are copied once into the new one.</summary>
internal sealed record KeyImport(IXmlRepository Source);
