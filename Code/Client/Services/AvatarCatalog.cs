using UDM08.Client.Models;

namespace UDM08.Client.Services;

/// <summary>
/// Danh mục quản lý tập trung bộ ảnh Avatar có sẵn và cơ chế ảnh dự phòng (fallback).
/// </summary>
public static class AvatarCatalog
{
    private const string ResourceBaseUri = "pack://application:,,,/UDM08.Client;component/Assets/Avatars/";
    public const string DefaultAvatarId = "avatar_default";
    public static AvatarOption DefaultAvatar { get; } = CreateOption(DefaultAvatarId, "Mặc định");
    public static IReadOnlyList<AvatarOption> Presets { get; } = Array.AsReadOnly(new[]
    {
        CreateOption("avatar_01", "Xanh dương"),
        CreateOption("avatar_02", "Xanh ngọc"),
        CreateOption("avatar_03", "Tím"),
        CreateOption("avatar_04", "Mèo đỏ"),
        CreateOption("avatar_05", "Hổ phách"),
        CreateOption("avatar_06", "Xanh biển"),
        CreateOption("avatar_07", "Mèo hồng"),
        CreateOption("avatar_08", "Robot")
    });

    private static readonly Dictionary<string, AvatarOption> PresetLookup =
        Presets.ToDictionary(option => option.AvatarId, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Trả về true nếu AvatarId khớp với một trong các ảnh preset hợp lệ.
    /// </summary>
    public static bool IsValidPresetId(string? avatarId)
    {
        if (string.IsNullOrWhiteSpace(avatarId))
        {
            return false;
        }

        return PresetLookup.ContainsKey(avatarId.Trim());
    }

    /// <summary>
    /// Trả về AvatarOption tương ứng với AvatarId, hoặc trả về DefaultAvatar nếu ID rỗng/không hợp lệ.
    /// </summary>
    public static AvatarOption GetByIdOrDefault(string? avatarId)
    {
        if (!string.IsNullOrWhiteSpace(avatarId) &&
            PresetLookup.TryGetValue(avatarId.Trim(), out AvatarOption? option))
        {
            return option;
        }

        return DefaultAvatar;
    }

    /// <summary>
    /// Chuyển đổi AvatarId thành đường dẫn WPF Pack URI, tự động dùng avatar_default.png khi ID không hợp lệ.
    /// </summary>
    public static string ResolveResourceUri(string? avatarId)
    {
        return GetByIdOrDefault(avatarId).ResourceUri;
    }

    /// <summary>
    /// Chuẩn hóa AvatarId về dạng chuẩn nếu hợp lệ; ngược lại trả về DefaultAvatarId.
    /// </summary>
    public static string NormalizeOrDefault(string? avatarId)
    {
        return GetByIdOrDefault(avatarId).AvatarId;
    }

    private static AvatarOption CreateOption(string avatarId, string displayName)
    {
        return new AvatarOption
        {
            AvatarId = avatarId,
            DisplayName = displayName,
            ResourceUri = $"{ResourceBaseUri}{avatarId}.png"
        };
    }
}
