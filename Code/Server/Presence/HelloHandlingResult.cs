using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;

namespace Server.Presence;

/// <summary>
/// Kết quả xử lý gói tin Hello ở phía Server (thành công trả Welcome, thất bại trả Error).
/// </summary>
public sealed class HelloHandlingResult
{
    public bool IsSuccess { get; init; }

    public ErrorCode ErrorCode { get; init; } = ErrorCode.None;

    public string ErrorMessage { get; init; } = string.Empty;

    /// <summary>
    /// Hồ sơ người dùng vừa được cấp phát phiên khi đăng nhập thành công.
    /// </summary>
    public UserDto? User { get; init; }

    /// <summary>
    /// Nội dung gói Welcome kèm UserId và danh sách người dùng đang online.
    /// </summary>
    public WelcomeDto? Welcome { get; init; }

    /// <summary>
    /// Gói tin phản hồi trực tiếp về Client gửi Hello (Welcome hoặc Error, giữ đúng RequestId).
    /// </summary>
    public ChatEnvelope ResponseEnvelope { get; init; } = null!;

    /// <summary>
    /// Gói tin UserListChanged (Joined) để phát quảng bá tới các Client đang online khác khi thành công.
    /// </summary>
    public ChatEnvelope? UserJoinedBroadcastEnvelope { get; init; }

    public static HelloHandlingResult Success(
        UserDto user,
        WelcomeDto welcome,
        ChatEnvelope responseEnvelope,
        ChatEnvelope userJoinedBroadcastEnvelope)
    {
        return new HelloHandlingResult
        {
            IsSuccess = true,
            ErrorCode = ErrorCode.None,
            ErrorMessage = string.Empty,
            User = user,
            Welcome = welcome,
            ResponseEnvelope = responseEnvelope,
            UserJoinedBroadcastEnvelope = userJoinedBroadcastEnvelope
        };
    }

    public static HelloHandlingResult Failure(
        ErrorCode errorCode,
        string errorMessage,
        string requestId)
    {
        ErrorDto errorDto = ErrorDto.Create(errorCode, requestId, errorMessage);
        ChatEnvelope errorEnvelope = ChatEnvelope.Create(PacketType.Error, errorDto, requestId);

        return new HelloHandlingResult
        {
            IsSuccess = false,
            ErrorCode = errorCode,
            ErrorMessage = errorDto.Message,
            ResponseEnvelope = errorEnvelope
        };
    }
}
