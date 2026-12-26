using Microsoft.VisualStudio.TestTools.UnitTesting;
using Server.Chat;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace UDM08.Tests;

[TestClass]
public class MessageRouterTests {

    // giả lập ISessionSender để test routing không cần mở kết nối TCP thật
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
        UserDto sender = new UserDto { UserId = "u1", DisplayName = "An", AvatarId = "avt-1" };
        SendMessageDto request = new SendMessageDto { RecipientId = "u2", Content = "Xin chao!" };

        MessageDto? result = await router.RouteSendMessageAsync(sender, request, "req-01");
        Assert.IsNotNull(result);

        MessageDto? saved = store.GetById(result.MessageId);
        Assert.IsNotNull(saved);
        Assert.AreEqual("Xin chao!", saved.Content);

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
    public async Task RouteSendMessageAsync_WhenRecipientOffline_ReturnsRecipientOfflineError() {

        InMemoryMessageStore store = new InMemoryMessageStore();
        FakeSessionSender senderMock = new FakeSessionSender();
        senderMock.SetOnline("u1");

        MessageRouter router = new MessageRouter(store, senderMock);
        UserDto sender = new UserDto { UserId = "u1", DisplayName = "An", AvatarId = "avt-1" };
        SendMessageDto request = new SendMessageDto { RecipientId = "u2", Content = "Ban co do khong?" };

        MessageDto? result = await router.RouteSendMessageAsync(sender, request, "req-02");

        Assert.IsNull(result);
        Assert.HasCount(0, store.GetConversationMessage("u1", "u2"));
        Assert.HasCount(1, senderMock.SentPackets);
        Assert.AreEqual("u1", senderMock.SentPackets[0].UserId);
        Assert.AreEqual(PacketType.Error, senderMock.SentPackets[0].Envelope.Type);
        Assert.AreEqual("req-02", senderMock.SentPackets[0].Envelope.RequestId);

        ErrorDto? error = senderMock.SentPackets[0].Envelope.GetPayload<ErrorDto>();
        Assert.IsNotNull(error);
        Assert.AreEqual(ErrorCode.RecipientOffline, error.ErrorCode);

    }

    [TestMethod]
    public async Task RouteSendMessageAsync_WhenRecipientEmpty_ReturnsMissingRequiredFieldError() {

        InMemoryMessageStore store = new InMemoryMessageStore();
        FakeSessionSender senderMock = new FakeSessionSender();
        senderMock.SetOnline("u1");

        MessageRouter router = new MessageRouter(store, senderMock);
        UserDto sender = new UserDto { UserId = "u1", DisplayName = "An", AvatarId = "avt-1" };
        SendMessageDto request = new SendMessageDto { RecipientId = "   ", Content = "Xin chao!" };

        MessageDto? result = await router.RouteSendMessageAsync(sender, request, "req-no-recipient");

        Assert.IsNull(result);
        Assert.HasCount(1, senderMock.SentPackets);
        Assert.AreEqual(PacketType.Error, senderMock.SentPackets[0].Envelope.Type);

        ErrorDto? error = senderMock.SentPackets[0].Envelope.GetPayload<ErrorDto>();
        Assert.IsNotNull(error);
        Assert.AreEqual(ErrorCode.MissingRequiredField, error.ErrorCode);
        Assert.AreEqual("req-no-recipient", error.RequestId);

    }

    [TestMethod]
    public async Task RouteSendMessageAsync_WhenSendingToSelf_ReturnsCannotMessageSelfError() {

        InMemoryMessageStore store = new InMemoryMessageStore();
        FakeSessionSender senderMock = new FakeSessionSender();
        senderMock.SetOnline("u1");

        MessageRouter router = new MessageRouter(store, senderMock);
        UserDto sender = new UserDto { UserId = "u1", DisplayName = "An", AvatarId = "avt-1" };
        SendMessageDto request = new SendMessageDto { RecipientId = "u1", Content = "Tu nhan cho minh" };

        MessageDto? result = await router.RouteSendMessageAsync(sender, request, "req-self");

        Assert.IsNull(result);
        Assert.HasCount(0, store.GetConversationMessage("u1", "u1"));
        Assert.HasCount(1, senderMock.SentPackets);
        Assert.AreEqual(PacketType.Error, senderMock.SentPackets[0].Envelope.Type);

        ErrorDto? error = senderMock.SentPackets[0].Envelope.GetPayload<ErrorDto>();
        Assert.IsNotNull(error);
        Assert.AreEqual(ErrorCode.CannotMessageSelf, error.ErrorCode);

    }

