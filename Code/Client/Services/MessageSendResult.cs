using UDM08.Shared.Enums;
using UDM08.Shared.Packets;

namespace UDM08.Client.Services;

public enum MessageSendStatus { Accepted, Error, Unconfirmed }

public sealed record MessageSendResult(string RequestId, ChatEnvelope? Response)
{
    public MessageSendStatus Status { get; } = Response?.Type switch
    {
        PacketType.MessageAccepted => MessageSendStatus.Accepted,
        PacketType.Error => MessageSendStatus.Error,
        null => MessageSendStatus.Unconfirmed,
        _ => throw new InvalidOperationException("Phản hồi gửi tin không hợp lệ.")
    };

    public string StatusText => Status switch
    {
        MessageSendStatus.Accepted => "Server đã nhận",
        MessageSendStatus.Error => "Lỗi",
        _ => "Chưa xác nhận"
    };
}
