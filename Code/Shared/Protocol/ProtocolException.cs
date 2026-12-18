using UDM08.Shared.Enums;

namespace UDM08.Shared.Protocol;

public sealed class ProtocolException : Exception
{
    public ErrorCode ErrorCode { get; }

    public ProtocolException(ErrorCode errorCode, string? message = null)
        : base(string.IsNullOrWhiteSpace(message) ? ErrorCatalog.GetDefaultMessage(errorCode) : message)
    {
        ErrorCode = errorCode;
    }
}
