namespace UDM08.Shared.Enums;

/// <summary>
/// Standardized error codes for UDM_08 TCP Chat protocol and business validation.
/// </summary>
public enum ErrorCode
{
    None = 0,

    // General & Protocol / Framing Errors (1000 - 1999)
    UnknownError = 1000,
    InvalidFrame = 1001,
    PayloadTooLarge = 1002,
    InvalidJson = 1003,
    UnsupportedMessageType = 1004,
    InvalidPayload = 1005,
    MissingRequiredField = 1006,
    Timeout = 1007,
    ServerStopping = 1008,

    // Session & Profile / Handshake Errors (2000 - 2999)
    SessionNotInitialized = 2000,
    DuplicateHello = 2001,
    InvalidDisplayName = 2002,
    DisplayNameTaken = 2003,
    InvalidAvatarId = 2004,

    // Messaging, Reply & Forward Errors (3000 - 3999)
    EmptyMessage = 3000,
    MessageTooLong = 3001,
    RecipientNotFound = 3002,
    RecipientOffline = 3003,
    CannotMessageSelf = 3004,
    OriginalMessageNotFound = 3005,
    ReplyAccessDenied = 3006,
    ForwardAccessDenied = 3007,
    InvalidReplyTarget = 3008,
    InvalidForwardTarget = 3009
}
