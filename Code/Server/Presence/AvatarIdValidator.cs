using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;

namespace Server.Presence;

/// <summary>
/// Bộ kiểm tra tính hợp lệ của AvatarId ở phía Server trước khi chấp nhận gói Hello,
/// trả về mã lỗi ErrorCode.InvalidAvatarId nếu không đạt yêu cầu.
/// </summary>
public sealed class AvatarIdValidator
{
    /// <summary>
    /// Danh sách mã AvatarId preset mặc định được hệ thống chấp nhận (đồng bộ với Client/Assets/Avatars).
    /// </summary>
    public static readonly IReadOnlyList<string> DefaultValidAvatarIds = Array.AsReadOnly(new[]
    {
        "avatar_01",
        "avatar_02",
        "avatar_03",
        "avatar_04",
        "avatar_05",
        "avatar_06",
        "avatar_07",
        "avatar_08",
        "avatar_09"
    });

    private readonly HashSet<string> _allowedIds;

    public AvatarIdValidator(IEnumerable<string>? allowedAvatarIds = null)
    {
        IEnumerable<string> source = allowedAvatarIds ?? DefaultValidAvatarIds;
        _allowedIds = new HashSet<string>(
            source.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id.Trim().ToLowerInvariant()),
            StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Trả về true nếu AvatarId thuộc danh sách ảnh preset hợp lệ.
    /// </summary>
    public bool IsValid(string? avatarId)
    {
        return TryValidate(avatarId, out _, out _, out _);
    }

    /// <summary>
    /// Kiểm tra và chuẩn hóa AvatarId; trả về ErrorCode.InvalidAvatarId kèm thông báo tiếng Việt nếu không hợp lệ.
    /// </summary>
    public bool TryValidate(
        string? avatarId,
        out string normalizedAvatarId,
        out ErrorCode errorCode,
        out string errorMessage)
    {
        normalizedAvatarId = string.Empty;

        if (string.IsNullOrWhiteSpace(avatarId))
        {
            errorCode = ErrorCode.InvalidAvatarId;
            errorMessage = "AvatarId không được để trống.";
            return false;
        }

        // Kiểm tra ký tự điều khiển (\r, \n, \t, \0...) trước khi Trim để không bỏ sót ký tự ở đầu/cuối chuỗi.
        if (avatarId.Any(char.IsControl))
        {
            errorCode = ErrorCode.InvalidAvatarId;
            errorMessage = "AvatarId không được chứa ký tự điều khiển hoặc xuống dòng.";
            return false;
        }

        string trimmed = avatarId.Trim();

        if (trimmed.Any(char.IsWhiteSpace))
        {
            errorCode = ErrorCode.InvalidAvatarId;
            errorMessage = "AvatarId không được chứa khoảng trắng bên trong.";
            return false;
        }

        string candidate = trimmed.ToLowerInvariant();

        if (!_allowedIds.Contains(candidate))
        {
            errorCode = ErrorCode.InvalidAvatarId;
            errorMessage = $"AvatarId \"{trimmed}\" không hợp lệ hoặc không tồn tại trong bộ ảnh hệ thống.";
            return false;
        }

        normalizedAvatarId = candidate;
        errorCode = ErrorCode.None;
        errorMessage = string.Empty;
        return true;
    }

    /// <summary>
    /// Tạo nhanh gói phản hồi Error (PacketType.Error) với mã lỗi InvalidAvatarId và giữ đúng RequestId.
    /// </summary>
    public static ChatEnvelope CreateInvalidAvatarEnvelope(string requestId, string? errorMessage = null)
    {
        ErrorDto errorDto = ErrorDto.Create(ErrorCode.InvalidAvatarId, requestId, errorMessage);
        return ChatEnvelope.Create(PacketType.Error, errorDto, requestId);
    }
}
