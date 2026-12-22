using System.Net.Http.Headers;
using System.Reflection;

namespace Meadowlark.Foundation.Http;

// Static because it only computes its result from its arguments.
internal static class SourceUserAgent
{
    /// <summary>Creates a <c>User-Agent</c> such as <c>Factor/1.4.0 (someone@example.com)</c>, with the version of the client's assembly.</summary>
    public static IReadOnlyList<ProductInfoHeaderValue> Create(string product, string contact, Assembly client)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(product);
        ArgumentException.ThrowIfNullOrWhiteSpace(contact);

        // HttpClient rejects other characters only when it sends, which would fail every request instead of the registration.
        if (contact.Any(character => character is < ' ' or > '~'))
        {
            throw new ArgumentException($"The contact '{contact}' contains characters that are not printable ASCII.", nameof(contact));
        }

        try
        {
            return [new ProductInfoHeaderValue(product, VersionOf(client)), new ProductInfoHeaderValue($"({contact.Trim()})")];
        }
        catch (FormatException problem)
        {
            throw new ArgumentException(
                $"The product '{product}' and contact '{contact}' do not make a valid User-Agent. "
                + "Use one word for the product, and balance any parentheses in the contact.",
                nameof(product),
                problem);
        }
    }

    // The build appends the commit after a plus sign, which means nothing to a source.
    private static string VersionOf(Assembly client) =>
        client.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? client.GetName().Version?.ToString(3)
        ?? "0.0.0";
}
