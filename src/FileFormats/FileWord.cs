namespace Meadowlark.Foundation.FileFormats;

/// <summary>Provides a method that gets an enum value as a file writes it.</summary>
public static class FileWord
{
    /// <summary>Gets an enum value as a file writes it, for an error message.</summary>
    /// <typeparam name="TEnum">The enum type.</typeparam>
    /// <param name="value">A value the enum defines.</param>
    /// <returns>
    /// The value's camelCase name, such as <c>firstClass</c>, or the name its <c>JsonStringEnumMemberName</c> attribute
    /// gives.
    /// </returns>
    public static string Of<TEnum>(TEnum value)
        where TEnum : struct, Enum => FileJson.NameOf(value);
}
