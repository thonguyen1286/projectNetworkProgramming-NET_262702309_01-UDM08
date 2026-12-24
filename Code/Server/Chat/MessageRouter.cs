using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;

namespace Server.Chat;

public sealed class MessageRouter {

    private readonly InMemoryMessageStore _messageStore;

    private readonly ISessionSender _sessionSender;

    public MessageRouter(
        InMemoryMessageStore messageStore, ISessionSender sessionSender) {

        _messageStore = messageStore;
        _sessionSender = sessionSender;

    }

    public async Task<MessageDto> RouteSendMessageAsync(
        UserDto sender,
        SendMessageDto request,
        string? requestId = null,
        CancellationToken cancellationToken = default) {

        // cap phat MessageId duy nhat va thoi gian SentAtUtc tai Server
        MessageDto message = MessageFactory.CreateMessage(sender, request.RecipientId, request.Content);

        _messageStore.Save(message);

        if (_sessionSender.IsOnline(request.RecipientId)) {

            ChatEnvelope receivedEnvelope = ChatEnvelope.Create(PacketType.MessageReceived, message, requestId);
            await _sessionSender.SendAsync(request.RecipientId, receivedEnvelope, cancellationToken);

        }

        // gui phan hoi MessageAccepted ve cho nguoi gui kem dung RequestId
        if (_sessionSender.IsOnline(sender.UserId)) {

            MessageAcceptedDto accepted = new MessageAcceptedDto {
                MessageId = message.MessageId,
                RecipientId = message.RecipientId,
                SentAtUtc = message.SentAtUtc
            };

            ChatEnvelope acceptedEnvelope = ChatEnvelope.Create(PacketType.MessageAccepted, accepted, requestId);
            await _sessionSender.SendAsync(sender.UserId, acceptedEnvelope, cancellationToken);

        }

        return message;


    }



}
