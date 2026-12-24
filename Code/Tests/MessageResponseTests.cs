using System.Net;
using System.Net.Sockets;
using UDM08.Client.Services;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace UDM08.Tests;

[TestClass]
public sealed class MessageResponseTests
{
    private static async Task<TcpClient> ConnectAsync(TcpChatService service, CancellationToken token)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        await service.ConnectAsync("127.0.0.1", ((IPEndPoint)listener.LocalEndpoint).Port, token);
        return await listener.AcceptTcpClientAsync(token);
    }

    private static async Task<ChatEnvelope> ReadMessageAsync(NetworkStream stream, CancellationToken token)
    {
        var packet = await ClientFrameReader.ReadAsync(stream).WaitAsync(token);
        Assert.IsNotNull(packet);
        Assert.AreEqual(PacketType.SendMessage, packet.Type);
        Assert.IsFalse(string.IsNullOrWhiteSpace(packet.RequestId));
        return packet;
    }

    private static SendMessageDto Message(string content) => new() { RecipientId = "u2", Content = content };

    [TestMethod]
    public async Task SendMessage_MatchesReversedResponsesAndIgnoresUnrelatedPackets()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var token = timeout.Token;
        await using var service = new TcpChatService();
        using var peer = await ConnectAsync(service, token);
        var stream = peer.GetStream();
        var first = service.SendMessageAsync(Message("Một"), token);
        var a = await ReadMessageAsync(stream, token);
        var second = service.SendMessageAsync(Message("Hai"), token);
        var b = await ReadMessageAsync(stream, token);
        Assert.AreNotEqual(a.RequestId, b.RequestId);
        Assert.AreEqual("Một", a.GetPayload<SendMessageDto>()?.Content);
        Assert.AreEqual("Hai", b.GetPayload<SendMessageDto>()?.Content);

        await FrameWriter.WriteFrameAsync(stream, ChatEnvelope.CreateEmpty(PacketType.MessageReceived, a.RequestId), token);
        await FrameWriter.WriteFrameAsync(stream, ChatEnvelope.CreateEmpty(PacketType.MessageAccepted, "unknown"), token);
        var error = ErrorDto.Create(ErrorCode.RecipientOffline, b.RequestId);
        await FrameWriter.WriteFrameAsync(stream, ChatEnvelope.Create(PacketType.Error, error, b.RequestId), token);
        var rejected = await second.WaitAsync(token);
        Assert.AreEqual(b.RequestId, rejected.RequestId);
        Assert.AreEqual(MessageSendStatus.Error, rejected.Status);
        Assert.AreEqual(ErrorCode.RecipientOffline, rejected.Response.GetPayload<ErrorDto>()?.ErrorCode);
        Assert.IsFalse(first.IsCompleted);

        var ack = new MessageAcceptedDto { MessageId = "m1", RecipientId = "u2", SentAtUtc = DateTimeOffset.UtcNow };
        await FrameWriter.WriteFrameAsync(stream, ChatEnvelope.Create(PacketType.MessageAccepted, ack, a.RequestId), token);
        var accepted = await first.WaitAsync(token);
        Assert.AreEqual(a.RequestId, accepted.RequestId);
        Assert.AreEqual(MessageSendStatus.Accepted, accepted.Status);
        Assert.AreEqual("m1", accepted.Response.GetPayload<MessageAcceptedDto>()?.MessageId);
    }

    [TestMethod]
    public async Task SendMessage_DisconnectReleasesAllWaitersAndAllowsReconnect()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var token = timeout.Token;
        await using var service = new TcpChatService();
        using var peer = await ConnectAsync(service, token);
        var first = service.SendMessageAsync(Message("A"), token);
        var old = await ReadMessageAsync(peer.GetStream(), token);
        var second = service.SendMessageAsync(Message("B"), token);
        await ReadMessageAsync(peer.GetStream(), token);
        peer.Close();
        await Assert.ThrowsAsync<IOException>(() => first.WaitAsync(token));
        await Assert.ThrowsAsync<IOException>(() => second.WaitAsync(token));

        using var next = await ConnectAsync(service, token);
        var send = service.SendMessageAsync(Message("C"), token);
        var current = await ReadMessageAsync(next.GetStream(), token);
        await FrameWriter.WriteFrameAsync(next.GetStream(), ChatEnvelope.CreateEmpty(PacketType.Error, old.RequestId), token);
        await FrameWriter.WriteFrameAsync(next.GetStream(), ChatEnvelope.CreateEmpty(PacketType.MessageAccepted, current.RequestId), token);
        Assert.AreEqual(MessageSendStatus.Accepted, (await send.WaitAsync(token)).Status);
    }
}
