using System.Security.Cryptography;
using System.Text.Json;

namespace Monstertacle.Local;

internal static class ArchiveProof
{
    private static readonly JsonSerializerOptions StoredJson = new() { WriteIndented = true };

    internal static JsonElement Json(byte[] bytes)
    {
        using var doc = JsonDocument.Parse(bytes, new JsonDocumentOptions { AllowDuplicateProperties = false });
        return doc.RootElement.Clone();
    }

    internal static string Text(this JsonElement item, string key) => item.GetProperty(key).GetString() ?? throw new InvalidDataException();
    internal static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    internal static string RecordHash(JsonElement value) => Hash(JsonSerializer.SerializeToUtf8Bytes(value, StoredJson));

    internal static void Match(string expected, string actual)
    {
        if (expected != actual) throw new InvalidDataException("Archive evidence does not agree.");
    }

    internal static void Digest(string expected, string actual)
    {
        if (expected.Length != 64 || !expected.All(char.IsAsciiHexDigit) ||
            !string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Archive digest mismatch.");
    }

    internal static JsonElement Accepted(JsonElement record, string phase)
    {
        if (record.GetProperty("schema").GetInt32() != 1) throw new InvalidDataException();
        Match(phase, record.Text("phase"));
        var request = record.GetProperty("request");
        Digest(record.Text("requestDigest"), RecordHash(request));
        return request;
    }
}
