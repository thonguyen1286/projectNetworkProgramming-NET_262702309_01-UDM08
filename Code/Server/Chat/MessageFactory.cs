using UDM08.Shared.DTOs;

namespace Server.Chat;

// tach rieng phan cap phat MessageId va thoi gian UTC tai Server de dung chung cho gui tin va chuyen tiep
public static class MessageFactory {

    public static string GenerateMessageId() {

        return "msg-" + Guid.NewGuid().ToString("N");

    }

    public static DateTimeOffset GetServerUtcNow() {

        return DateTimeOffset.UtcNow;

    }

    public static MessageDto CreateMessage(UserDto sender, string recipientId, string content) {

        MessageDto message = new MessageDto {
            MessageId = GenerateMessageId(),
            SenderId = sender.UserId,
            SenderName = sender.DisplayName,
            SenderAvatarId = sender.AvatarId,
            RecipientId = recipientId,
            Content = content,
            SentAtUtc = GetServerUtcNow()
        };

        return message;

    }

}
