using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace Server.Chat;

public sealed class MessageRouter {

    private readonly InMemoryMessageStore _messageStore;
    private readonly ISessionSender _sessionSender;
    private readonly Action<string> _securityLogger;

    public MessageRouter(
        InMemoryMessageStore messageStore,
        ISessionSender sessionSender,
        Action<string>? securityLogger = null) {

        _messageStore = messageStore;
        _sessionSender = sessionSender;
        _securityLogger = securityLogger ?? Console.WriteLine;

    }

    public async Task<MessageDto?> RouteSendMessageAsync(
        UserDto? sender,
        SendMessageDto? request,
        string? requestId = null,
        CancellationToken cancellationToken = default,
        string? claimedSenderId = null) {

        string safeRequestId = string.IsNullOrWhiteSpace(requestId)
            ? Guid.NewGuid().ToString("N")
            : requestId;

        UserDto? authenticatedSender = SenderIdentityGuard.ResolveAuthenticatedSender(sender);
        if (authenticatedSender == null) {

            return null;

        }

        // phát hiện giả mạo SenderId thì ghi log và từ chối ngay
        if (SenderIdentityGuard.IsSpoofedSenderId(authenticatedSender.UserId, claimedSenderId)) {

            _securityLogger($"[SECURITY] Từ chối SendMessage giả mạo SenderId: phiên thật='{authenticatedSender.UserId}', khai báo='{claimedSenderId}', RequestId='{safeRequestId}'");
            await SendErrorAsync(authenticatedSender.UserId, ErrorCode.InvalidPayload, safeRequestId, cancellationToken);
            return null;

        }

        // validate trước khi lưu để tránh tin lỗi lọt vào RAM
        if (request == null) {

            await SendErrorAsync(authenticatedSender.UserId, ErrorCode.InvalidPayload, safeRequestId, cancellationToken);
            return null;

        }

        string recipientId = request.RecipientId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(recipientId)) {

            await SendErrorAsync(authenticatedSender.UserId, ErrorCode.MissingRequiredField, safeRequestId, cancellationToken);
            return null;

        }

        if (string.Equals(authenticatedSender.UserId, recipientId, StringComparison.Ordinal)) {

            await SendErrorAsync(authenticatedSender.UserId, ErrorCode.CannotMessageSelf, safeRequestId, cancellationToken);
            return null;

        }

        if (string.IsNullOrWhiteSpace(request.Content)) {

            await SendErrorAsync(authenticatedSender.UserId, ErrorCode.EmptyMessage, safeRequestId, cancellationToken);
            return null;

        }

        if (request.Content.Length > ProtocolConstants.MaxMessageLength) {

            await SendErrorAsync(authenticatedSender.UserId, ErrorCode.MessageTooLong, safeRequestId, cancellationToken);
            return null;

        }

        if (!_sessionSender.IsOnline(recipientId)) {

            await SendErrorAsync(authenticatedSender.UserId, ErrorCode.RecipientOffline, safeRequestId, cancellationToken);
            return null;

        }

        MessageDto message = MessageFactory.CreateMessage(authenticatedSender, recipientId, request.Content);
        _messageStore.Save(message);

        ChatEnvelope receivedEnvelope = ChatEnvelope.Create(PacketType.MessageReceived, message, safeRequestId);
        await _sessionSender.SendAsync(recipientId, receivedEnvelope, cancellationToken);

        // trả ACK kèm đúng RequestId để Client ghép trạng thái tin đã gửi
        if (_sessionSender.IsOnline(authenticatedSender.UserId)) {

            MessageAcceptedDto accepted = new MessageAcceptedDto {
                MessageId = message.MessageId,
                RecipientId = message.RecipientId,
                SentAtUtc = message.SentAtUtc
            };

            ChatEnvelope acceptedEnvelope = ChatEnvelope.Create(PacketType.MessageAccepted, accepted, safeRequestId);
            await _sessionSender.SendAsync(authenticatedSender.UserId, acceptedEnvelope, cancellationToken);

        }

        return message;

    }

    public async Task<bool> RouteTypingIndicatorAsync(
        UserDto? sender,
        TypingIndicatorDto? request,
        string? requestId = null,
        CancellationToken cancellationToken = default) {

        UserDto? authenticatedSender = SenderIdentityGuard.ResolveAuthenticatedSender(sender);
        if (authenticatedSender == null || request == null) {

            return false;

        }

        string safeRequestId = string.IsNullOrWhiteSpace(requestId)
            ? Guid.NewGuid().ToString("N")
            : requestId;

        if (SenderIdentityGuard.IsSpoofedSenderId(authenticatedSender.UserId, request.SenderId)) {

            _securityLogger($"[SECURITY] Từ chối TypingIndicator giả mạo SenderId: phiên thật='{authenticatedSender.UserId}', khai báo='{request.SenderId}', RequestId='{safeRequestId}'");
            await SendErrorAsync(authenticatedSender.UserId, ErrorCode.InvalidPayload, safeRequestId, cancellationToken);
            return false;

        }

        string recipientId = request.RecipientId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(recipientId) || string.Equals(authenticatedSender.UserId, recipientId, StringComparison.Ordinal)) {

            return false;

        }

        if (!_sessionSender.IsOnline(recipientId)) {

            return false;

        }

        TypingIndicatorDto sanitized = new TypingIndicatorDto {
            SenderId = authenticatedSender.UserId,
            RecipientId = recipientId,
            IsTyping = request.IsTyping
        };

        ChatEnvelope typingEnvelope = ChatEnvelope.Create(PacketType.TypingIndicator, sanitized, safeRequestId);
        await _sessionSender.SendAsync(recipientId, typingEnvelope, cancellationToken);
        return true;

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
