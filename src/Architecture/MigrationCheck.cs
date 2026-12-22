using System.Reflection;
using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Represents a check that the migration job migrates the context of every persistence project, and no other.</summary>
/// <remarks>
/// <para>
/// A slice's own tests migrate its context, so they pass even if the migration job omits the slice.
/// </para>
/// <para>
/// A persistence project is one whose name ends with the project suffix, <c>.Persistence</c> by default. Its contexts are
/// the non-abstract classes in the assembly <c>&lt;assemblyPrefix&gt;&lt;project&gt;</c> that derive from Entity
/// Framework Core's <c>DbContext</c>. The test project must reference every persistence project so that its assembly
/// loads.
/// </para>
/// </remarks>
public sealed class MigrationCheck : IArchitectureCheck
{
    private const string DbContextName = "Microsoft.EntityFrameworkCore.DbContext";

    private readonly IFileSystem _fileSystem;
    private readonly string _repositoryRoot;
    private readonly string _assemblyPrefix;
    private readonly IReadOnlyCollection<Type> _migrated;
    private readonly string _projectSuffix;

    /// <summary>Initializes a new instance of the <see cref="MigrationCheck"/> class.</summary>
    /// <param name="repositoryRoot">The path of the repository root.</param>
    /// <param name="assemblyPrefix">
    /// The prefix of a project's assembly name before the project name, such as <c>Meadowlark.Orders.</c>, or an empty string
    /// if they are the same.
    /// </param>
    /// <param name="migrated">
    /// The contexts the migration job migrates, such as <c>builder.Services.MigratedContexts()</c> from
    /// <c>Meadowlark.Foundation.Persistence.Postgres</c> after the migration host's registration.
    /// </param>
    /// <param name="projectSuffix">The suffix of a persistence project's name. The default is <c>.Persistence</c>.</param>
    /// <param name="fileSystem">The file system to read from, or <see langword="null"/> to read the disk.</param>
    public MigrationCheck(
        string repositoryRoot,
        string assemblyPrefix,
        IReadOnlyCollection<Type> migrated,
        string projectSuffix = ".Persistence",
        IFileSystem? fileSystem = null)
    {
        _projectSuffix = projectSuffix;
        _fileSystem = fileSystem ?? new PhysicalFileSystem();
        _repositoryRoot = repositoryRoot;
        _assemblyPrefix = assemblyPrefix;
        _migrated = migrated;
    }

    /// <inheritdoc/>
    public string Name => "The migration job migrates the context of every persistence project";

    /// <inheritdoc/>
    public async Task<CheckResult> RunAsync(CancellationToken cancellationToken)
    {
        var projects = (await new ProjectReader(_fileSystem, _repositoryRoot).ReadAsync(cancellationToken).ConfigureAwait(false))
            .Where(project => project.Name.EndsWith(_projectSuffix, StringComparison.Ordinal))
            .OrderBy(project => project.Name, StringComparer.Ordinal)
            .ToList();

        var violations = new List<Violation>();
        var contexts = new List<Type>();
        foreach (var project in projects)
        {
            if (Load(_assemblyPrefix + project.Name) is not { } assembly)
            {
                violations.Add(Violation.Of(
                    project.Name,
                    $"is a persistence project, but its assembly {_assemblyPrefix}{project.Name} did not load; reference the project from the test project",
                    project.RelativePath));
                continue;
            }

            contexts.AddRange(assembly.GetTypes().Where(IsContext));
        }

        violations.AddRange(contexts.Where(context => !_migrated.Contains(context))
            .Select(context => Violation.Of(NameOf(context), "is a persistence project's context, but the migration job does not migrate it")));
        violations.AddRange(_migrated.Where(context => !contexts.Contains(context))
            .Select(context => Violation.Of(NameOf(context), "is migrated by the job, but is in no persistence project")));

        return new CheckResult
        {
            Check = Name,
            Inspected = [.. contexts.Select(NameOf).Order(StringComparer.Ordinal)],
            Violations = violations,
        };
    }

    private static Assembly? Load(string name)
    {
        try
        {
            return Assembly.Load(name);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    private static bool IsContext(Type type)
    {
        if (!type.IsClass || type.IsAbstract)
        {
            return false;
        }

        for (var ancestor = type.BaseType; ancestor is not null; ancestor = ancestor.BaseType)
        {
            if (ancestor.FullName == DbContextName)
            {
                return true;
            }
        }

        return false;
    }

    private static string NameOf(Type type) => type.FullName ?? type.Name;
}
