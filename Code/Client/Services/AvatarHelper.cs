using System.Collections.Concurrent;
using System.IO.Packaging;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace UDM08.Client.Services;

/// <summary>
/// Lớp tiện ích lấy ảnh đại diện theo AvatarId, có bộ nhớ đệm (cache) và tự fallback về avatar_default (TV6 - SCRUM-143).
/// </summary>
public static class AvatarHelper
{
    private static readonly ConcurrentDictionary<string, ImageSource> ImageCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Chuyển AvatarId sang đường dẫn WPF Pack URI hợp lệ (tự fallback avatar_default.png khi rỗng/sai).
    /// </summary>
    public static string ResolveUri(string? avatarId) => AvatarCatalog.ResolveResourceUri(avatarId);

    /// <summary>
    /// Chọn đúng AvatarId của người gửi: ưu tiên mã hợp lệ từ gói tin, sau đó mã từ danh bạ, cuối cùng là mặc định.
    /// </summary>
    public static string ResolveSenderAvatarId(string? senderAvatarId, string? fallbackAvatarId = null)
    {
        if (AvatarCatalog.IsValidPresetId(senderAvatarId))
        {
            return AvatarCatalog.NormalizeOrDefault(senderAvatarId);
        }

        if (AvatarCatalog.IsValidPresetId(fallbackAvatarId))
        {
            return AvatarCatalog.NormalizeOrDefault(fallbackAvatarId);
        }

        return AvatarCatalog.DefaultAvatarId;
    }

    /// <summary>
    /// Tải và cache ImageSource (BitmapImage đã Freeze) từ AvatarId để hiển thị mượt trên danh bạ và bong bóng tin.
    /// </summary>
    public static ImageSource GetAvatarImage(string? avatarId)
    {
        string uri = ResolveUri(avatarId);
        return ImageCache.GetOrAdd(uri, LoadFrozenBitmap);
    }

    private static ImageSource LoadFrozenBitmap(string uriText)
    {
        try
        {
            return CreateFrozenBitmap(uriText);
        }
        catch
        {
            return CreateFrozenBitmap(AvatarCatalog.DefaultAvatar.ResourceUri);
        }
    }

    private static BitmapImage CreateFrozenBitmap(string uriText)
    {
        if (!UriParser.IsKnownScheme("pack"))
        {
            _ = PackUriHelper.UriSchemePack;
        }

        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.UriSource = new Uri(uriText, UriKind.Absolute);
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.EndInit();
        if (bmp.CanFreeze) bmp.Freeze();
        return bmp;
    }
}
