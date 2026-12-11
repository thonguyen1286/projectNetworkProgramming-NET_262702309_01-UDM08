namespace UDM08.Shared.Protocol;

public static class ProtocolConstants
{
    public const int ProtocolVersion = 1;
    public const int LengthPrefixSize = 4;
    public const int MaxPayloadSizeBytes = 64 * 1024;
    public const int MaxMessageLength = 4000;
    public const int MinDisplayNameLength = 2;
    public const int MaxDisplayNameLength = 32;

    public const int HandshakeTimeoutMs = 5000;
    public const int WriteTimeoutMs = 5000;
    public const int HeartbeatIntervalMs = 10000;
    public const int ConnectionTimeoutMs = 30000;
}
