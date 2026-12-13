namespace UDM08.Shared.Enums;

public enum ErrorCode
{
    None = 0,

    UnknownError = 1000,
    InvalidFrame = 1001,
    PayloadTooLarge = 1002,
    InvalidJson = 1003,
    UnsupportedMessageType = 1004,
    InvalidPayload = 1005,
    MissingRequiredField = 1006,
    Timeout = 1007,
    ServerStopping = 1008,

    SessionNotInitialized = 2000,
    DuplicateHello = 2001,
    InvalidDisplayName = 2002,
    DisplayNameTaken = 2003,
    InvalidAvatarId = 2004,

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
