using System.Text.Json;
using UDM08.Shared.Enums;

namespace UDM08.Shared.Packets;

/// <summary>
/// Gói tin chuẩn gửi qua TCP (đóng gói thành JSON UTF-8).
/// </summary>
public sealed class Packet
{
    public static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public PacketType Type { get; set; }

    /// <summary>
    /// Mã định danh yêu cầu, dùng để ghép phản hồi (MessageAccepted / Error) với yêu cầu tương ứng.
    /// </summary>
    public string RequestId { get; set; } = Guid.NewGuid().ToString("N");

    public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Nội dung DTO được serialize thành chuỗi JSON.
    /// </summary>
    public string? PayloadJson { get; set; }

    public static Packet Create<T>(PacketType type, T payload, string? requestId = null)
    {
        return new Packet
        {
            Type = type,
            RequestId = string.IsNullOrWhiteSpace(requestId) ? Guid.NewGuid().ToString("N") : requestId,
            TimestampUtc = DateTimeOffset.UtcNow,
            PayloadJson = JsonSerializer.Serialize(payload, SerializerOptions)
        };
    }

    public static Packet CreateEmpty(PacketType type, string? requestId = null)
    {
        return new Packet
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

    public static Packet? FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        return JsonSerializer.Deserialize<Packet>(json, SerializerOptions);
    }

    public static Packet? FromUtf8Bytes(byte[] utf8Bytes)
    {
        if (utf8Bytes == null || utf8Bytes.Length == 0)
        {
            return null;
        }

        return JsonSerializer.Deserialize<Packet>(utf8Bytes, SerializerOptions);
    }
}
