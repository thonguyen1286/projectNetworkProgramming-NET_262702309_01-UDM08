using System.Buffers.Binary;
using System.Text.Json;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;

namespace UDM08.Shared.Protocol;

public static class FrameReader
{
    public static async Task<ChatEnvelope?> ReadFrameAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        ValidateStream(stream);

        byte[]? headerBytes = await ReadHeaderBytesAsync(stream, cancellationToken);
        if (headerBytes == null)
        {
            return null;
        }

        int payloadLength = BinaryPrimitives.ReadInt32BigEndian(headerBytes);
        FrameValidator.ValidatePayloadLength(payloadLength);

        byte[] payloadBytes = await ReadExactBytesAsync(stream, payloadLength, cancellationToken);

        ChatEnvelope? envelope;
        try
        {
            envelope = ChatEnvelope.FromUtf8Bytes(payloadBytes);
        }
        catch (JsonException ex)
        {
            throw new ProtocolException(ErrorCode.InvalidJson, ex.Message);
        }

        if (envelope == null)
        {
            throw new ProtocolException(ErrorCode.InvalidFrame);
        }

        if (!Enum.IsDefined(envelope.Type))
        {
            throw new ProtocolException(ErrorCode.UnsupportedMessageType);
        }

        return envelope;
    }

    public static async Task<byte[]?> ReadHeaderBytesAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        ValidateStream(stream);

        byte[] buffer = new byte[ProtocolConstants.LengthPrefixSize];
        int totalRead = await ReadUpToAsync(stream, buffer, cancellationToken);

        if (totalRead == 0)
        {
            return null;
        }

        if (totalRead < buffer.Length)
        {
            throw new EndOfStreamException("Connection closed before receiving the complete frame header.");
        }

        return buffer;
    }

    public static async Task<byte[]> ReadExactBytesAsync(
        Stream stream,
        int byteCount,
        CancellationToken cancellationToken = default)
    {
        ValidateStream(stream);
        ArgumentOutOfRangeException.ThrowIfNegative(byteCount);

        byte[] buffer = new byte[byteCount];
        int totalRead = await ReadUpToAsync(stream, buffer, cancellationToken);

        if (totalRead < byteCount)
        {
            throw new EndOfStreamException($"Connection closed after reading {totalRead} of {byteCount} expected bytes.");
        }

        return buffer;
    }

    private static void ValidateStream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        if (!stream.CanRead)
        {
            throw new ArgumentException("Stream does not support reading.", nameof(stream));
        }
    }

    private static async Task<int> ReadUpToAsync(
        Stream stream,
        byte[] buffer,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        int totalRead = 0;

        while (totalRead < buffer.Length)
        {
            int bytesRead = await stream.ReadAsync(
                buffer.AsMemory(totalRead, buffer.Length - totalRead),
                cancellationToken);

            if (bytesRead == 0)
            {
                break;
            }

            totalRead += bytesRead;
        }

        return totalRead;
    }
}
