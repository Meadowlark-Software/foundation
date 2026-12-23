# Data protection keeps the roles a service already has on its vault

**Question.** `WithKeyVaultDataProtection(vault)` gives the service Key Vault Crypto User on `vault` with Aspire's
`WithRoleAssignments`. Aspire gives a service that references a vault, such as through one of its secrets, the vault's
default roles only while the service has no role assignment of its own on it, so that call took them away. Given the
vault `AddAzureServiceDatabase` makes, the migration job lost Key Vault Secrets User, which it needs to read the
administrator's connection string, and the deploy would have failed; Finch found it, and used a separate vault, as
Factor does. Should the method make sharing a vault work, refuse a shared vault when publishing, or only document that
the key needs a vault of its own?

**Choice.** Make sharing work. Before adding Crypto User, if the service has no assignment of its own on the vault and
the vault has default roles, the method looks for the vault among the service's direct dependencies. It uses Aspire's
public `GetResourceDependenciesAsync(..., ResourceDependencyDiscoveryMode.DirectOnly)`, the call Aspire's own preparer
makes to decide the same thing. If the vault is there, the method gives the service those default roles as its own
assignment. Aspire unions every assignment a service has on one target, so the service ends with its roles plus Crypto
User. A service that already has an assignment on the vault, such as the empty one `WithServiceDatabase` adds so a
service cannot read the administrator's secret, has no defaults to lose and is left with that assignment plus Crypto
User.

The alternatives were refusing the shared vault, which would stop a valid model and still need the same reference
check to tell which services are affected; and documenting a separate vault as required, which leaves the next app to
find the failure at deploy, as Finch did.

**Reason.** The fix uses only public Aspire API, decides as Aspire decides, and costs a consumer nothing; a separate
vault stays a choice, kept for separate rights and purge protection, not a requirement.

**Revisit** if Aspire changes how it finds a service's references or applies default roles, such as unioning explicit
assignments with defaults itself, when the method's own step can go.
