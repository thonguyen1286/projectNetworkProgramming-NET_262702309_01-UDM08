using System.Buffers.Binary;
using System.IO;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace UDM08.Client.Services;

// Tách phần đọc/ghi để dùng FrameReader và FrameWriter khi Shared cung cấp đủ hai lớp.
internal static class ClientFrameCodec
{
    private static void ValidateLength(int size)
    {
        if (size is <= 0 or > ProtocolConstants.MaxPayloadSizeBytes)
            throw new InvalidDataException("Độ dài gói tin không hợp lệ.");
    }

    public static byte[] Encode(ChatEnvelope envelope)
    {
        byte[] data = envelope.ToUtf8Bytes();
        ValidateLength(data.Length);
        byte[] frame = new byte[ProtocolConstants.LengthPrefixSize + data.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame, data.Length);
        data.CopyTo(frame, ProtocolConstants.LengthPrefixSize);
        return frame;
    }

    public static async Task<ChatEnvelope> ReadAsync(Stream stream)
    {
        byte[] header = new byte[ProtocolConstants.LengthPrefixSize];
        await stream.ReadExactlyAsync(header).ConfigureAwait(false);
        int size = BinaryPrimitives.ReadInt32BigEndian(header);
        ValidateLength(size);

        byte[] data = new byte[size];
        await stream.ReadExactlyAsync(data).ConfigureAwait(false);
        var packet = ChatEnvelope.FromUtf8Bytes(data);
        if (packet == null || !Enum.IsDefined(packet.Type) || string.IsNullOrWhiteSpace(packet.RequestId))
            throw new InvalidDataException("Gói tin không hợp lệ.");
        return packet;
    }
}
