using System.CommandLine;

namespace Meadowlark.Foundation.Commands;

/// <summary>Creates a command's positional arguments.</summary>
public static class Arguments
{
    /// <summary>A positional that takes a default value when it is omitted.</summary>
    public static Argument<T> Create<T>(string name, string description, T defaultValue) =>
        new(name) { Description = description, DefaultValueFactory = _ => defaultValue };

    /// <summary>A positional that must be given.</summary>
    public static Argument<T> Create<T>(string name, string description) =>
        new(name) { Description = description };

    /// <summary>A positional that may be omitted.</summary>
    /// <remarks>
    /// <c>Argument&lt;string?&gt;</c> is required without this: a reference type's nullability says nothing to the parser,
    /// so an omitted argument is a parse error, not a null.
    /// </remarks>
    public static Argument<T> Optional<T>(string name, string description) =>
        new(name) { Description = description, Arity = ArgumentArity.ZeroOrOne };
}
