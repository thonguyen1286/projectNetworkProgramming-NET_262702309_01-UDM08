using Microsoft.VisualStudio.TestTools.UnitTesting;
using Server.Chat;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;

namespace UDM08.Tests;

[TestClass]
public class MessageRouterTests {

    // class gia lap ISessionSender de test khong can mo ket noi TCP that
    private sealed class FakeSessionSender : ISessionSender {

        private readonly HashSet<string> _onlineUsers = new();

        public List<(string UserId, ChatEnvelope Envelope)> SentPackets { get; } = new();

        public void SetOnline(string userId) {

            _onlineUsers.Add(userId);

        }

        public bool IsOnline(string userId) {

            return _onlineUsers.Contains(userId);

        }

        public Task SendAsync(string userId, ChatEnvelope envelope, CancellationToken cancellationToken = default) {

            SentPackets.Add((userId, envelope));
            return Task.CompletedTask;

        }

    }

    [TestMethod]
    public async Task RouteSendMessageAsync_WhenRecipientOnline_SavesAndSendsReceivedAndAccepted() {

        InMemoryMessageStore store = new InMemoryMessageStore();
        FakeSessionSender senderMock = new FakeSessionSender();
        senderMock.SetOnline("u1");
        senderMock.SetOnline("u2");

        MessageRouter router = new MessageRouter(store, senderMock);

        UserDto sender = new UserDto {
            UserId = "u1",
            DisplayName = "An",
            AvatarId = "avt-1"
        };

        SendMessageDto request = new SendMessageDto {
            RecipientId = "u2",
            Content = "Xin chao!"
        };

        MessageDto result = await router.RouteSendMessageAsync(sender, request, "req-01");

        // kiem tra da luu vao RAM
        MessageDto? saved = store.GetById(result.MessageId);
        Assert.IsNotNull(saved);
        Assert.AreEqual("Xin chao!", saved.Content);

        // phai gui du 2 goi: MessageReceived cho u2 va MessageAccepted cho u1
        Assert.HasCount(2, senderMock.SentPackets);

        Assert.AreEqual("u2", senderMock.SentPackets[0].UserId);
        Assert.AreEqual(PacketType.MessageReceived, senderMock.SentPackets[0].Envelope.Type);
        Assert.AreEqual("req-01", senderMock.SentPackets[0].Envelope.RequestId);

        Assert.AreEqual("u1", senderMock.SentPackets[1].UserId);
        Assert.AreEqual(PacketType.MessageAccepted, senderMock.SentPackets[1].Envelope.Type);
        Assert.AreEqual("req-01", senderMock.SentPackets[1].Envelope.RequestId);

        MessageAcceptedDto? ack = senderMock.SentPackets[1].Envelope.GetPayload<MessageAcceptedDto>();
        Assert.IsNotNull(ack);
        Assert.AreEqual(result.MessageId, ack.MessageId);
        Assert.AreEqual("u2", ack.RecipientId);

    }

    [TestMethod]
    public async Task RouteSendMessageAsync_WhenRecipientOffline_StillSavesAndSendsAcceptedToSender() {

        InMemoryMessageStore store = new InMemoryMessageStore();
        FakeSessionSender senderMock = new FakeSessionSender();
        senderMock.SetOnline("u1");

        MessageRouter router = new MessageRouter(store, senderMock);

        UserDto sender = new UserDto {
            UserId = "u1",
            DisplayName = "An",
            AvatarId = "avt-1"
        };

        SendMessageDto request = new SendMessageDto {
            RecipientId = "u2",
            Content = "Ban co do khong?"
        };

        MessageDto result = await router.RouteSendMessageAsync(sender, request, "req-02");

        Assert.IsNotNull(store.GetById(result.MessageId));

        // u2 offline nen chi gui 1 goi MessageAccepted ve cho u1
        Assert.HasCount(1, senderMock.SentPackets);
        Assert.AreEqual("u1", senderMock.SentPackets[0].UserId);
        Assert.AreEqual(PacketType.MessageAccepted, senderMock.SentPackets[0].Envelope.Type);
        Assert.AreEqual("req-02", senderMock.SentPackets[0].Envelope.RequestId);

    }

