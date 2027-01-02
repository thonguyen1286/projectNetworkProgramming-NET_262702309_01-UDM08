using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace UDM08.Tests;

[TestClass]
public class ProtocolInvalidDataTests
{
    private static byte[] BuildRawFrame(byte[] payloadBytes)
    {
        byte[] frame = new byte[ProtocolConstants.LengthPrefixSize + payloadBytes.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(0, ProtocolConstants.LengthPrefixSize), payloadBytes.Length);
        Buffer.BlockCopy(payloadBytes, 0, frame, ProtocolConstants.LengthPrefixSize, payloadBytes.Length);
        return frame;
    }

    private static byte[] BuildHeaderOnly(int declaredLength)
    {
        byte[] header = new byte[ProtocolConstants.LengthPrefixSize];
        BinaryPrimitives.WriteInt32BigEndian(header, declaredLength);
        return header;
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    [DataRow(int.MinValue)]
    public async Task ReadFrameAsync_WithZeroOrNegativePayloadLength_ShouldThrowInvalidFrame(int length)
    {
        using var stream = new MemoryStream(BuildHeaderOnly(length));

        var exception = await Assert.ThrowsExactlyAsync<ProtocolException>(
            () => FrameReader.ReadFrameAsync(stream));

        Assert.AreEqual(ErrorCode.InvalidFrame, exception.ErrorCode);
    }

    [TestMethod]
    public async Task ReadFrameAsync_WithNullJsonPayload_ShouldThrowInvalidFrame()
    {
        byte[] frame = BuildRawFrame("null"u8.ToArray());
        using var stream = new MemoryStream(frame);

        var exception = await Assert.ThrowsExactlyAsync<ProtocolException>(
            () => FrameReader.ReadFrameAsync(stream));

        Assert.AreEqual(ErrorCode.InvalidFrame, exception.ErrorCode);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public async Task ReadFrameAsync_WhenInnerPayloadJsonIsEmpty_ShouldReturnNullDtoFromGetPayload(string? emptyPayloadJson)
    {
        var envelope = new ChatEnvelope
        {
            Type = PacketType.SendMessage,
            RequestId = "req-empty-inner",
            PayloadJson = emptyPayloadJson
        };

        byte[] frame = FrameWriter.BuildFrame(envelope);
        using var stream = new MemoryStream(frame);

        ChatEnvelope? restored = await FrameReader.ReadFrameAsync(stream);

        Assert.IsNotNull(restored);
        Assert.AreEqual(PacketType.SendMessage, restored.Type);
        Assert.IsNull(restored.GetPayload<SendMessageDto>());
    }

    [TestMethod]
    [DataRow("{ invalid json")]
    [DataRow("plain text not json")]
    [DataRow("{\"type\":20,\"requestId\":\"cut\"")]
    [DataRow("[1, 2, 3]")]
    [DataRow("{\"type\":\"not-a-number\",\"requestId\":\"req-1\"}")]
    [DataRow("{\"type\":20,\"timestampUtc\":\"not-a-date\"}")]
    public async Task ReadFrameAsync_WithInvalidJsonPayload_ShouldThrowInvalidJson(string badJson)
    {
        byte[] frame = BuildRawFrame(Encoding.UTF8.GetBytes(badJson));
        using var stream = new MemoryStream(frame);

        var exception = await Assert.ThrowsExactlyAsync<ProtocolException>(
            () => FrameReader.ReadFrameAsync(stream));

        Assert.AreEqual(ErrorCode.InvalidJson, exception.ErrorCode);
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenInnerPayloadJsonIsMalformed_GetPayloadShouldThrowJsonException()
    {
        var envelope = new ChatEnvelope
        {
            Type = PacketType.SendMessage,
            RequestId = "req-bad-inner",
            PayloadJson = "{ broken inner json"
        };

        byte[] frame = FrameWriter.BuildFrame(envelope);
        using var stream = new MemoryStream(frame);

        ChatEnvelope? restored = await FrameReader.ReadFrameAsync(stream);

        Assert.IsNotNull(restored);
        Assert.ThrowsExactly<JsonException>(() => restored.GetPayload<SendMessageDto>());
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-5)]
    [DataRow(50)]
    [DataRow(999)]
    public async Task ReadFrameAsync_WithUnknownPacketType_ShouldThrowUnsupportedMessageType(int unknownType)
    {
        string json = $"{{\"type\":{unknownType},\"requestId\":\"req-unknown\"}}";
        byte[] frame = BuildRawFrame(Encoding.UTF8.GetBytes(json));
        using var stream = new MemoryStream(frame);

        var exception = await Assert.ThrowsExactlyAsync<ProtocolException>(
            () => FrameReader.ReadFrameAsync(stream));

        Assert.AreEqual(ErrorCode.UnsupportedMessageType, exception.ErrorCode);
    }

    [TestMethod]
    public async Task ReadFrameAsync_WhenTypeFieldIsMissing_ShouldThrowUnsupportedMessageType()
    {
        byte[] frame = BuildRawFrame("{\"requestId\":\"req-no-type\",\"payloadJson\":null}"u8.ToArray());
        using var stream = new MemoryStream(frame);

        var exception = await Assert.ThrowsExactlyAsync<ProtocolException>(
            () => FrameReader.ReadFrameAsync(stream));

        Assert.AreEqual(ErrorCode.UnsupportedMessageType, exception.ErrorCode);
    }

    [TestMethod]
    public async Task ReadFrameAsync_OverTcpNetworkStream_WithBadJsonAndUnknownType_ShouldThrowExpectedProtocolErrors()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var client = new TcpClient();
        Task connectTask = client.ConnectAsync(IPAddress.Loopback, port, cts.Token).AsTask();
        using TcpClient serverPeer = await listener.AcceptTcpClientAsync(cts.Token);
        await connectTask;

        byte[] badJsonFrame = BuildRawFrame("{ bad json"u8.ToArray());
        byte[] unknownTypeFrame = BuildRawFrame("{\"type\":777,\"requestId\":\"net-unknown\"}"u8.ToArray());

        NetworkStream serverStream = serverPeer.GetStream();
        await serverStream.WriteAsync(badJsonFrame, cts.Token);
        await serverStream.WriteAsync(unknownTypeFrame, cts.Token);
        await serverStream.FlushAsync(cts.Token);
        serverPeer.Client.Shutdown(SocketShutdown.Send);

        NetworkStream clientStream = client.GetStream();

        var jsonError = await Assert.ThrowsExactlyAsync<ProtocolException>(
            () => FrameReader.ReadFrameAsync(clientStream, cts.Token));
        Assert.AreEqual(ErrorCode.InvalidJson, jsonError.ErrorCode);

        var typeError = await Assert.ThrowsExactlyAsync<ProtocolException>(
            () => FrameReader.ReadFrameAsync(clientStream, cts.Token));
        Assert.AreEqual(ErrorCode.UnsupportedMessageType, typeError.ErrorCode);
    }
}
