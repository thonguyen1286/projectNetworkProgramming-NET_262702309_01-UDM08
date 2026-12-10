namespace UDM08.Shared.Protocol;

/// <summary>
/// Các hằng số dùng chung cho giao thức TCP Chat UDM_08.
/// </summary>
public static class ProtocolConstants
{
    public const int ProtocolVersion = 1;

    /// <summary>
    /// 4 byte đầu (big-endian) ghi độ dài của chuỗi JSON UTF-8 phía sau.
    /// </summary>
    public const int LengthPrefixSize = 4;

    /// <summary>
    /// Kích thước tối đa của 1 payload (64 KiB = 65.536 bytes).
    /// </summary>
    public const int MaxPayloadSizeBytes = 64 * 1024;

    /// <summary>
    /// Độ dài tối đa của nội dung tin nhắn (4.000 ký tự Unicode).
    /// </summary>
    public const int MaxMessageLength = 4000;

    public const int MinDisplayNameLength = 2;
    public const int MaxDisplayNameLength = 32;

    // Thời gian chờ mặc định (ms) cho kết nối, ghi dữ liệu và heartbeat
    public const int HandshakeTimeoutMs = 5000;
    public const int WriteTimeoutMs = 5000;
    public const int HeartbeatIntervalMs = 10000;
    public const int ConnectionTimeoutMs = 30000;
}
