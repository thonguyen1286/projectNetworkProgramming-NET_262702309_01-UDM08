using System.Globalization;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using UDM08.Client.Services;

namespace UDM08.Client.Converters;

/// <summary>
/// Chuyển đổi mã AvatarId (string) sang BitmapImage từ WPF Resource,
/// tự động trả về ảnh dự phòng (avatar_default.png) khi ID rỗng hoặc không hợp lệ.
/// </summary>
public sealed class AvatarIdToImageSourceConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string? avatarId = value as string;
        string uriText = AvatarCatalog.ResolveResourceUri(avatarId);

        try
        {
            return new BitmapImage(new Uri(uriText, UriKind.Absolute));
        }
        catch
        {
            return new BitmapImage(new Uri(AvatarCatalog.DefaultAvatar.ResourceUri, UriKind.Absolute));
        }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}
