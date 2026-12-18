using System.Buffers.Binary;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace UDM08.Client.Services;

internal static class ClientFrameReader
{
    private static readonly JsonSerializerOptions ReadOptions = CreateReadOptions();

    private static JsonSerializerOptions CreateReadOptions()
    {
        // ChatEnvelope tự sinh ID khi tạo gói gửi. Gói nhận phải dùng ID từ Server.
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            if (info.Type == typeof(ChatEnvelope))
                info.CreateObject = () => new ChatEnvelope { RequestId = string.Empty };
        });
        return new JsonSerializerOptions(ChatEnvelope.SerializerOptions) { TypeInfoResolver = resolver };
    }

    public static async Task<ChatEnvelope?> ReadAsync(Stream stream)
    {
        byte[] header = new byte[ProtocolConstants.LengthPrefixSize];
        await stream.ReadExactlyAsync(header).ConfigureAwait(false);
        int size = BinaryPrimitives.ReadInt32BigEndian(header);
        FrameValidator.ValidatePayloadLength(size);

        byte[] data = new byte[size];
        await stream.ReadExactlyAsync(data).ConfigureAwait(false);
        var packet = JsonSerializer.Deserialize<ChatEnvelope>(data, ReadOptions);
        if (packet == null || !Enum.IsDefined(packet.Type))
            throw new InvalidDataException("Gói tin không hợp lệ.");
        // Đã đọc đủ frame nên có thể bỏ qua gói thiếu ID và tiếp tục đọc gói sau.
        return string.IsNullOrWhiteSpace(packet.RequestId) ? null : packet;
    }
}
