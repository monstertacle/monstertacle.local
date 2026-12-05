using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Monstertacle.Local;

internal sealed record EndConfirmation(Guid Decision, long Revision, string Reason, string Evidence);
internal sealed record LocalRequest(string Operation, Guid Id = default, string? Input = null, EndConfirmation? Confirmation = null, Guid? After = null)
{
    public SubscriptionAccess? Selection { get; init; }
}
internal sealed record LocalReply(bool Ok, Guid? Id = null, string? State = null, string? Certainty = null,
    string? Output = null, string? Sha256 = null, string? Error = null, long? Revision = null)
{
    public AdmissionStatus? Admission { get; init; }
    public CompletionFeed? Feed { get; init; }
    internal static LocalReply Fail(string code) => new(false, Error: code);
    [JsonIgnore] public bool Terminal => State is not ("Queued" or "Running");
}

internal static class LocalProtocol
{
    internal const int MaxInputBytes = 64 * 1024;
    internal const int MaxOutputBytes = 256 * 1024;
    private const int MaxFrame = 2 * 1024 * 1024;
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    internal static async Task<T> ReadAsync<T>(Stream stream, CancellationToken token)
    {
        byte[] header = new byte[4];
        await stream.ReadExactlyAsync(header, token);
        int size = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (size is < 1 or > MaxFrame) throw new InvalidDataException();
        byte[] body = new byte[size];
        await stream.ReadExactlyAsync(body, token);
        return JsonSerializer.Deserialize<T>(body, Json) ?? throw new InvalidDataException();
    }

    internal static async Task WriteAsync<T>(Stream stream, T value, CancellationToken token)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(value, Json);
        if (bytes.Length > MaxFrame) throw new InvalidDataException();
        byte[] header = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(header, bytes.Length);
        await stream.WriteAsync(header, token);
        await stream.WriteAsync(bytes, token);
        await stream.FlushAsync(token);
    }
}
