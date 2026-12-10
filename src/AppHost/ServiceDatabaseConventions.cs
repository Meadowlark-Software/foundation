using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

namespace Meadowlark.Foundation.AppHost;

/// <summary>
/// What every service database shares, wherever its server runs: the names it is checked against, the application role,
/// its generated password, and the variables the migration job reads them from.
/// </summary>
/// <remarks>
/// Static because it holds only pure functions and the registration of one parameter. Public so that a package placing
/// the database elsewhere, such as <c>Meadowlark.Foundation.AppHost.Azure</c>, follows <c>AddServiceDatabase</c>'s
/// conventions rather than a copy of them.
/// </remarks>
public static class ServiceDatabaseConventions
{
    /// <summary>The variable <c>Meadowlark.Foundation.Persistence.Postgres</c>' migration job reads the application role's name from.</summary>
    public const string RoleNameVariable = "Persistence__ApplicationRole__Name";

    /// <summary>The variable <c>Meadowlark.Foundation.Persistence.Postgres</c>' migration job reads the application role's password from.</summary>
    public const string RolePasswordVariable = "Persistence__ApplicationRole__Password";

    /// <summary>The length, in characters, of the application role's generated password.</summary>
    public const int PasswordLength = 32;

    /// <summary>
    /// The role the services connect as: <paramref name="options"/>' role, or the service's name with each hyphen an
    /// underscore, followed by <c>_app</c>.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="name"/> or the role has a character it may not.</exception>
    public static string RoleOf(string name, ServiceDatabaseOptions options)
    {
        ThrowIfInvalid(name, '-', "service's name", "orders", nameof(name));
        var role = options.ApplicationRole ?? $"{name.Replace('-', '_')}_app";
        ThrowIfInvalid(role, '_', "application role", "orders_app", nameof(options));
        return role;
    }

    /// <summary>
    /// The application role's password, <c>&lt;name&gt;-db-app-password</c>: a secret of letters and digits only, as it
    /// goes into a connection string and the migration job takes only printable ASCII, generated once and kept in the app
    /// host's user secrets.
    /// </summary>
    public static IResourceBuilder<ParameterResource> AddRolePassword(IDistributedApplicationBuilder builder, string name) =>
        builder.AddParameter(
            $"{name}-db-app-password", new GenerateParameterDefault { MinLength = PasswordLength, Special = false }, secret: true, persist: true);

    // The name becomes resource and database names, and the role is written into the connection string as it is, where a
    // semicolon or an equals sign would change it.
    private static void ThrowIfInvalid(string value, char separator, string what, string example, string parameter)
    {
        if (value.Length == 0 || value[0] is < 'a' or > 'z'
            || value.Any(character => character != separator && character is not (>= 'a' and <= 'z' or >= '0' and <= '9')))
        {
            var separators = separator == '-' ? "hyphens" : "underscores";
            throw new ArgumentException(
                $"The {what} is '{value}'; expected lowercase letters, digits and {separators}, starting with a letter, such as '{example}'.", parameter);
        }
    }
}
