namespace UDM08.Shared.Enums;

public enum PacketType
{
    Hello = 1,
    Welcome = 2,
    Goodbye = 3,

    UserListChanged = 10,

    SendMessage = 20,
    ForwardMessage = 21,
    MessageReceived = 22,
    MessageAccepted = 23,

    TypingIndicator = 30,

    Ping = 40,
    Pong = 41,

    Error = 99
}