    [TestMethod]
    public async Task RouteSendMessageAsync_UsesServerSenderInfo() {

        InMemoryMessageStore store = new InMemoryMessageStore();
        FakeSessionSender senderMock = new FakeSessionSender();
        senderMock.SetOnline("u1");
        senderMock.SetOnline("u2");

        MessageRouter router = new MessageRouter(store, senderMock);
        UserDto sender = new UserDto { UserId = "u1", DisplayName = "Minh", AvatarId = "avt-9" };
        SendMessageDto request = new SendMessageDto { RecipientId = "u2", Content = "Test thong tin nguoi gui" };

        MessageDto? result = await router.RouteSendMessageAsync(sender, request, "req-03");
        Assert.IsNotNull(result);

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
        UserDto sender = new UserDto { UserId = "u1", DisplayName = "An", AvatarId = "avt-1" };

        MessageDto? first = await router.RouteSendMessageAsync(sender, new SendMessageDto { RecipientId = "u2", Content = "Tin nhan 1" }, "req-id-1");
        MessageDto? second = await router.RouteSendMessageAsync(sender, new SendMessageDto { RecipientId = "u2", Content = "Tin nhan 2" }, "req-id-2");

        Assert.IsNotNull(first);
        Assert.IsNotNull(second);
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
        UserDto sender = new UserDto { UserId = "u1", DisplayName = "An", AvatarId = "avt-1" };
        SendMessageDto request = new SendMessageDto { RecipientId = "u2", Content = "Kiem tra gio UTC" };

        DateTimeOffset beforeUtc = DateTimeOffset.UtcNow;
        MessageDto? result = await router.RouteSendMessageAsync(sender, request, "req-utc");
        DateTimeOffset afterUtc = DateTimeOffset.UtcNow;

        Assert.IsNotNull(result);
        Assert.AreEqual(TimeSpan.Zero, result.SentAtUtc.Offset);
        Assert.IsTrue(result.SentAtUtc >= beforeUtc && result.SentAtUtc <= afterUtc);

        MessageAcceptedDto? ack = senderMock.SentPackets[1].Envelope.GetPayload<MessageAcceptedDto>();
        Assert.IsNotNull(ack);
        Assert.AreEqual(result.MessageId, ack.MessageId);
        Assert.AreEqual(result.SentAtUtc, ack.SentAtUtc);

    }

    [TestMethod]
    public async Task RouteSendMessageAsync_WhenContentEmptyOrWhitespace_ReturnsEmptyMessageError() {

        InMemoryMessageStore store = new InMemoryMessageStore();
        FakeSessionSender senderMock = new FakeSessionSender();
        senderMock.SetOnline("u1");
        senderMock.SetOnline("u2");

        MessageRouter router = new MessageRouter(store, senderMock);
        UserDto sender = new UserDto { UserId = "u1", DisplayName = "An", AvatarId = "avt-1" };
        SendMessageDto request = new SendMessageDto { RecipientId = "u2", Content = "   " };

        MessageDto? result = await router.RouteSendMessageAsync(sender, request, "req-empty");

        Assert.IsNull(result);
        Assert.HasCount(0, store.GetConversationMessage("u1", "u2"));
        Assert.HasCount(1, senderMock.SentPackets);

        Assert.AreEqual("u1", senderMock.SentPackets[0].UserId);
        Assert.AreEqual(PacketType.Error, senderMock.SentPackets[0].Envelope.Type);
        Assert.AreEqual("req-empty", senderMock.SentPackets[0].Envelope.RequestId);

        ErrorDto? error = senderMock.SentPackets[0].Envelope.GetPayload<ErrorDto>();
        Assert.IsNotNull(error);
        Assert.AreEqual(ErrorCode.EmptyMessage, error.ErrorCode);
        Assert.AreEqual("req-empty", error.RequestId);

    }

    [TestMethod]
    public async Task RouteSendMessageAsync_WhenContentExceeds4000Chars_ReturnsMessageTooLongError() {

        InMemoryMessageStore store = new InMemoryMessageStore();
        FakeSessionSender senderMock = new FakeSessionSender();
        senderMock.SetOnline("u1");
        senderMock.SetOnline("u2");

        MessageRouter router = new MessageRouter(store, senderMock);
        UserDto sender = new UserDto { UserId = "u1", DisplayName = "An", AvatarId = "avt-1" };
        SendMessageDto request = new SendMessageDto {
            RecipientId = "u2",
            Content = new string('a', ProtocolConstants.MaxMessageLength + 1)
        };

        MessageDto? result = await router.RouteSendMessageAsync(sender, request, "req-too-long");

        Assert.IsNull(result);
        Assert.HasCount(0, store.GetConversationMessage("u1", "u2"));
        Assert.HasCount(1, senderMock.SentPackets);

        Assert.AreEqual("u1", senderMock.SentPackets[0].UserId);
        Assert.AreEqual(PacketType.Error, senderMock.SentPackets[0].Envelope.Type);

        ErrorDto? error = senderMock.SentPackets[0].Envelope.GetPayload<ErrorDto>();
        Assert.IsNotNull(error);
        Assert.AreEqual(ErrorCode.MessageTooLong, error.ErrorCode);
        Assert.AreEqual("req-too-long", error.RequestId);

    }

    [TestMethod]
    public async Task RouteSendMessageAsync_WhenContentExactly4000Chars_Succeeds() {

        InMemoryMessageStore store = new InMemoryMessageStore();
        FakeSessionSender senderMock = new FakeSessionSender();
        senderMock.SetOnline("u1");
        senderMock.SetOnline("u2");

        MessageRouter router = new MessageRouter(store, senderMock);
        UserDto sender = new UserDto { UserId = "u1", DisplayName = "An", AvatarId = "avt-1" };
        SendMessageDto request = new SendMessageDto {
            RecipientId = "u2",
            Content = new string('a', ProtocolConstants.MaxMessageLength)
        };

        MessageDto? result = await router.RouteSendMessageAsync(sender, request, "req-boundary-4000");

        Assert.IsNotNull(result);
        Assert.HasCount(1, store.GetConversationMessage("u1", "u2"));
        Assert.HasCount(2, senderMock.SentPackets);
        Assert.AreEqual(PacketType.MessageAccepted, senderMock.SentPackets[1].Envelope.Type);

    }

}
