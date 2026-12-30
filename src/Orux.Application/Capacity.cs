using System.Text.Json;

namespace Orux.Application;

/// <summary>One immutable admission policy per server process. Restoration uses Safety.</summary>
public sealed record Capacity(
    int ContextBytes = 1024 * 1024,
    int ValueBytes = 256 * 1024,
    int RequestBytes = Capacity.DefaultRequest,
    int ResponseBytes = 2 * 1024 * 1024,
    int ToolBytes = 64 * 1024)
{
    /// <summary>Limits the size of restored Context in bytes.</summary>
    public const int MaxContext = 4 * 1024 * 1024;
    /// <summary>Limits the size of an ordinary value in bytes.</summary>
    public const int MaxValue = 1024 * 1024;
    /// <summary>Sets the default request limit in bytes.</summary>
    public const int DefaultRequest = 128 * 1024;
    /// <summary>Caps the inference request budget in bytes.</summary>
    public const int MaxRequest = 4 * 1024 * 1024;
    /// <summary>Limits encoded tool arguments in bytes.</summary>
    public const int ToolArgumentBytes = 8192;
    /// <summary>Limits captured execution evidence in bytes.</summary>
    public const int EvidenceBytes = 65536;
    /// <summary>Gets the limits for restoring previously admitted data.</summary>
    public static Capacity Safety { get; } =
        new(MaxContext, MaxValue, MaxRequest, 8 * 1024 * 1024, MaxValue);
    /// <summary>Gets the active admission policy.</summary>
    public static Capacity Current { get; private set; } = new();

    // Custom results include the history, response messages and concatenated text.
    /// <summary>Allows for history, response messages and ordinary data.</summary>
    public int EnvelopeBytes => 3 * ContextBytes + ValueBytes;
    /// <summary>Adds protocol overhead to the envelope limit.</summary>
    public int TransportBytes => EnvelopeBytes + 128 * 1024;

    /// <summary>Applies the supplied configuration.</summary>
    public static void Configure(Func<string, string?> read) => Current = Load(read);

    /// <summary>Reads and validates the configured byte limits.</summary>
    public static Capacity Load(Func<string, string?> read)
    {
        int Limit(string name, int fallback, int maximum, int minimum = 1024)
        {
            string? raw = read("ORUX_" + name + "_BYTES");
            if (raw == null)
                return fallback;
            if (int.TryParse(raw, out int n) && n >= minimum && n <= maximum)
                return n;
            throw new InvalidDataException(
                $"{name} capacity must be {minimum} to {maximum} bytes.");
        }
        var defaults = new Capacity();
        int value = Limit("VALUE", defaults.ValueBytes, MaxValue);
        return new(
            Limit("CONTEXT", defaults.ContextBytes, MaxContext),
            value,
            Limit("REQUEST", defaults.RequestBytes, MaxRequest, 256),
            Limit("RESPONSE", defaults.ResponseBytes, Safety.ResponseBytes),
            Limit("TOOL", Math.Min(defaults.ToolBytes, value), value));
    }

    // Use the same compact UTF-8 encoding as persisted JsonElement values. In
    // particular, whitespace and alternative escape spellings cannot change admission.
    /// <summary>Measures a JSON value in its compact representation.</summary>
    public static int Size(JsonElement value) => SerializedSize(value);

    /// <summary>Counts UTF-8 bytes without retaining the serialized payload.</summary>
    public static int SerializedSize<T>(T value)
    {
        using var counter = new ByteCounter();
        JsonSerializer.Serialize(counter, value);
        return counter.Count;
    }

    private sealed class ByteCounter : Stream
    {
        public int Count { get; private set; }

        public override void Write(byte[] buffer, int offset, int count) =>
            Count = checked(Count + count);

        public override void Write(ReadOnlySpan<byte> buffer) =>
            Count = checked(Count + buffer.Length);

        public override bool CanRead => false;
        public override bool CanWrite => true;
        public override bool CanSeek => false;
        public override long Length => Count;
        public override long Position
        {
            get => Count;
            set => throw new NotSupportedException();
        }

        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }

    /// <summary>Records and rejects values that exceed the supplied limit.</summary>
    public static void Check(string domain, long bytes, int limit)
    {
        if (bytes <= limit)
            return;
        Observability.CapacityRejections.Add(
            1,
            new KeyValuePair<string, object?>("domain", domain));
        InvalidDataException error =
            ValueSchema.Error(domain, $"Capacity exceeded ({bytes} bytes, limit {limit}).");
        error.Data["orux.diagnostic"] =
            $"capacity:{domain} exceeded ({bytes} bytes, limit {limit}).";
        throw error;
    }
}
