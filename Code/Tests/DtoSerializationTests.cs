using Microsoft.VisualStudio.TestTools.UnitTesting;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;

namespace UDM08.Tests;

[TestClass]
public class DtoSerializationTests
{
    [TestMethod]
    public void WelcomeDto_ShouldSerializeAndDeserializeOnlineUsers()
    {
        var welcome = new WelcomeDto
        {
            UserId = "u-01",
            DisplayName = "An Nguyễn",
            AvatarId = "avatar_02",
            OnlineUsers = new List<UserDto>
            {
                new UserDto
                {
                    UserId = "u-01",
                    DisplayName = "An Nguyễn",
                    AvatarId = "avatar_02",
                    IsOnline = true
                },
                new UserDto
                {
                    UserId = "u-02",
                    DisplayName = "Bình Trần",
                    AvatarId = "avatar_03",
                    IsOnline = true
                }
            }
        };

        var envelope = ChatEnvelope.Create(PacketType.Welcome, welcome);
        ChatEnvelope? restored = ChatEnvelope.FromUtf8Bytes(envelope.ToUtf8Bytes());
        WelcomeDto? result = restored?.GetPayload<WelcomeDto>();

        Assert.IsNotNull(result);
        Assert.AreEqual("u-01", result.UserId);
        Assert.AreEqual("An Nguyễn", result.DisplayName);
        Assert.HasCount(2, result.OnlineUsers);
        Assert.AreEqual("Bình Trần", result.OnlineUsers[1].DisplayName);
        Assert.AreEqual("avatar_03", result.OnlineUsers[1].AvatarId);
    }

    [TestMethod]
    public void UserListChangedDto_ShouldSerializeAndDeserializeJoinedUser()
    {
        var dto = new UserListChangedDto
        {
            ChangeType = UserListChangeType.Joined,
            ChangedUser = new UserDto
            {
                UserId = "u-03",
                DisplayName = "Chi Lê",
                AvatarId = "avatar_05",
                IsOnline = true
            },
            OnlineUsers = new List<UserDto>
            {
                new UserDto
                {
                    UserId = "u-03",
                    DisplayName = "Chi Lê",
                    AvatarId = "avatar_05",
                    IsOnline = true
                }
            }
        };

        var envelope = ChatEnvelope.Create(PacketType.UserListChanged, dto);
        ChatEnvelope? restored = ChatEnvelope.FromJson(envelope.ToJson());
        UserListChangedDto? result = restored?.GetPayload<UserListChangedDto>();

        Assert.IsNotNull(result);
        Assert.AreEqual(UserListChangeType.Joined, result.ChangeType);
        Assert.IsNotNull(result.ChangedUser);
        Assert.AreEqual("Chi Lê", result.ChangedUser.DisplayName);
        Assert.HasCount(1, result.OnlineUsers);
    }

    [TestMethod]
    public void SendMessageDto_ShouldPreserveVietnameseNewLinesAndEmoji()
    {
        string text = "Chào bạn!\nHôm nay học lập trình mạng nhé 😀🎉❤️";
        var dto = new SendMessageDto
        {
            RecipientId = "u-02",
            Content = text,
            ReplyToMessageId = "msg-100"
        };

        var envelope = ChatEnvelope.Create(PacketType.SendMessage, dto, "req-send-1");
        ChatEnvelope? restored = ChatEnvelope.FromUtf8Bytes(envelope.ToUtf8Bytes());
        SendMessageDto? result = restored?.GetPayload<SendMessageDto>();

        Assert.IsNotNull(result);
        Assert.AreEqual("u-02", result.RecipientId);
        Assert.AreEqual(text, result.Content);
        Assert.AreEqual("msg-100", result.ReplyToMessageId);
    }

    [TestMethod]
    public void MessageDto_WithReplyPreview_ShouldRoundTripCorrectly()
    {
        var sentAt = new DateTimeOffset(2026, 12, 11, 9, 30, 0, TimeSpan.Zero);
        var message = new MessageDto
        {
            MessageId = "msg-200",
            SenderId = "u-02",
            SenderName = "Bình Trần",
            SenderAvatarId = "avatar_03",
            RecipientId = "u-01",
            Content = "Ok bạn ơi 👍",
            SentAtUtc = sentAt,
            ReplyTo = new ReplyPreviewDto
            {
                MessageId = "msg-100",
                SenderId = "u-01",
                SenderName = "An Nguyễn",
                Content = "Tối nay họp nhóm lúc 8h nha"
            },
            IsForwarded = false
        };

        var envelope = ChatEnvelope.Create(PacketType.MessageReceived, message);
        ChatEnvelope? restored = ChatEnvelope.FromUtf8Bytes(envelope.ToUtf8Bytes());
        MessageDto? result = restored?.GetPayload<MessageDto>();

        Assert.IsNotNull(result);
        Assert.AreEqual("msg-200", result.MessageId);
        Assert.AreEqual("Bình Trần", result.SenderName);
        Assert.AreEqual("Ok bạn ơi 👍", result.Content);
        Assert.AreEqual(sentAt, result.SentAtUtc);
        Assert.IsFalse(result.IsForwarded);
        Assert.IsNotNull(result.ReplyTo);
        Assert.AreEqual("msg-100", result.ReplyTo.MessageId);
        Assert.AreEqual("An Nguyễn", result.ReplyTo.SenderName);
    }

