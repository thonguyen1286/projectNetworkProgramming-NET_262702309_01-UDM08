using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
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

    [TestMethod]
    [DataRow("A á à ạ ả ã Ă ắ ằ ặ ẳ ẵ Â ấ ầ ậ ẩ ẫ Đ đ Ê ế ề ệ ể ễ Ô ố ồ ộ ổ ỗ Ơ ớ ờ ợ ở ỡ Ư ứ ừ ự ử ữ Y ý ỳ ỵ ỷ ỹ")]
    [DataRow("Dòng 1: Chào buổi sáng\nDòng 2: Hôm nay học lập trình mạng\n\nDòng 4: Kết thúc")]
    [DataRow("Windows CRLF:\r\nDòng thứ hai\r\nDòng thứ ba có dấu: ă â đ ê ô ơ ư")]
    [DataRow("Emoji đơn và ghép: 😀 😂 😍 🥰 😎 😭 😡 👍🏽 ❤️ 🎉 🚀 🔥 🇻🇳 👨‍👩‍👧‍👦")]
    public async Task WriteAndReadFrameAsync_WithVietnameseNewLinesAndEmoji_ShouldRoundTripExactly(string content)
    {
        var dto = new SendMessageDto
        {
            RecipientId = "u-02",
            Content = content,
            ReplyToMessageId = "msg-vn-1"
        };

        var envelope = ChatEnvelope.Create(PacketType.SendMessage, dto, "req-roundtrip-vn");
        using var stream = new MemoryStream();

        await FrameWriter.WriteFrameAsync(stream, envelope);
        stream.Position = 0;

        ChatEnvelope? restored = await FrameReader.ReadFrameAsync(stream);
        SendMessageDto? restoredDto = restored?.GetPayload<SendMessageDto>();

        Assert.IsNotNull(restored);
        Assert.AreEqual(PacketType.SendMessage, restored.Type);
        Assert.AreEqual("req-roundtrip-vn", restored.RequestId);
        Assert.IsNotNull(restoredDto);
        Assert.AreEqual(content, restoredDto.Content);
        Assert.AreEqual("msg-vn-1", restoredDto.ReplyToMessageId);
        Assert.DoesNotContain('\uFFFD', restoredDto.Content);
    }

    [TestMethod]
    public async Task ReadFrameAsync_OverTcpNetworkStream_WhenMultiByteVietnameseAndEmojiSplitAcrossChunks_ShouldPreserveAllCharacters()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var client = new TcpClient { NoDelay = true };
        Task connectTask = client.ConnectAsync(IPAddress.Loopback, port, cts.Token).AsTask();
        using TcpClient serverPeer = await listener.AcceptTcpClientAsync(cts.Token);
        serverPeer.NoDelay = true;
        await connectTask;

        string messageText = "Xin chào Việt Nam 🇻🇳\r\nKiểm thử cắt giữa ký tự đa byte: ă â đ ê ô ơ ư\nGia đình: 👨‍👩‍👧‍👦 🚀✨";
        var envelope = ChatEnvelope.Create(PacketType.MessageReceived, new MessageDto
        {
            MessageId = "msg-unicode-net",
            SenderId = "u-01",
            SenderName = "Nguyễn Minh Quân",
            SenderAvatarId = "avatar_01",
            RecipientId = "u-02",
            Content = messageText,
            SentAtUtc = new DateTimeOffset(2027, 1, 2, 13, 0, 0, TimeSpan.Zero),
            ReplyTo = new ReplyPreviewDto
            {
                MessageId = "msg-00",
                SenderId = "u-02",
                SenderName = "Lê Thị Hồng Ánh",
                Content = "Nhớ kiểm tra xuống dòng & emoji nhé ❤️"
            }
        }, "req-net-unicode");

        byte[] frameBytes = FrameWriter.BuildFrame(envelope);
        NetworkStream serverStream = serverPeer.GetStream();

        Task sendTask = Task.Run(async () =>
        {
            for (int offset = 0; offset < frameBytes.Length; offset += 2)
            {
                int count = Math.Min(2, frameBytes.Length - offset);
                await serverStream.WriteAsync(frameBytes.AsMemory(offset, count), cts.Token);
                await serverStream.FlushAsync(cts.Token);
            }

            serverPeer.Client.Shutdown(SocketShutdown.Send);
        }, cts.Token);

        ChatEnvelope? restored = await FrameReader.ReadFrameAsync(client.GetStream(), cts.Token);
        await sendTask;

        MessageDto? restoredMessage = restored?.GetPayload<MessageDto>();
        Assert.IsNotNull(restoredMessage);
        Assert.AreEqual("Nguyễn Minh Quân", restoredMessage.SenderName);
        Assert.AreEqual(messageText, restoredMessage.Content);
        Assert.IsNotNull(restoredMessage.ReplyTo);
        Assert.AreEqual("Lê Thị Hồng Ánh", restoredMessage.ReplyTo.SenderName);
        Assert.AreEqual("Nhớ kiểm tra xuống dòng & emoji nhé ❤️", restoredMessage.ReplyTo.Content);
    }

    [TestMethod]
    public async Task WriteAndReadFrameAsync_WithMaxUnicodeDisplayNameAndEmojiContent_ShouldPreserveFullText()
    {
        string displayName = "Nguyễn Thị Hoàng Bảo Ngọc Ánh Vy";
        Assert.AreEqual(ProtocolConstants.MaxDisplayNameLength, displayName.Length);

        var hello = ChatEnvelope.Create(PacketType.Hello, new HelloDto
        {
            DisplayName = displayName,
            AvatarId = "avatar_02"
        }, "req-hello-unicode");

        using var stream = new MemoryStream();
        await FrameWriter.WriteFrameAsync(stream, hello);
        stream.Position = 0;

        ChatEnvelope? restored = await FrameReader.ReadFrameAsync(stream);
        HelloDto? restoredHello = restored?.GetPayload<HelloDto>();

        Assert.IsNotNull(restoredHello);
        Assert.AreEqual(displayName, restoredHello.DisplayName);
        Assert.AreEqual("avatar_02", restoredHello.AvatarId);
    }
}
