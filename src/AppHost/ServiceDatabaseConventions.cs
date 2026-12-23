using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

namespace Meadowlark.Foundation.AppHost;

// Static because it holds only pure functions and the registration of one parameter. Public so that packages that
// put the database elsewhere, such as Meadowlark.Foundation.AppHost.Azure, share AddServiceDatabase's conventions.

/// <summary>
/// Provides the conventions every service database follows: the application role, its generated password, and the
/// environment variables the migration job reads them from.
/// </summary>
public static class ServiceDatabaseConventions
{
    /// <summary>The environment variable from which the migration job reads the application role's name.</summary>
    public const string RoleNameVariable = "Persistence__ApplicationRole__Name";

    /// <summary>The environment variable from which the migration job reads the application role's password.</summary>
    public const string RolePasswordVariable = "Persistence__ApplicationRole__Password";

    /// <summary>The length, in characters, of the application role's generated password.</summary>
    public const int PasswordLength = 32;

    /// <summary>Gets the role the services connect as.</summary>
    /// <param name="name">The service's name, such as <c>orders</c>.</param>
    /// <param name="options">The database's options.</param>
    /// <returns>
    /// <see cref="ServiceDatabaseOptions.ApplicationRole"/>, or the service's name with each hyphen replaced by an
    /// underscore, followed by <c>_app</c>.
    /// </returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="name"/> or the role is empty, contains a character that is not allowed, or does not start with a
    /// letter.
    /// </exception>
    public static string RoleOf(string name, ServiceDatabaseOptions options)
    {
        ThrowIfInvalid(name, '-', "service's name", "orders", nameof(name));
        var role = options.ApplicationRole ?? $"{name.Replace('-', '_')}_app";
        ThrowIfInvalid(role, '_', "application role", "orders_app", nameof(options));
        return role;
    }

    /// <summary>Adds the application role's password parameter, <c>&lt;name&gt;-db-app-password</c>.</summary>
    /// <param name="builder">The app host's builder.</param>
    /// <param name="name">The service's name, such as <c>orders</c>.</param>
    /// <returns>The parameter's resource builder.</returns>
    /// <remarks>
    /// The password is a secret that contains only letters and digits. It is generated once and kept in the app host's
    /// user secrets.
    /// </remarks>
    public static IResourceBuilder<ParameterResource> AddRolePassword(IDistributedApplicationBuilder builder, string name) =>
        // No special characters: the password goes into a connection string, and the migration job accepts only
        // printable ASCII.
        builder.AddParameter(
            $"{name}-db-app-password", new GenerateParameterDefault { MinLength = PasswordLength, Special = false }, secret: true, persist: true);

    // The name becomes resource and database names. The role goes into the connection string unescaped, where a
    // semicolon or an equals sign would change the string's meaning.
    private static void ThrowIfInvalid(string value, char separator, string what, string example, string parameter)
    {
        if (value.Length == 0 || value[0] is < 'a' or > 'z'
            || value.Any(character => character != separator && character is not (>= 'a' and <= 'z' or >= '0' and <= '9')))
        {
            var separators = separator == '-' ? "hyphens" : "underscores";
            throw new ArgumentException(
                $"The {what} is '{value}'; expected lowercase letters, digits, and {separators}, starting with a letter, such as '{example}'.", parameter);
        }
    }
}
