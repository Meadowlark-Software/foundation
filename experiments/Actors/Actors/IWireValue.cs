namespace Meadowlark.Foundation.Actors;

/// <summary>Writes and reads one type as JSON, without reflection.</summary>
/// <typeparam name="T">The type.</typeparam>
public interface IWireValue<T>
{
    /// <summary>Writes a value.</summary>
    /// <param name="writer">Where to.</param>
    /// <param name="value">The value.</param>
    void Write(WireWriter writer, T value);

    /// <summary>Reads a value, throwing when the JSON is not one.</summary>
    /// <param name="reader">Where from.</param>
    /// <returns>The value.</returns>
    T Read(WireReader reader);
}