    [TestMethod]
    public void MessageDto_Forwarded_ShouldClearReplyAndKeepForwardLabel()
    {
        var message = new MessageDto
        {
            MessageId = "msg-300",
            SenderId = "u-02",
            SenderName = "Bình Trần",
            SenderAvatarId = "avatar_03",
            RecipientId = "u-03",
            Content = "Tài liệu nhóm mới cập nhật",
            SentAtUtc = DateTimeOffset.UtcNow,
            ReplyTo = null,
            IsForwarded = true,
            ForwardedFromSenderName = "An Nguyễn"
        };

        var envelope = ChatEnvelope.Create(PacketType.MessageReceived, message);
        ChatEnvelope? restored = ChatEnvelope.FromJson(envelope.ToJson());
        MessageDto? result = restored?.GetPayload<MessageDto>();

        Assert.IsNotNull(result);
        Assert.IsTrue(result.IsForwarded);
        Assert.AreEqual("An Nguyễn", result.ForwardedFromSenderName);
        Assert.IsNull(result.ReplyTo);
    }

    [TestMethod]
    public void ForwardMessageDto_And_MessageAcceptedDto_ShouldRoundTripCorrectly()
    {
        var forward = new ForwardMessageDto
        {
            OriginalMessageId = "msg-100",
            RecipientId = "u-03"
        };

        var forwardEnvelope = ChatEnvelope.Create(PacketType.ForwardMessage, forward, "req-fwd-1");
        ForwardMessageDto? restoredForward = ChatEnvelope.FromJson(forwardEnvelope.ToJson())?.GetPayload<ForwardMessageDto>();

        Assert.IsNotNull(restoredForward);
        Assert.AreEqual("msg-100", restoredForward.OriginalMessageId);
        Assert.AreEqual("u-03", restoredForward.RecipientId);

        var accepted = new MessageAcceptedDto
        {
            MessageId = "msg-300",
            RecipientId = "u-03",
            SentAtUtc = new DateTimeOffset(2026, 12, 11, 10, 0, 0, TimeSpan.Zero)
        };

        var acceptedEnvelope = ChatEnvelope.Create(PacketType.MessageAccepted, accepted, "req-fwd-1");
        MessageAcceptedDto? restoredAccepted = ChatEnvelope.FromUtf8Bytes(acceptedEnvelope.ToUtf8Bytes())?.GetPayload<MessageAcceptedDto>();

        Assert.IsNotNull(restoredAccepted);
        Assert.AreEqual("msg-300", restoredAccepted.MessageId);
        Assert.AreEqual("u-03", restoredAccepted.RecipientId);
    }

    [TestMethod]
    public void TypingIndicatorDto_And_ErrorDto_ShouldRoundTripCorrectly()
    {
        var typing = new TypingIndicatorDto
        {
            SenderId = "u-01",
            RecipientId = "u-02",
            IsTyping = true
        };

        var typingEnvelope = ChatEnvelope.Create(PacketType.TypingIndicator, typing);
        TypingIndicatorDto? restoredTyping = ChatEnvelope.FromJson(typingEnvelope.ToJson())?.GetPayload<TypingIndicatorDto>();

        Assert.IsNotNull(restoredTyping);
        Assert.AreEqual("u-01", restoredTyping.SenderId);
        Assert.AreEqual("u-02", restoredTyping.RecipientId);
        Assert.IsTrue(restoredTyping.IsTyping);

        var error = ErrorDto.Create(ErrorCode.MessageTooLong, "req-err-1");
        var errorEnvelope = ChatEnvelope.Create(PacketType.Error, error, "req-err-1");
        ErrorDto? restoredError = ChatEnvelope.FromUtf8Bytes(errorEnvelope.ToUtf8Bytes())?.GetPayload<ErrorDto>();

        Assert.IsNotNull(restoredError);
        Assert.AreEqual(ErrorCode.MessageTooLong, restoredError.ErrorCode);
        Assert.AreEqual("req-err-1", restoredError.RequestId);
        Assert.IsFalse(string.IsNullOrWhiteSpace(restoredError.Message));
    }
}
