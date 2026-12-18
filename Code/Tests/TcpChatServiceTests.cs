using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Nodes;
using UDM08.Client.Services;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace UDM08.Tests;

[TestClass]
public class TcpChatServiceTests
{
    private static TcpListener StartServer()
    {
        var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        return server;
    }

    private static int Port(TcpListener server) => ((IPEndPoint)server.LocalEndpoint).Port;

    [TestMethod]
    [DataRow(PacketType.MessageAccepted)]
    [DataRow(PacketType.Error)]
    public async Task Receive_DropsResponsesWithoutIdAndReadsNextFrame(PacketType type)
    {
        using var server = StartServer();
        await using var service = new TcpChatService();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var token = timeout.Token;
        var packets = new List<string>();
        var responses = new List<string>();
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.PacketReceived += p => packets.Add(p.RequestId);
        service.ResponseReceived += p =>
        {
            responses.Add(p.RequestId);
            if (p.RequestId == "valid") done.TrySetResult();
        };
        await service.ConnectAsync("127.0.0.1", Port(server), token);
        using var peer = await server.AcceptTcpClientAsync(token);
        var stream = peer.GetStream();
        var valid = ChatEnvelope.CreateEmpty(type, "valid");
        var json = JsonNode.Parse(valid.ToJson())!.AsObject();
        Assert.IsTrue(json.Remove("requestId"));
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(json);
        byte[] header = new byte[ProtocolConstants.LengthPrefixSize];
        BinaryPrimitives.WriteInt32BigEndian(header, bytes.Length);
        await stream.WriteAsync(header, token);
        await stream.WriteAsync(bytes, token);
        await FrameWriter.WriteFrameAsync(stream, new ChatEnvelope { Type = type, RequestId = "  " }, token);
        await FrameWriter.WriteFrameAsync(stream, valid, token);
        await done.Task.WaitAsync(token);

        CollectionAssert.AreEqual(new[] { "valid" }, packets);
        CollectionAssert.AreEqual(new[] { "valid" }, responses);
        Assert.IsTrue(service.IsConnected);
    }

    [TestMethod]
    public async Task Receive_FailingSubscribersDoNotInterruptOtherHandlersOrNextFrame()
    {
        using var server = StartServer();
        await using var service = new TcpChatService();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var token = timeout.Token;
        var messages = new List<string>();
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.PacketReceived += _ => throw new IOException("Lỗi xử lý gói tin");
        service.MessageReceived += _ => throw new InvalidOperationException("Lỗi cập nhật giao diện");
        service.MessageReceived += packet =>
        {
            messages.Add(packet.RequestId);
            if (packet.RequestId == "second") done.TrySetResult();
        };
        service.ConnectionLost += error => done.TrySetException(error);
        await service.ConnectAsync("127.0.0.1", Port(server), token);
        using var peer = await server.AcceptTcpClientAsync(token);
        foreach (var id in new[] { "first", "second" })
            await FrameWriter.WriteFrameAsync(peer.GetStream(), ChatEnvelope.CreateEmpty(PacketType.MessageReceived, id), token);

        await done.Task.WaitAsync(token);
        CollectionAssert.AreEqual(new[] { "first", "second" }, messages);
        Assert.IsTrue(service.IsConnected);
    }

    [TestMethod]
    public async Task Send_OversizedPacketDoesNotWriteOrCloseConnection()
    {
        using var server = StartServer();
        await using var service = new TcpChatService();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var token = timeout.Token;
        await service.ConnectAsync("127.0.0.1", Port(server), token);
        using var peer = await server.AcceptTcpClientAsync(token);
        var oversized = ChatEnvelope.Create(PacketType.SendMessage, new string('a', ProtocolConstants.MaxPayloadSizeBytes));
        var error = await Assert.ThrowsExactlyAsync<ProtocolException>(() => service.SendAsync(oversized, token));
        Assert.AreEqual(ErrorCode.PayloadTooLarge, error.ErrorCode);

        var ping = ChatEnvelope.CreateEmpty(PacketType.Ping);
        await service.SendAsync(ping, token);
        var expected = FrameWriter.BuildFrame(ping);
        byte[] actual = new byte[expected.Length];
        await peer.GetStream().ReadExactlyAsync(actual, token);
        CollectionAssert.AreEqual(expected, actual);
        Assert.IsTrue(service.IsConnected);
    }

    [TestMethod]
    public async Task Receive_DispatchesPacketsInOrderAndPreservesRequestIds()
    {
        using var server = StartServer();
        await using var service = new TcpChatService();
        var events = new List<string>();
        var lost = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.SessionPacketReceived += p => events.Add("session-" + p.RequestId);
        service.UserListChanged += p => events.Add("users-" + p.RequestId);
        service.MessageReceived += p => events.Add("message-" + p.RequestId);
        service.ResponseReceived += p => events.Add("response-" + p.RequestId);
        service.TypingReceived += p => events.Add("typing-" + p.RequestId);
        service.ConnectionLost += _ => lost.TrySetResult();
        await service.ConnectAsync("127.0.0.1", Port(server));
        using var peer = await server.AcceptTcpClientAsync();
        PacketType[] types = [PacketType.Welcome, PacketType.UserListChanged, PacketType.MessageReceived,
            PacketType.MessageAccepted, PacketType.Error, PacketType.TypingIndicator, PacketType.Ping];
        for (int i = 0; i < types.Length; i++)
        {
            var packet = ChatEnvelope.CreateEmpty(types[i], i.ToString());
            await FrameWriter.WriteFrameAsync(peer.GetStream(), packet);
        }
        peer.Client.Shutdown(SocketShutdown.Send);
        await lost.Task.WaitAsync(TimeSpan.FromSeconds(3));
        CollectionAssert.AreEqual(new[] { "session-0", "users-1", "message-2", "response-3",
            "response-4", "typing-5", "session-6" }, events);
    }

