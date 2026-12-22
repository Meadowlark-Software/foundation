using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>A wire value made of a function each way.</summary>
internal sealed class WireValue<T> : IWireValue<T>
{
    private readonly Action<WireWriter, T> _write;
    private readonly Func<WireReader, T> _read;

    public WireValue(Action<WireWriter, T> write, Func<WireReader, T> read)
    {
        _write = write;
        _read = read;
    }

    public void Write(WireWriter writer, T value) => _write(writer, value);

    public T Read(WireReader reader) => _read(reader);

    public static WireValue<T> Of(Action<Utf8JsonWriter, T> write, Func<JsonElement, T> read) =>
        new((writer, value) => write(writer.Json, value), reader => read(reader.Json));
}
