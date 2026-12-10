namespace UDM08.Shared.DTOs;

public sealed class SendMessageDto
{
    public string RecipientId { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public string? ReplyToMessageId { get; set; }
}

public sealed class ForwardMessageDto
{
    public string OriginalMessageId { get; set; } = string.Empty;

    public string RecipientId { get; set; } = string.Empty;
}

public sealed class MessageAcceptedDto
{
    public string MessageId { get; set; } = string.Empty;

    public string RecipientId { get; set; } = string.Empty;

    public DateTimeOffset SentAtUtc { get; set; }
}

public sealed class TypingIndicatorDto
{
    public string SenderId { get; set; } = string.Empty;

    public string RecipientId { get; set; } = string.Empty;

    public bool IsTyping { get; set; }
}
