namespace UDM08.Shared.DTOs;

public sealed class ReplyPreviewDto
{
    public string MessageId { get; set; } = string.Empty;

    public string SenderId { get; set; } = string.Empty;

    public string SenderName { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;
}

public sealed class MessageDto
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
