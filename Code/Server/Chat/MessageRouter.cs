using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace Server.Chat;

public sealed class MessageRouter {

    private readonly InMemoryMessageStore _messageStore;

    private readonly ISessionSender _sessionSender;

    public MessageRouter(
        InMemoryMessageStore messageStore, ISessionSender sessionSender) {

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

        // Validate truoc khi luu de tranh tin loi lot vao RAM
        if (request == null) {

            await SendErrorAsync(sender.UserId, ErrorCode.InvalidPayload, safeRequestId, cancellationToken);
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

        MessageDto message = MessageFactory.CreateMessage(sender, request.RecipientId, request.Content);

        _messageStore.Save(message);

        if (_sessionSender.IsOnline(request.RecipientId)) {

            ChatEnvelope receivedEnvelope = ChatEnvelope.Create(PacketType.MessageReceived, message, safeRequestId);
            await _sessionSender.SendAsync(request.RecipientId, receivedEnvelope, cancellationToken);

        }

        // Tra ACK kem dung RequestId de Client ghep trang thai tin da gui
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

        if (!_sessionSender.IsOnline(userId)) {

            return;

        }

        ErrorDto error = ErrorDto.Create(errorCode, requestId);
        ChatEnvelope errorEnvelope = ChatEnvelope.Create(PacketType.Error, error, requestId);
        await _sessionSender.SendAsync(userId, errorEnvelope, cancellationToken);

    }

}
