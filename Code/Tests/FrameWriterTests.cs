using System.Buffers.Binary;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace UDM08.Tests;

[TestClass]
public class FrameWriterTests
{
    [TestMethod]
    public void BuildFrame_ShouldWriteBigEndianLengthHeaderAndUtf8Json()
    {
        var dto = new SendMessageDto
        {
            RecipientId = "u-02",
            Content = "Xin chào Tiếng Việt 😀"
        };

        var envelope = ChatEnvelope.Create(PacketType.SendMessage, dto, "req-frame-1");
        byte[] expectedPayload = envelope.ToUtf8Bytes();
        byte[] frame = FrameWriter.BuildFrame(envelope);

        Assert.HasCount(ProtocolConstants.LengthPrefixSize + expectedPayload.Length, frame);

        int headerLength = BinaryPrimitives.ReadInt32BigEndian(frame.AsSpan(0, ProtocolConstants.LengthPrefixSize));
        Assert.AreEqual(expectedPayload.Length, headerLength);

        byte[] actualPayload = new byte[headerLength];
        Buffer.BlockCopy(frame, ProtocolConstants.LengthPrefixSize, actualPayload, 0, headerLength);
        CollectionAssert.AreEqual(expectedPayload, actualPayload);

        ChatEnvelope? restored = ChatEnvelope.FromUtf8Bytes(actualPayload);
        Assert.IsNotNull(restored);
        Assert.AreEqual("Xin chào Tiếng Việt 😀", restored.GetPayload<SendMessageDto>()?.Content);
    }

    [TestMethod]
    public async Task WriteFrameAsync_ShouldWriteCompleteFrameToStream()
    {
        var envelope = ChatEnvelope.Create(PacketType.Ping, new PingDto(), "req-ping-stream");
        using var stream = new MemoryStream();

        await FrameWriter.WriteFrameAsync(stream, envelope);

        byte[] writtenBytes = stream.ToArray();
        int payloadLength = BinaryPrimitives.ReadInt32BigEndian(writtenBytes.AsSpan(0, ProtocolConstants.LengthPrefixSize));

        Assert.HasCount(ProtocolConstants.LengthPrefixSize + payloadLength, writtenBytes);

        byte[] payloadBytes = new byte[payloadLength];
        Buffer.BlockCopy(writtenBytes, ProtocolConstants.LengthPrefixSize, payloadBytes, 0, payloadLength);

        ChatEnvelope? restored = ChatEnvelope.FromUtf8Bytes(payloadBytes);
        Assert.IsNotNull(restored);
        Assert.AreEqual(PacketType.Ping, restored.Type);
        Assert.AreEqual("req-ping-stream", restored.RequestId);
    }

    [TestMethod]
    public void BuildFrame_WhenPayloadExceeds64KiB_ShouldThrowPayloadTooLarge()
    {
        string oversizedText = new string('a', ProtocolConstants.MaxPayloadSizeBytes + 100);
        var dto = new SendMessageDto
        {
            RecipientId = "u-02",
            Content = oversizedText
        };

        var envelope = ChatEnvelope.Create(PacketType.SendMessage, dto);

        var exception = Assert.ThrowsExactly<ProtocolException>(() => FrameWriter.BuildFrame(envelope));
        Assert.AreEqual(ErrorCode.PayloadTooLarge, exception.ErrorCode);
    }
}
