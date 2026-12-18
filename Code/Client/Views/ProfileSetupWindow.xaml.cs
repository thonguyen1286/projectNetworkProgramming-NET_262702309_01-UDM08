using System.Windows;
using UDM08.Client.ViewModels;
using UDM08.Shared.DTOs;

namespace UDM08.Client.Views;

/// <summary>
/// Cửa sổ bọc ProfileSetupView giúp kiểm thử độc lập màn hình chọn tên và Avatar.
/// </summary>
public partial class ProfileSetupWindow : Window
{
    public ProfileSetupWindow()
    {
        InitializeComponent();

        var viewModel = new ProfileSetupViewModel();
        viewModel.ProfileConfirmed += OnProfileConfirmed;
        DataContext = viewModel;
    }

    /// <summary>
    /// Kết quả HelloDto sau khi người dùng bấm Xác nhận hồ sơ (dùng khi mở dạng hộp thoại).
    /// </summary>
    public HelloDto? ConfirmedProfile { get; private set; }

    private void OnProfileConfirmed(object? sender, HelloDto hello)
    {
        ConfirmedProfile = hello;
    }
}
