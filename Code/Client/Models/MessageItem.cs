namespace UDM08.Client.Models;

/// <summary>
/// Represents a single chat message in a conversation history.
/// </summary>
public sealed class MessageItem
{
    public string MessageId { get; init; } = Guid.NewGuid().ToString("N");

    public string ContactId { get; init; } = string.Empty;

    public string SenderId { get; init; } = string.Empty;

    public string SenderName { get; init; } = string.Empty;

    public string Content { get; init; } = string.Empty;

    public DateTimeOffset SentAt { get; init; } = DateTimeOffset.Now;

    public bool IsSentByMe { get; init; }

    public string TimestampText => SentAt.ToLocalTime().ToString("HH:mm");
}
