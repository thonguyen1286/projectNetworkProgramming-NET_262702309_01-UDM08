using UDM08.Shared.Enums;

namespace UDM08.Shared.Protocol;

/// <summary>
/// Default human-readable error descriptions for <see cref="ErrorCode"/>.
/// </summary>
public static class ErrorCatalog
{
    private static readonly IReadOnlyDictionary<ErrorCode, string> DefaultMessages =
        new Dictionary<ErrorCode, string>
        {
            [ErrorCode.None] = "Success.",
            [ErrorCode.UnknownError] = "An unknown error occurred.",
            [ErrorCode.InvalidFrame] = "The TCP frame header or payload is invalid.",
            [ErrorCode.PayloadTooLarge] = "Payload exceeds the 64 KiB limit.",
            [ErrorCode.InvalidJson] = "Payload is not valid UTF-8 JSON.",
            [ErrorCode.UnsupportedMessageType] = "Unsupported message type.",
            [ErrorCode.InvalidPayload] = "Payload does not match the expected schema.",
            [ErrorCode.MissingRequiredField] = "One or more required fields are missing.",
            [ErrorCode.Timeout] = "The operation timed out.",
            [ErrorCode.ServerStopping] = "The server is shutting down.",

            [ErrorCode.SessionNotInitialized] = "Session is not initialized. Send Hello first.",
            [ErrorCode.DuplicateHello] = "Hello has already been processed for this connection.",
            [ErrorCode.InvalidDisplayName] = "Display name is empty, too short, too long, or invalid.",
            [ErrorCode.DisplayNameTaken] = "Display name is already in use by an online user.",
            [ErrorCode.InvalidAvatarId] = "Selected AvatarId is invalid.",

            [ErrorCode.EmptyMessage] = "Message content cannot be empty.",
            [ErrorCode.MessageTooLong] = "Message exceeds the 4,000 Unicode character limit.",
            [ErrorCode.RecipientNotFound] = "Recipient user does not exist.",
            [ErrorCode.RecipientOffline] = "Recipient is currently offline.",
            [ErrorCode.CannotMessageSelf] = "You cannot send a message to yourself.",
            [ErrorCode.OriginalMessageNotFound] = "The referenced original message was not found.",
            [ErrorCode.ReplyAccessDenied] = "You do not have permission to reply to this message.",
            [ErrorCode.ForwardAccessDenied] = "You do not have permission to forward this message.",
            [ErrorCode.InvalidReplyTarget] = "The replied message does not belong to this conversation.",
            [ErrorCode.InvalidForwardTarget] = "The forward target recipient is invalid."
        };

    public static string GetDefaultMessage(ErrorCode errorCode) =>
        DefaultMessages.TryGetValue(errorCode, out var message)
            ? message
            : DefaultMessages[ErrorCode.UnknownError];
}
