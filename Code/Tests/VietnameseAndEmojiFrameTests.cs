using System.Buffers.Binary;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace UDM08.Tests;

[TestClass]
public class VietnameseAndEmojiFrameTests
{
    [TestMethod]
    public void BuildFrame_WithVietnameseNewLinesAndEmoji_ShouldSetBigEndianHeaderToUtf8ByteLength()
    {
        string content = "Xin chào cả nhóm!\nHôm nay kiểm thử tiếng Việt có dấu: ă, â, đ, ê, ô, ơ, ư.\nEmoji: 😀🎉❤️👍🇻🇳👨‍👩‍👧‍👦";
        var dto = new SendMessageDto
        {
            RecipientId = "u-02",
            Content = content,
            ReplyToMessageId = "msg-01"
        };

        var envelope = ChatEnvelope.Create(PacketType.SendMessage, dto, "req-vn-emoji");
        byte[] expectedPayload = envelope.ToUtf8Bytes();
        byte[] frame = FrameWriter.BuildFrame(envelope);

        int headerLength = BinaryPrimitives.ReadInt32BigEndian(frame.AsSpan(0, ProtocolConstants.LengthPrefixSize));
        Assert.AreEqual(expectedPayload.Length, headerLength);
        Assert.HasCount(ProtocolConstants.LengthPrefixSize + expectedPayload.Length, frame);

        byte expectedByte0 = (byte)((expectedPayload.Length >> 24) & 0xFF);
        byte expectedByte1 = (byte)((expectedPayload.Length >> 16) & 0xFF);
        byte expectedByte2 = (byte)((expectedPayload.Length >> 8) & 0xFF);
        byte expectedByte3 = (byte)(expectedPayload.Length & 0xFF);

        Assert.AreEqual(expectedByte0, frame[0]);
        Assert.AreEqual(expectedByte1, frame[1]);
        Assert.AreEqual(expectedByte2, frame[2]);
        Assert.AreEqual(expectedByte3, frame[3]);

        byte[] payloadBytes = new byte[headerLength];
        Buffer.BlockCopy(frame, ProtocolConstants.LengthPrefixSize, payloadBytes, 0, headerLength);

        ChatEnvelope? restored = ChatEnvelope.FromUtf8Bytes(payloadBytes);
        SendMessageDto? restoredDto = restored?.GetPayload<SendMessageDto>();

        Assert.IsNotNull(restoredDto);
        Assert.AreEqual(content, restoredDto.Content);
        Assert.AreEqual("msg-01", restoredDto.ReplyToMessageId);
    }

    [TestMethod]
    public async Task WriteFrameAsync_WithVietnameseMessageDto_ShouldPreserveReplyAndEmoji()
    {
        var message = new MessageDto
        {
            MessageId = "msg-500",
            SenderId = "u-01",
            SenderName = "Nguyễn Minh Quân",
            SenderAvatarId = "avatar_01",
            RecipientId = "u-02",
            Content = "Nhớ gửi báo cáo đúng hạn nha 🚀✨",
            SentAtUtc = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero),
            ReplyTo = new ReplyPreviewDto
            {
                MessageId = "msg-499",
                SenderId = "u-02",
                SenderName = "Trần Thị Bình",
                Content = "Mấy giờ mình nộp bài vậy Quân?"
            },
            IsForwarded = false
        };

        var envelope = ChatEnvelope.Create(PacketType.MessageReceived, message, "req-msg-vn");
        using var stream = new MemoryStream();

        await FrameWriter.WriteFrameAsync(stream, envelope);

        byte[] allBytes = stream.ToArray();
        int payloadLength = BinaryPrimitives.ReadInt32BigEndian(allBytes.AsSpan(0, ProtocolConstants.LengthPrefixSize));
        Assert.HasCount(ProtocolConstants.LengthPrefixSize + payloadLength, allBytes);

        string jsonText = Encoding.UTF8.GetString(allBytes, ProtocolConstants.LengthPrefixSize, payloadLength);
        ChatEnvelope? restored = ChatEnvelope.FromJson(jsonText);
        MessageDto? restoredMessage = restored?.GetPayload<MessageDto>();

        Assert.IsNotNull(restoredMessage);
        Assert.AreEqual("Nguyễn Minh Quân", restoredMessage.SenderName);
        Assert.AreEqual("Nhớ gửi báo cáo đúng hạn nha 🚀✨", restoredMessage.Content);
        Assert.IsNotNull(restoredMessage.ReplyTo);
        Assert.AreEqual("Mấy giờ mình nộp bài vậy Quân?", restoredMessage.ReplyTo.Content);
    }

    [TestMethod]
    public void BuildFrame_WhenMultiByteEmojiContentExceeds64KiB_ShouldThrowPayloadTooLarge()
    {
        string emojiContent = string.Concat(Enumerable.Repeat("😀", 18000));
        var dto = new SendMessageDto
        {
            RecipientId = "u-02",
            Content = emojiContent
        };

        var envelope = ChatEnvelope.Create(PacketType.SendMessage, dto);

        var exception = Assert.ThrowsExactly<ProtocolException>(() => FrameWriter.BuildFrame(envelope));
        Assert.AreEqual(ErrorCode.PayloadTooLarge, exception.ErrorCode);
    }
}
