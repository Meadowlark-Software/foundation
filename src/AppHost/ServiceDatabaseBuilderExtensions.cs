using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

namespace Meadowlark.Foundation.AppHost;

/// <summary>A service's Postgres database in an Aspire app host, and the services that connect to it.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class ServiceDatabaseBuilderExtensions
{
    internal const string RoleNameVariable = "Persistence__ApplicationRole__Name";
    internal const string RolePasswordVariable = "Persistence__ApplicationRole__Password";
    internal const int PasswordLength = 32;

    /// <summary>
    /// Adds a Postgres container, <c>&lt;name&gt;-postgres</c>, with its data in a volume; its database,
    /// <c>&lt;name&gt;-db</c>, called <c>&lt;name&gt;</c> on the server; a generated secret, kept in the app host's user
    /// secrets, for the password of the role the services connect as; and the migration job, <c>&lt;name&gt;-migrations</c>,
    /// which waits for the database, migrates it as the administrator and keeps that role in step.
    /// </summary>
    /// <param name="builder">The app host's builder.</param>
    /// <param name="name">The service's name, such as <c>orders</c>: lowercase letters, digits and hyphens, starting with a letter.</param>
    /// <param name="migrations">The migration host's project file, relative to the app host's directory.</param>
    /// <param name="options">Where the database departs from the defaults; null keeps them all.</param>
    /// <returns>The resources added, which <c>WithServiceDatabase</c> connects a service to.</returns>
    /// <exception cref="ArgumentException"><paramref name="name"/> or the role in <paramref name="options"/> has a character it may not.</exception>
    public static ServiceDatabase AddServiceDatabase(
        this IDistributedApplicationBuilder builder, string name, string migrations, ServiceDatabaseOptions? options = null)
    {
        options ??= new ServiceDatabaseOptions();
        ThrowIfInvalid(name, '-', "service's name", "orders", nameof(name));
        var role = options.ApplicationRole ?? $"{name.Replace('-', '_')}_app";
        ThrowIfInvalid(role, '_', "application role", "orders_app", nameof(options));

        // Letters and digits only: the password goes into a connection string, and the migration job takes only
        // printable ASCII.
        var password = builder.AddParameter(
            $"{name}-db-app-password", new GenerateParameterDefault { MinLength = PasswordLength, Special = false }, secret: true, persist: true);

        var server = builder.AddPostgres($"{name}-postgres");
        if (options.DataVolume)
        {
            server.WithDataVolume();
        }

        var database = server.AddDatabase($"{name}-db", name);

        var migrationJob = builder
            .AddDotnetProject($"{name}-migrations", migrations)
            .WithReference(database)
            .WithEnvironment(RoleNameVariable, role)
            .WithEnvironment(RolePasswordVariable, password)
            .WaitFor(database);

        return new ServiceDatabase(server, database, migrationJob, password, role);
    }

    /// <summary>
    /// Gives a service the connection string <c>ConnectionStrings__&lt;name&gt;-db</c>, which signs in as the application
    /// role, never as the administrator, and starts it only once the database is up and the migration job has finished.
    /// </summary>
    /// <typeparam name="T">The service's resource type, such as a .NET project.</typeparam>
    /// <param name="service">The service.</param>
    /// <param name="database">The database <c>AddServiceDatabase</c> added.</param>
    /// <returns><paramref name="service"/>, for chaining.</returns>
    public static IResourceBuilder<T> WithServiceDatabase<T>(this IResourceBuilder<T> service, ServiceDatabase database)
        where T : IResourceWithEnvironment, IResourceWithWaitSupport =>
        service
            .WithEnvironment($"ConnectionStrings__{database.Database.Resource.Name}", database.ApplicationConnectionString)
            .WaitFor(database.Database)
            .WaitForCompletion(database.Migrations);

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
