using System.Windows;
using System.Windows.Controls;
using UDM08.Client.Services;

namespace UDM08.Client.Views;

/// <summary>Bảng chọn Emoji Unicode chia nhóm, phát sự kiện EmojiSelected khi chọn (TV6 - SCRUM-144).</summary>
public partial class EmojiPickerView : UserControl
{
    public EmojiPickerView()
    {
        InitializeComponent();
        CategoryTabs.ItemsSource = EmojiCatalog.Categories;
    }

    /// <summary>Sự kiện phát ra chuỗi Emoji Unicode vừa được người dùng chọn.</summary>
    public event Action<string>? EmojiSelected;

    private void EmojiButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Content: string emoji } && !string.IsNullOrEmpty(emoji))
            EmojiSelected?.Invoke(emoji);
    }
}
