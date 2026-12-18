using System.Windows.Controls;

namespace UDM08.Client.Views;

/// <summary>
/// Giao diện UserControl cho phép nhập tên hiển thị và chọn Avatar preset.
/// Có thể nhúng trực tiếp vào luồng kết nối của TV4 hoặc cửa sổ ProfileSetupWindow.
/// </summary>
public partial class ProfileSetupView : UserControl
{
    public ProfileSetupView()
    {
        InitializeComponent();
    }
}
