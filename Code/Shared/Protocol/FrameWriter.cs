using System.Buffers.Binary;
using UDM08.Shared.Packets;

namespace UDM08.Shared.Protocol;

public static class FrameWriter
{
    public static byte[] BuildFrame(ChatEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        byte[] payloadBytes = envelope.ToUtf8Bytes();
        if (payloadBytes.Length == 0 || payloadBytes.Length > ProtocolConstants.MaxPayloadSizeBytes)
        {
            throw new InvalidOperationException("Payload size exceeds the allowed limit.");
        }

        byte[] frame = new byte[ProtocolConstants.LengthPrefixSize + payloadBytes.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(0, ProtocolConstants.LengthPrefixSize), payloadBytes.Length);
        Buffer.BlockCopy(payloadBytes, 0, frame, ProtocolConstants.LengthPrefixSize, payloadBytes.Length);

        return frame;
    }

    public static async Task WriteFrameAsync(
        Stream stream,
        ChatEnvelope envelope,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        byte[] frame = BuildFrame(envelope);
        await stream.WriteAsync(frame, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }
}
