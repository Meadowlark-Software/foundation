namespace Meadowlark.Foundation.FileFormats;

/// <summary>How a file writes an enum's value.</summary>
public static class FileWord
{
    /// <summary>The value as a file writes it, such as <c>firstClass</c>, for a message that names one.</summary>
    /// <typeparam name="TEnum">The enum.</typeparam>
    /// <param name="value">The value, which the enum defines.</param>
    public static string Of<TEnum>(TEnum value)
        where TEnum : struct, Enum => FileJson.NameOf(value);
}
