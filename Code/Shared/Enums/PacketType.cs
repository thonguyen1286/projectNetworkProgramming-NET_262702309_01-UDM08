namespace UDM08.Shared.Enums;

/// <summary>
/// Message types defined in Section 3 of the UDM_08 specification.
/// </summary>
public enum PacketType
{
    // Handshake & Session
    Hello = 1,
    Welcome = 2,
    Goodbye = 3,

    // Presence / Online List
    UserListChanged = 10,

    // 1-1 Chat, Reply, Forward & Acknowledgements
    SendMessage = 20,
    ForwardMessage = 21,
    MessageReceived = 22,
    MessageAccepted = 23,

    // Typing Indicator (1-1, no session storage, no ACK)
    TypingIndicator = 30,

    // Heartbeat
    Ping = 40,
    Pong = 41,

    // Error
    Error = 99
}
