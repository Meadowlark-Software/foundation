using System.CommandLine;

namespace Meadowlark.Foundation.Commands;

/// <summary>Provides methods that create a command's positional arguments.</summary>
public static class Arguments
{
    /// <summary>Creates a positional argument that takes a default value when it is omitted.</summary>
    /// <typeparam name="T">The type of the argument's value.</typeparam>
    /// <param name="name">The argument's name, shown in help.</param>
    /// <param name="description">The argument's description, shown in help.</param>
    /// <param name="defaultValue">The value used when the argument is omitted.</param>
    /// <returns>The argument.</returns>
    public static Argument<T> Create<T>(string name, string description, T defaultValue) =>
        new(name) { Description = description, DefaultValueFactory = _ => defaultValue };

    /// <summary>Creates a required positional argument.</summary>
    /// <typeparam name="T">The type of the argument's value.</typeparam>
    /// <param name="name">The argument's name, shown in help.</param>
    /// <param name="description">The argument's description, shown in help.</param>
    /// <returns>The argument.</returns>
    public static Argument<T> Create<T>(string name, string description) =>
        new(name) { Description = description };

    /// <summary>Creates an optional positional argument whose value is the default for <typeparamref name="T"/> when it is omitted.</summary>
    /// <typeparam name="T">The type of the argument's value.</typeparam>
    /// <param name="name">The argument's name, shown in help.</param>
    /// <param name="description">The argument's description, shown in help.</param>
    /// <returns>The argument.</returns>
    /// <remarks>
    /// The parser ignores nullable annotations, so an <c>Argument&lt;string?&gt;</c> created any other way is required.
    /// </remarks>
    public static Argument<T> Optional<T>(string name, string description) =>
        new(name) { Description = description, Arity = ArgumentArity.ZeroOrOne };
}