    [TestMethod]
    public async Task RouteSendMessageAsync_UsesServerSenderInfo() {

        InMemoryMessageStore store = new InMemoryMessageStore();
        FakeSessionSender senderMock = new FakeSessionSender();
        senderMock.SetOnline("u1");
        senderMock.SetOnline("u2");

        MessageRouter router = new MessageRouter(store, senderMock);

        UserDto sender = new UserDto {
            UserId = "u1",
            DisplayName = "Minh",
            AvatarId = "avt-9"
        };

        SendMessageDto request = new SendMessageDto {
            RecipientId = "u2",
            Content = "Test thong tin nguoi gui"
        };

        MessageDto result = await router.RouteSendMessageAsync(sender, request, "req-03");

        Assert.AreEqual("u1", result.SenderId);
        Assert.AreEqual("Minh", result.SenderName);
        Assert.AreEqual("avt-9", result.SenderAvatarId);

    }

    [TestMethod]
    public async Task RouteSendMessageAsync_GeneratesUniqueMessageIds() {

        InMemoryMessageStore store = new InMemoryMessageStore();
        FakeSessionSender senderMock = new FakeSessionSender();
        senderMock.SetOnline("u1");
        senderMock.SetOnline("u2");

        MessageRouter router = new MessageRouter(store, senderMock);

        UserDto sender = new UserDto {
            UserId = "u1",
            DisplayName = "An",
            AvatarId = "avt-1"
        };

        SendMessageDto request1 = new SendMessageDto {
            RecipientId = "u2",
            Content = "Tin nhan 1"
        };

        SendMessageDto request2 = new SendMessageDto {
            RecipientId = "u2",
            Content = "Tin nhan 2"
        };

        MessageDto first = await router.RouteSendMessageAsync(sender, request1, "req-id-1");
        MessageDto second = await router.RouteSendMessageAsync(sender, request2, "req-id-2");

        Assert.IsTrue(first.MessageId.StartsWith("msg-", StringComparison.Ordinal));
        Assert.IsTrue(second.MessageId.StartsWith("msg-", StringComparison.Ordinal));
        Assert.AreNotEqual(first.MessageId, second.MessageId);

    }

    [TestMethod]
    public async Task RouteSendMessageAsync_AssignsServerUtcTimestampMatchingAcceptedAck() {

        InMemoryMessageStore store = new InMemoryMessageStore();
        FakeSessionSender senderMock = new FakeSessionSender();
        senderMock.SetOnline("u1");
        senderMock.SetOnline("u2");

        MessageRouter router = new MessageRouter(store, senderMock);

        UserDto sender = new UserDto {
            UserId = "u1",
            DisplayName = "An",
            AvatarId = "avt-1"
        };

        SendMessageDto request = new SendMessageDto {
            RecipientId = "u2",
            Content = "Kiem tra gio UTC"
        };

        DateTimeOffset beforeUtc = DateTimeOffset.UtcNow;
        MessageDto result = await router.RouteSendMessageAsync(sender, request, "req-utc");
        DateTimeOffset afterUtc = DateTimeOffset.UtcNow;

        Assert.AreEqual(TimeSpan.Zero, result.SentAtUtc.Offset);
        Assert.IsTrue(result.SentAtUtc >= beforeUtc && result.SentAtUtc <= afterUtc);

        MessageAcceptedDto? ack = senderMock.SentPackets[1].Envelope.GetPayload<MessageAcceptedDto>();
        Assert.IsNotNull(ack);
        Assert.AreEqual(result.MessageId, ack.MessageId);
        Assert.AreEqual(result.SentAtUtc, ack.SentAtUtc);

    }

}
