using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TowerDominion.Toolkit.Model;

/// <summary>Logical checkpoint identity independent of native file serialization.</summary>
public sealed record NativeSaveAssociation(string Seed, string Hero, int Difficulty, int Round, string Map, string Checkpoint)
{
    public bool SameCheckpoint(NativeSaveAssociation? other) => other != null &&
        Seed == other.Seed && Hero == other.Hero && Difficulty == other.Difficulty &&
        Round == other.Round && Map == other.Map;

    public static NativeSaveAssociation? Read(ReadOnlySpan<byte> bytes)
    {
        try
        {
            using var compressed = new MemoryStream(Convert.FromBase64String(Encoding.UTF8.GetString(bytes)));
            using var gzip = new GZipStream(compressed, CompressionMode.Decompress);
            using var doc = JsonDocument.Parse(gzip);
            var root = doc.RootElement;
            string seed = root.GetProperty("EncodedSeed").GetString()!;
            string hero = root.GetProperty("HeroType").GetString()!;
            if (string.IsNullOrWhiteSpace(seed) || string.IsNullOrWhiteSpace(hero)) return null;
            int difficulty = root.GetProperty("DifficultyLevel").GetInt32();
            int round = root.GetProperty("RoundIndex").GetInt32();
            var zones = root.GetProperty("Zones").EnumerateArray().Select(z =>
            {
                var pos = z.GetProperty("NormalizedZonePos");
                return JsonSerializer.Serialize(new object[] { z.GetProperty("ZoneId").GetString()!,
                    z.GetProperty("RotationAngle").GetDouble(), pos.GetProperty("x").GetDouble(), pos.GetProperty("y").GetDouble() });
            }).OrderBy(z => z, StringComparer.Ordinal).ToArray();
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream)) WriteCanonical(writer, root, true);
            return new(seed, hero, difficulty, round, Hash(JsonSerializer.SerializeToUtf8Bytes(zones)), Hash(stream.ToArray()));
        }
        catch (Exception ex) when (ex is FormatException or IOException or InvalidDataException or JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException)
        { return null; }
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static void WriteCanonical(Utf8JsonWriter writer, JsonElement value, bool root = false)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var p in value.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    if (root && p.Name == "LastUpdated") continue;
                    writer.WritePropertyName(p.Name);
                    WriteCanonical(writer, p.Value);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in value.EnumerateArray()) WriteCanonical(writer, item);
                writer.WriteEndArray();
                break;
            case JsonValueKind.Number:
                if (value.TryGetInt64(out long integer)) writer.WriteNumberValue(integer);
                else writer.WriteNumberValue(value.GetDouble());
                break;
            default: value.WriteTo(writer); break;
        }
    }
}
