using System.Globalization;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Protocol;

namespace UDM08.Client.Services;

/// <summary>
/// Kết quả kiểm tra tính hợp lệ của tên hiển thị và AvatarId trước khi gửi gói Hello.
/// </summary>
public sealed class ProfileValidationResult
{
    public bool IsValid { get; init; }

    public ErrorCode ErrorCode { get; init; } = ErrorCode.None;

    public string ErrorMessage { get; init; } = string.Empty;

    public string NormalizedDisplayName { get; init; } = string.Empty;

    public string NormalizedAvatarId { get; init; } = string.Empty;

    /// <summary>
    /// Chuyển đổi sang HelloDto nếu dữ liệu hợp lệ; ngược lại trả về null.
    /// </summary>
    public HelloDto? ToHelloDto()
    {
        if (!IsValid)
        {
            return null;
        }

        return new HelloDto
        {
            DisplayName = NormalizedDisplayName,
            AvatarId = NormalizedAvatarId
        };
    }

    public static ProfileValidationResult Success(string normalizedDisplayName, string normalizedAvatarId)
    {
        return new ProfileValidationResult
        {
            IsValid = true,
            ErrorCode = ErrorCode.None,
            ErrorMessage = string.Empty,
            NormalizedDisplayName = normalizedDisplayName,
            NormalizedAvatarId = normalizedAvatarId
        };
    }

    public static ProfileValidationResult Failure(ErrorCode errorCode, string errorMessage)
    {
        return new ProfileValidationResult
        {
            IsValid = false,
            ErrorCode = errorCode,
            ErrorMessage = errorMessage
        };
    }
}

/// <summary>
/// Bộ kiểm tra tính hợp lệ cho tên hiển thị và AvatarId ở phía Client trước khi gửi Hello,
/// đồng bộ hằng số giới hạn và mã lỗi từ UDM08.Shared.
/// </summary>
public static class ProfileValidator
{
    /// <summary>
    /// Đếm số ký tự hiển thị Unicode (xử lý đúng dấu tiếng Việt tổ hợp và emoji).
    /// </summary>
    public static int CountUnicodeCharacters(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        return new StringInfo(text).LengthInTextElements;
    }

    /// <summary>
    /// Kiểm tra tên hiển thị: không rỗng, không chứa ký tự điều khiển/xuống dòng,
    /// độ dài sau khi cắt khoảng trắng nằm trong khoảng [MinDisplayNameLength, MaxDisplayNameLength].
    /// </summary>
    public static ProfileValidationResult ValidateDisplayName(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            return ProfileValidationResult.Failure(
                ErrorCode.InvalidDisplayName,
                "Vui lòng nhập tên hiển thị.");
        }

        string trimmed = displayName.Trim();

        if (trimmed.Any(char.IsControl))
        {
            return ProfileValidationResult.Failure(
                ErrorCode.InvalidDisplayName,
                "Tên hiển thị không được chứa ký tự điều khiển hoặc xuống dòng.");
        }

        int charCount = CountUnicodeCharacters(trimmed);

        if (charCount < ProtocolConstants.MinDisplayNameLength)
        {
            return ProfileValidationResult.Failure(
                ErrorCode.InvalidDisplayName,
                $"Tên hiển thị phải có ít nhất {ProtocolConstants.MinDisplayNameLength} ký tự.");
        }

        if (charCount > ProtocolConstants.MaxDisplayNameLength)
        {
            return ProfileValidationResult.Failure(
                ErrorCode.InvalidDisplayName,
                $"Tên hiển thị không được vượt quá {ProtocolConstants.MaxDisplayNameLength} ký tự.");
        }

        return ProfileValidationResult.Success(trimmed, string.Empty);
    }

    /// <summary>
    /// Kiểm tra AvatarId phải thuộc danh sách ảnh preset hợp lệ trong AvatarCatalog.
    /// </summary>
    public static ProfileValidationResult ValidateAvatarId(string? avatarId)
    {
        if (!AvatarCatalog.IsValidPresetId(avatarId))
        {
            return ProfileValidationResult.Failure(
                ErrorCode.InvalidAvatarId,
                "Ảnh đại diện (AvatarId) không hợp lệ. Vui lòng chọn một ảnh có sẵn.");
        }

        string normalizedId = AvatarCatalog.NormalizeOrDefault(avatarId);
        return ProfileValidationResult.Success(string.Empty, normalizedId);
    }

    /// <summary>
    /// Kiểm tra đồng thời cả tên hiển thị và AvatarId trước khi gửi gói tin Hello.
    /// </summary>
    public static ProfileValidationResult ValidateForHello(string? displayName, string? avatarId)
    {
        ProfileValidationResult nameResult = ValidateDisplayName(displayName);
        if (!nameResult.IsValid)
        {
            return nameResult;
        }

        ProfileValidationResult avatarResult = ValidateAvatarId(avatarId);
        if (!avatarResult.IsValid)
        {
            return avatarResult;
        }

        return ProfileValidationResult.Success(
            nameResult.NormalizedDisplayName,
            avatarResult.NormalizedAvatarId);
    }

    /// <summary>
    /// Kiểm tra và tạo gói HelloDto chuẩn hóa nếu hợp lệ; dùng trực tiếp trước khi gửi qua TV4.
    /// </summary>
    public static bool TryCreateHello(
        string? displayName,
        string? avatarId,
        out HelloDto? helloDto,
        out ProfileValidationResult result)
    {
        result = ValidateForHello(displayName, avatarId);
        helloDto = result.ToHelloDto();
        return result.IsValid;
    }
}
