using Microsoft.VisualStudio.TestTools.UnitTesting;
using Server.Chat;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;

namespace UDM08.Tests;

[TestClass]
public class SenderSpoofingTests {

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
    public async Task RouteSendMessageAsync_WhenSessionNotInitialized_ReturnsNull() {

        InMemoryMessageStore store = new InMemoryMessageStore();
        FakeSessionSender senderMock = new FakeSessionSender();
        senderMock.SetOnline("u2");

        MessageRouter router = new MessageRouter(store, senderMock);
        SendMessageDto request = new SendMessageDto { RecipientId = "u2", Content = "hello" };

        MessageDto? resultNull = await router.RouteSendMessageAsync(null, request, "req-null");
        MessageDto? resultEmpty = await router.RouteSendMessageAsync(new UserDto { UserId = "  " }, request, "req-empty");

        Assert.IsNull(resultNull);
        Assert.IsNull(resultEmpty);
        Assert.HasCount(0, senderMock.SentPackets);

    }


    [TestMethod]
    public async Task RouteSendMessageAsync_WhenClaimedSenderIdSpoofed_RejectsAndLogs() {

        InMemoryMessageStore store = new InMemoryMessageStore();
        FakeSessionSender senderMock = new FakeSessionSender();
        senderMock.SetOnline("u1");
        senderMock.SetOnline("u2");

        List<string> logs = new List<string>();
        MessageRouter router = new MessageRouter(store, senderMock, msg => {
            logs.Add(msg);
            Console.WriteLine(msg);
        });

        UserDto realSession = new UserDto { UserId = "u1", DisplayName = "An", AvatarId = "avt-1" };
        SendMessageDto request = new SendMessageDto { RecipientId = "u2", Content = "tin gia mao" };

        // phiên thật là u1 nhưng gói tin giả mạo là u2
        MessageDto? result = await router.RouteSendMessageAsync(realSession, request, "req-spoof-1", default, "u2");

        Assert.IsNull(result);
        Assert.HasCount(0, store.GetConversationMessage("u1", "u2"));
        Assert.HasCount(1, senderMock.SentPackets);
        Assert.AreEqual("u1", senderMock.SentPackets[0].UserId);
        Assert.AreEqual(PacketType.Error, senderMock.SentPackets[0].Envelope.Type);

        ErrorDto? error = senderMock.SentPackets[0].Envelope.GetPayload<ErrorDto>();
        Assert.IsNotNull(error);
        Assert.AreEqual(ErrorCode.InvalidPayload, error.ErrorCode);
        Assert.AreEqual("req-spoof-1", error.RequestId);

        Assert.HasCount(1, logs);
        Assert.IsTrue(logs[0].Contains("[SECURITY]"));
        Assert.IsTrue(logs[0].Contains("u1") && logs[0].Contains("u2"));

    }


    [TestMethod]
    public async Task RouteTypingIndicatorAsync_WhenSenderIdSpoofed_RejectsAndLogs() {

        InMemoryMessageStore store = new InMemoryMessageStore();
        FakeSessionSender senderMock = new FakeSessionSender();
        senderMock.SetOnline("u1");
        senderMock.SetOnline("u2");

        List<string> logs = new List<string>();
        MessageRouter router = new MessageRouter(store, senderMock, msg => {
            logs.Add(msg);
            Console.WriteLine(msg);
        });

        UserDto realSession = new UserDto { UserId = "u1", DisplayName = "An", AvatarId = "avt-1" };
        TypingIndicatorDto spoofedTyping = new TypingIndicatorDto {
            SenderId = "u99",
            RecipientId = "u2",
            IsTyping = true
        };

        bool forwarded = await router.RouteTypingIndicatorAsync(realSession, spoofedTyping, "req-spoof-typing");

        Assert.IsFalse(forwarded);
        Assert.HasCount(1, senderMock.SentPackets);
        Assert.AreEqual("u1", senderMock.SentPackets[0].UserId);
        Assert.AreEqual(PacketType.Error, senderMock.SentPackets[0].Envelope.Type);

        Assert.HasCount(1, logs);
        Assert.IsTrue(logs[0].Contains("[SECURITY]"));
        Assert.IsTrue(logs[0].Contains("u99"));

    }

    [TestMethod]
    public async Task RouteTypingIndicatorAsync_WhenValid_AssignsSessionSenderIdAndForwards() {

        InMemoryMessageStore store = new InMemoryMessageStore();
        FakeSessionSender senderMock = new FakeSessionSender();
        senderMock.SetOnline("u1");
        senderMock.SetOnline("u2");

        MessageRouter router = new MessageRouter(store, senderMock);
        UserDto realSession = new UserDto { UserId = "u1", DisplayName = "An", AvatarId = "avt-1" };

        // client không cần gửi SenderId, Server tự gán từ phiên thật
        TypingIndicatorDto request = new TypingIndicatorDto {
            SenderId = "",
            RecipientId = "u2",
            IsTyping = true
        };

        bool forwarded = await router.RouteTypingIndicatorAsync(realSession, request, "req-typing-ok");

        Assert.IsTrue(forwarded);
        Assert.HasCount(1, senderMock.SentPackets);
        Assert.AreEqual("u2", senderMock.SentPackets[0].UserId);
        Assert.AreEqual(PacketType.TypingIndicator, senderMock.SentPackets[0].Envelope.Type);

        TypingIndicatorDto? payload = senderMock.SentPackets[0].Envelope.GetPayload<TypingIndicatorDto>();
        Assert.IsNotNull(payload);
        Assert.AreEqual("u1", payload.SenderId);
        Assert.IsTrue(payload.IsTyping);

    }



}
