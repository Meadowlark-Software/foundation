using Aspire.Hosting.Azure;
using Azure.Core;

namespace Meadowlark.Foundation.AppHost.Azure.Tests;

internal sealed class FixedCredentials : ITokenCredentialProvider
{
    public TokenCredential TokenCredential { get; } = new Fixed();

    private sealed class Fixed : TokenCredential
    {
        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            new("deploy-token", DateTimeOffset.MaxValue);

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            ValueTask.FromResult(GetToken(requestContext, cancellationToken));
    }
}
