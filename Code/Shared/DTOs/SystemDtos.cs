using UDM08.Shared.Enums;
using UDM08.Shared.Protocol;

namespace UDM08.Shared.DTOs;

/// <summary>
/// Server -> Client: Error response correlated by RequestId.
/// </summary>
public sealed class ErrorDto
{
    public ErrorCode ErrorCode { get; set; } = ErrorCode.UnknownError;

    public string Message { get; set; } = string.Empty;

    public string RequestId { get; set; } = string.Empty;

    public string? Details { get; set; }

    public static ErrorDto Create(ErrorCode errorCode, string requestId, string? message = null, string? details = null)
    {
        return new ErrorDto
        {
            ErrorCode = errorCode,
            RequestId = requestId,
            Message = string.IsNullOrWhiteSpace(message) ? ErrorCatalog.GetDefaultMessage(errorCode) : message,
            Details = details
        };
    }
}

public sealed class PingDto
{
    public DateTimeOffset SentAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class PongDto
{
    public DateTimeOffset ClientSentAtUtc { get; set; }

    public DateTimeOffset ServerReceivedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class GoodbyeDto
{
    public string? Reason { get; set; }
}