    [TestMethod]
    public async Task Send_WritesLengthAndUtf8Payload()
    {
        using var server = StartServer();
        await using var service = new TcpChatService();
        await service.ConnectAsync("127.0.0.1", Port(server));
        using var peer = await server.AcceptTcpClientAsync();
        var packet = ChatEnvelope.Create(PacketType.SendMessage, "Xin chào 👋");
        await service.SendAsync(packet);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        byte[] header = new byte[4];
        await peer.GetStream().ReadExactlyAsync(header, timeout.Token);
        byte[] data = packet.ToUtf8Bytes();
        Assert.AreEqual(data.Length, BinaryPrimitives.ReadInt32BigEndian(header));
        byte[] received = new byte[data.Length];
        await peer.GetStream().ReadExactlyAsync(received, timeout.Token);
        CollectionAssert.AreEqual(data, received);
    }

    [TestMethod]
    public async Task Receive_HandlesSplitHeaderAndConsecutiveFrames()
    {
        using var server = StartServer();
        await using var service = new TcpChatService();
        var ids = new List<string>();
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.PacketReceived += packet =>
        {
            ids.Add(packet.RequestId);
            if (ids.Count == 2) done.TrySetResult();
        };
        await service.ConnectAsync("127.0.0.1", Port(server));
        using var peer = await server.AcceptTcpClientAsync();
        var stream = peer.GetStream();
        var first = FrameWriter.BuildFrame(ChatEnvelope.CreateEmpty(PacketType.Welcome, "a"));
        var second = FrameWriter.BuildFrame(ChatEnvelope.CreateEmpty(PacketType.UserListChanged, "b"));
        await stream.WriteAsync(first.AsMemory(0, 2));
        await stream.WriteAsync(first.AsMemory(2, 6));
        await stream.WriteAsync(first[8..].Concat(second).ToArray());
        await done.Task.WaitAsync(TimeSpan.FromSeconds(3));
        CollectionAssert.AreEqual(new[] { "a", "b" }, ids);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    [DataRow(ProtocolConstants.MaxPayloadSizeBytes + 1)]
    [DataRow(1)]
    [DataRow(20)]
    public async Task Receive_ClosesOnBadLengthJsonOrTruncatedFrame(int length)
    {
        using var server = StartServer();
        await using var service = new TcpChatService();
        var lost = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        service.ConnectionLost += error => lost.TrySetResult(error);
        await service.ConnectAsync("127.0.0.1", Port(server));
        using var peer = await server.AcceptTcpClientAsync();
        var bytes = new byte[5];
        BinaryPrimitives.WriteInt32BigEndian(bytes, length);
        bytes[4] = (byte)'{';
        await peer.GetStream().WriteAsync(bytes);
        peer.Client.Shutdown(SocketShutdown.Send);
        var error = await lost.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.IsFalse(service.IsConnected);
        if (length == 20) Assert.IsInstanceOfType<EndOfStreamException>(error);
        else if (length == 1) Assert.IsInstanceOfType<System.Text.Json.JsonException>(error);
        else
        {
            Assert.IsInstanceOfType<ProtocolException>(error);
            Assert.AreEqual(length <= 0 ? ErrorCode.InvalidFrame : ErrorCode.PayloadTooLarge,
                ((ProtocolException)error).ErrorCode);
        }
    }

    [TestMethod]
    public async Task Disconnect_AllowsReconnect()
    {
        using var server = StartServer();
        await using var service = new TcpChatService();
        for (int i = 0; i < 2; i++)
        {
            await service.ConnectAsync("127.0.0.1", Port(server));
            using var peer = await server.AcceptTcpClientAsync();
            Assert.IsTrue(service.IsConnected);
            await service.DisconnectAsync();
            Assert.IsFalse(service.IsConnected);
            Assert.AreEqual(0, await peer.GetStream().ReadAsync(new byte[1]).AsTask()
                .WaitAsync(TimeSpan.FromSeconds(3)));
        }
    }

    [TestMethod]
    public async Task Connect_Cancelled_DoesNotKeepSession()
    {
        using var server = StartServer();
        await using var service = new TcpChatService();
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            service.ConnectAsync("127.0.0.1", Port(server), new CancellationToken(true)));
        Assert.IsFalse(service.IsConnected);
        await service.ConnectAsync("127.0.0.1", Port(server));
        Assert.IsTrue(service.IsConnected);
    }
}
