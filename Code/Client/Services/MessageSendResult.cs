using UDM08.Shared.Enums;
using UDM08.Shared.Packets;

namespace UDM08.Client.Services;

public enum MessageSendStatus { Accepted, Error }

public sealed record MessageSendResult(string RequestId, ChatEnvelope Response)
{
    public MessageSendStatus Status => Response.Type switch
    {
        PacketType.MessageAccepted => MessageSendStatus.Accepted,
        PacketType.Error => MessageSendStatus.Error,
        _ => throw new InvalidOperationException("Phản hồi gửi tin không hợp lệ.")
    };
}
