using System.ComponentModel;

namespace UDM08.Client.Models;

/// <summary>
/// 4 trạng thái gửi tin nhắn của Client (SCRUM-116).
/// </summary>
public enum MessageDeliveryState
{
    None,
    Sending,
    ServerAccepted,
    Error,
    Unconfirmed
}

/// <summary>
/// Represents a single chat message in a conversation history.
/// </summary>
public sealed class MessageItem : INotifyPropertyChanged
{
    private string _deliveryStatus = string.Empty;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string DeliveryStatus
    {
        get => _deliveryStatus;
        internal set
        {
            if (_deliveryStatus == value) return;
            _deliveryStatus = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DeliveryStatus)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DeliveryState)));
        }
    }

    public MessageDeliveryState DeliveryState =>
        string.IsNullOrWhiteSpace(_deliveryStatus) ? MessageDeliveryState.None :
        _deliveryStatus.StartsWith("Đang gửi", StringComparison.Ordinal) ? MessageDeliveryState.Sending :
        _deliveryStatus.StartsWith("Server đã nhận", StringComparison.Ordinal) ? MessageDeliveryState.ServerAccepted :
        _deliveryStatus.StartsWith("Lỗi", StringComparison.Ordinal) ? MessageDeliveryState.Error :
        _deliveryStatus.StartsWith("Chưa xác nhận", StringComparison.Ordinal) ? MessageDeliveryState.Unconfirmed :
        MessageDeliveryState.None;

    public string MessageId { get; init; } = Guid.NewGuid().ToString("N");

    public string ContactId { get; init; } = string.Empty;

    public string SenderId { get; init; } = string.Empty;

    public string SenderName { get; init; } = string.Empty;

    public string SenderAvatarId { get; init; } = string.Empty;

    public string Content { get; init; } = string.Empty;

    public DateTimeOffset SentAtUtc { get; init; } = DateTimeOffset.UtcNow;

    public bool IsSentByMe { get; init; }

    public string TimestampText => SentAtUtc.ToLocalTime().ToString("HH:mm");
}
