using System.Globalization;
using System.Windows.Data;
using UDM08.Client.Services;

namespace UDM08.Client.Converters;

/// <summary>
/// Chuyển đổi mã AvatarId (string) sang ImageSource thông qua AvatarHelper (tự động fallback khi ID sai).
/// </summary>
public sealed class AvatarIdToImageSourceConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return AvatarHelper.GetAvatarImage(value as string);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}
