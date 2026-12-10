namespace UDM08.Shared.DTOs;

/// <summary>
/// Client -> Server: Send a 1-1 message (optionally replying to an existing message).
/// </summary>
public sealed class SendMessageDto
{
    public string RecipientId { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public string? ReplyToMessageId { get; set; }
}

/// <summary>
/// Client -> Server: Forward an existing message to another online recipient.
/// </summary>
public sealed class ForwardMessageDto
{
    public string OriginalMessageId { get; set; } = string.Empty;

    public string RecipientId { get; set; } = string.Empty;
}

/// <summary>
/// Quoted author and content attached when replying to a message.
/// </summary>
public sealed class ReplyPreviewDto
{
    public string MessageId { get; set; } = string.Empty;

    public string SenderId { get; set; } = string.Empty;

    public string SenderName { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;
}

/// <summary>
/// Server -> Client: Official message delivered to recipient (and/or sender) with server-assigned metadata.
/// </summary>
public sealed class MessageReceivedDto
{
    public string MessageId { get; set; } = string.Empty;

    public string SenderId { get; set; } = string.Empty;

    public string SenderName { get; set; } = string.Empty;

    public string SenderAvatarId { get; set; } = string.Empty;

    public string RecipientId { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public DateTimeOffset SentAtUtc { get; set; }

    public ReplyPreviewDto? ReplyTo { get; set; }

    public bool IsForwarded { get; set; }

    public string? ForwardedFromSenderName { get; set; }
}

/// <summary>
/// Server -> Sender: Confirms the server accepted and assigned an official ID/timestamp to the message.
/// </summary>
public sealed class MessageAcceptedDto
{
    public string MessageId { get; set; } = string.Empty;

    public string RecipientId { get; set; } = string.Empty;

    public DateTimeOffset SentAtUtc { get; set; }
}

/// <summary>
/// Bidirectional 1-1 typing indicator (not stored in session, no ACK required).
/// </summary>
public sealed class TypingIndicatorDto
{
    public string SenderId { get; set; } = string.Empty;

    public string RecipientId { get; set; } = string.Empty;

    public bool IsTyping { get; set; }
}
