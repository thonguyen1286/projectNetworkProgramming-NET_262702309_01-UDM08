using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace UDM08.Tests;

[TestClass]
public class ProtocolBoundaryTests
{
    private static ChatEnvelope CreateExactSizeEnvelope(int targetUtf8ByteLength, string requestId)
    {
        var template = ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto
        {
            RecipientId = "u-02",
            Content = string.Empty
        }, requestId);

        int baseLength = template.ToUtf8Bytes().Length;
        int paddingLength = targetUtf8ByteLength - baseLength;

        var envelope = ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto
        {
            RecipientId = "u-02",
            Content = new string('a', paddingLength)
        }, requestId);
        envelope.TimestampUtc = template.TimestampUtc;

        return envelope;
    }

    [TestMethod]
    public async Task WriteAndReadFrameAsync_WithExact4000AsciiCharacters_ShouldRoundTripSuccessfully()
    {
        string content = new string('a', ProtocolConstants.MaxMessageLength);
        var envelope = ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto
        {
            RecipientId = "u-02",
            Content = content
        }, "req-4000-ascii");

        using var stream = new MemoryStream();
        await FrameWriter.WriteFrameAsync(stream, envelope);
        stream.Position = 0;

        ChatEnvelope? restored = await FrameReader.ReadFrameAsync(stream);
        SendMessageDto? restoredDto = restored?.GetPayload<SendMessageDto>();

        Assert.IsNotNull(restoredDto);
        Assert.AreEqual(ProtocolConstants.MaxMessageLength, restoredDto.Content.Length);
        Assert.AreEqual(content, restoredDto.Content);
    }

    [TestMethod]
    public async Task WriteAndReadFrameAsync_WithExact4000VietnameseCharacters_ShouldPreserveAllCharacters()
    {
        string content = new string('ă', ProtocolConstants.MaxMessageLength);
        var envelope = ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto
        {
            RecipientId = "u-02",
            Content = content
        }, "req-4000-vn");

        using var stream = new MemoryStream();
        await FrameWriter.WriteFrameAsync(stream, envelope);
        stream.Position = 0;

        ChatEnvelope? restored = await FrameReader.ReadFrameAsync(stream);
        SendMessageDto? restoredDto = restored?.GetPayload<SendMessageDto>();

        Assert.IsNotNull(restoredDto);
        Assert.AreEqual(ProtocolConstants.MaxMessageLength, restoredDto.Content.Length);
        Assert.AreEqual(content, restoredDto.Content);
    }

    [TestMethod]
    public async Task WriteAndReadFrameAsync_OverTcpNetworkStream_With4000UnicodeAndNewLineCharacters_ShouldRoundTrip()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var client = new TcpClient { NoDelay = true };
        Task connectTask = client.ConnectAsync(IPAddress.Loopback, port, cts.Token).AsTask();
        using TcpClient serverPeer = await listener.AcceptTcpClientAsync(cts.Token);
        await connectTask;

        string unit = "Chào bạn 😀\n";
        string repeated = string.Concat(Enumerable.Repeat(unit, ProtocolConstants.MaxMessageLength / unit.Length));
        string content = repeated + new string('ă', ProtocolConstants.MaxMessageLength - repeated.Length);
        Assert.AreEqual(ProtocolConstants.MaxMessageLength, content.Length);

        var envelope = ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto
        {
            RecipientId = "u-02",
            Content = content
        }, "req-4000-net");

        NetworkStream serverStream = serverPeer.GetStream();
        await FrameWriter.WriteFrameAsync(serverStream, envelope, cts.Token);
        serverPeer.Client.Shutdown(SocketShutdown.Send);

        ChatEnvelope? restored = await FrameReader.ReadFrameAsync(client.GetStream(), cts.Token);
        SendMessageDto? restoredDto = restored?.GetPayload<SendMessageDto>();

        Assert.IsNotNull(restoredDto);
        Assert.AreEqual(ProtocolConstants.MaxMessageLength, restoredDto.Content.Length);
        Assert.AreEqual(content, restoredDto.Content);
    }

    [TestMethod]
    public async Task WriteAndReadFrameAsync_With4001CharactersUnder64KiB_ShouldStillBeReadableForServerValidation()
    {
        string overLimitText = new string('b', ProtocolConstants.MaxMessageLength + 1);
        var envelope = ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto
        {
            RecipientId = "u-02",
            Content = overLimitText
        }, "req-4001");

        using var stream = new MemoryStream();
        await FrameWriter.WriteFrameAsync(stream, envelope);
        stream.Position = 0;

        ChatEnvelope? restored = await FrameReader.ReadFrameAsync(stream);
        SendMessageDto? restoredDto = restored?.GetPayload<SendMessageDto>();

        Assert.IsNotNull(restoredDto);
        Assert.AreEqual(ProtocolConstants.MaxMessageLength + 1, restoredDto.Content.Length);
    }

    [TestMethod]
    public async Task WriteAndReadFrameAsync_WithExact64KiBPayload_ShouldSucceedWithExactHeaderLength()
    {
        ChatEnvelope envelope = CreateExactSizeEnvelope(ProtocolConstants.MaxPayloadSizeBytes, "req-64k-exact");
        byte[] frame = FrameWriter.BuildFrame(envelope);

        int declaredLength = BinaryPrimitives.ReadInt32BigEndian(frame.AsSpan(0, ProtocolConstants.LengthPrefixSize));
        Assert.AreEqual(ProtocolConstants.MaxPayloadSizeBytes, declaredLength);
        Assert.HasCount(ProtocolConstants.LengthPrefixSize + ProtocolConstants.MaxPayloadSizeBytes, frame);

        using var stream = new MemoryStream(frame);
        ChatEnvelope? restored = await FrameReader.ReadFrameAsync(stream);

        Assert.IsNotNull(restored);
        Assert.AreEqual("req-64k-exact", restored.RequestId);
        Assert.AreEqual(envelope.GetPayload<SendMessageDto>()?.Content, restored.GetPayload<SendMessageDto>()?.Content);
    }

    [TestMethod]
    public async Task WriteFrameAsync_WhenPayloadIs64KiBPlus1Byte_ShouldThrowPayloadTooLargeAndWriteNothing()
    {
        ChatEnvelope envelope = CreateExactSizeEnvelope(ProtocolConstants.MaxPayloadSizeBytes + 1, "req-64k-plus-1");
        using var stream = new MemoryStream();

        var exception = await Assert.ThrowsExactlyAsync<ProtocolException>(
            () => FrameWriter.WriteFrameAsync(stream, envelope));

        Assert.AreEqual(ErrorCode.PayloadTooLarge, exception.ErrorCode);
        Assert.AreEqual(0, stream.Length);
    }

    [TestMethod]
    [DataRow(ProtocolConstants.MaxPayloadSizeBytes + 1)]
    [DataRow(1024 * 1024)]
    public async Task ReadFrameAsync_WhenHeaderDeclaresOver64KiB_ShouldThrowPayloadTooLarge(int declaredBytes)
    {
        byte[] header = new byte[ProtocolConstants.LengthPrefixSize];
        BinaryPrimitives.WriteInt32BigEndian(header, declaredBytes);

        using var stream = new MemoryStream(header);

        var exception = await Assert.ThrowsExactlyAsync<ProtocolException>(
            () => FrameReader.ReadFrameAsync(stream));

        Assert.AreEqual(ErrorCode.PayloadTooLarge, exception.ErrorCode);
    }

    [TestMethod]
    public async Task ReadFrameAsync_OverTcpNetworkStream_WhenHeaderExceeds64KiB_ShouldRejectBeforeReadingBody()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var client = new TcpClient { NoDelay = true };
        Task connectTask = client.ConnectAsync(IPAddress.Loopback, port, cts.Token).AsTask();
        using TcpClient serverPeer = await listener.AcceptTcpClientAsync(cts.Token);
        await connectTask;

        byte[] oversizedHeader = new byte[ProtocolConstants.LengthPrefixSize];
        BinaryPrimitives.WriteInt32BigEndian(oversizedHeader, ProtocolConstants.MaxPayloadSizeBytes + 1);

        NetworkStream serverStream = serverPeer.GetStream();
        await serverStream.WriteAsync(oversizedHeader, cts.Token);
        await serverStream.FlushAsync(cts.Token);

        var exception = await Assert.ThrowsExactlyAsync<ProtocolException>(
            () => FrameReader.ReadFrameAsync(client.GetStream(), cts.Token));

        Assert.AreEqual(ErrorCode.PayloadTooLarge, exception.ErrorCode);
    }

    [TestMethod]
    public void BuildFrame_WhenMultiByteVietnameseContentExceeds64KiB_ShouldThrowPayloadTooLarge()
    {
        string vietnameseText = new string('ắ', 25000);
        var envelope = ChatEnvelope.Create(PacketType.SendMessage, new SendMessageDto
        {
            RecipientId = "u-02",
            Content = vietnameseText
        }, "req-vn-over-64k");

        var exception = Assert.ThrowsExactly<ProtocolException>(() => FrameWriter.BuildFrame(envelope));
        Assert.AreEqual(ErrorCode.PayloadTooLarge, exception.ErrorCode);
    }
}
