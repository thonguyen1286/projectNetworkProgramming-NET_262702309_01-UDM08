using System.Text.Json;
using UDM08.Shared.Enums;

namespace UDM08.Shared.Packets;

public sealed class ChatEnvelope
{
    public static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public PacketType Type { get; set; }

    public string RequestId { get; set; } = Guid.NewGuid().ToString("N");

    public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;

    public string? PayloadJson { get; set; }

    public static ChatEnvelope Create<T>(PacketType type, T payload, string? requestId = null)
    {
        return new ChatEnvelope
        {
            Type = type,
            RequestId = string.IsNullOrWhiteSpace(requestId) ? Guid.NewGuid().ToString("N") : requestId,
            TimestampUtc = DateTimeOffset.UtcNow,
            PayloadJson = JsonSerializer.Serialize(payload, SerializerOptions)
        };
    }

    public static ChatEnvelope CreateEmpty(PacketType type, string? requestId = null)
    {
        return new ChatEnvelope
        {
            Type = type,
            RequestId = string.IsNullOrWhiteSpace(requestId) ? Guid.NewGuid().ToString("N") : requestId,
            TimestampUtc = DateTimeOffset.UtcNow,
            PayloadJson = null
        };
    }

    public T? GetPayload<T>()
    {
        if (string.IsNullOrWhiteSpace(PayloadJson))
        {
            return default;
        }

        return JsonSerializer.Deserialize<T>(PayloadJson, SerializerOptions);
    }

    public string ToJson()
    {
        return JsonSerializer.Serialize(this, SerializerOptions);
    }

    public byte[] ToUtf8Bytes()
    {
        return JsonSerializer.SerializeToUtf8Bytes(this, SerializerOptions);
    }

    public static ChatEnvelope? FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        return JsonSerializer.Deserialize<ChatEnvelope>(json, SerializerOptions);
    }

    public static ChatEnvelope? FromUtf8Bytes(byte[] utf8Bytes)
    {
        if (utf8Bytes == null || utf8Bytes.Length == 0)
        {
            return null;
        }

        return JsonSerializer.Deserialize<ChatEnvelope>(utf8Bytes, SerializerOptions);
    }
}
