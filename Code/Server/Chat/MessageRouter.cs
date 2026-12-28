using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace Server.Chat;

public sealed class MessageRouter {

    private readonly InMemoryMessageStore _messageStore;
    private readonly ISessionSender _sessionSender;

    public MessageRouter(InMemoryMessageStore messageStore, ISessionSender sessionSender) {

        _messageStore = messageStore;
        _sessionSender = sessionSender;

    }

    public async Task<MessageDto?> RouteSendMessageAsync(
        UserDto sender,
        SendMessageDto? request,
        string? requestId = null,
        CancellationToken cancellationToken = default) {

        string safeRequestId = string.IsNullOrWhiteSpace(requestId)
            ? Guid.NewGuid().ToString("N")
            : requestId;

        // validate trước khi lưu để tránh tin lỗi lọt vào RAM
        if (request == null) {

            await SendErrorAsync(sender.UserId, ErrorCode.InvalidPayload, safeRequestId, cancellationToken);
            return null;

        }

        string recipientId = request.RecipientId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(recipientId)) {

            await SendErrorAsync(sender.UserId, ErrorCode.MissingRequiredField, safeRequestId, cancellationToken);
            return null;

        }

        if (string.Equals(sender.UserId, recipientId, StringComparison.Ordinal)) {

            await SendErrorAsync(sender.UserId, ErrorCode.CannotMessageSelf, safeRequestId, cancellationToken);
            return null;

        }

        if (string.IsNullOrWhiteSpace(request.Content)) {

            await SendErrorAsync(sender.UserId, ErrorCode.EmptyMessage, safeRequestId, cancellationToken);
            return null;

        }

        if (request.Content.Length > ProtocolConstants.MaxMessageLength) {

            await SendErrorAsync(sender.UserId, ErrorCode.MessageTooLong, safeRequestId, cancellationToken);
            return null;

        }

        if (!_sessionSender.IsOnline(recipientId)) {

            await SendErrorAsync(sender.UserId, ErrorCode.RecipientOffline, safeRequestId, cancellationToken);
            return null;

        }

        MessageDto message = MessageFactory.CreateMessage(sender, recipientId, request.Content);
        _messageStore.Save(message);

        ChatEnvelope receivedEnvelope = ChatEnvelope.Create(PacketType.MessageReceived, message, safeRequestId);
        await _sessionSender.SendAsync(recipientId, receivedEnvelope, cancellationToken);

        // trả ACK kèm đúng RequestId để Client ghép trạng thái tin đã gửi
        if (_sessionSender.IsOnline(sender.UserId)) {

            MessageAcceptedDto accepted = new MessageAcceptedDto {
                MessageId = message.MessageId,
                RecipientId = message.RecipientId,
                SentAtUtc = message.SentAtUtc
            };

            ChatEnvelope acceptedEnvelope = ChatEnvelope.Create(PacketType.MessageAccepted, accepted, safeRequestId);
            await _sessionSender.SendAsync(sender.UserId, acceptedEnvelope, cancellationToken);

        }

        return message;

    }

    private async Task SendErrorAsync(
        string userId,
        ErrorCode errorCode,
        string requestId,
        CancellationToken cancellationToken) {

        if (!_sessionSender.IsOnline(userId)) return;

        ErrorDto error = ErrorDto.Create(errorCode, requestId);
        ChatEnvelope errorEnvelope = ChatEnvelope.Create(PacketType.Error, error, requestId);
        await _sessionSender.SendAsync(userId, errorEnvelope, cancellationToken);

    }

}
