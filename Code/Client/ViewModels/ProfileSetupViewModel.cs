using System.Collections.ObjectModel;
using System.Windows.Input;
using UDM08.Client.Models;
using UDM08.Client.Services;
using UDM08.Shared.DTOs;
using UDM08.Shared.Protocol;

namespace UDM08.Client.ViewModels;

/// <summary>
/// ViewModel cho màn hình nhập tên hiển thị và chọn ảnh đại diện (Avatar preset).
/// Ở Tuần 1 sử dụng dữ liệu mẫu nội bộ để kiểm thử chọn Avatar và danh bạ mà chưa cần TV4.
/// </summary>
public sealed class ProfileSetupViewModel : ViewModelBase
{
    private readonly RelayCommand _confirmProfileCommand;
    private readonly RelayCommand _selectAvatarCommand;

    private string _displayName = string.Empty;
    private AvatarOption? _selectedAvatar;
    private string _validationMessage = string.Empty;
    private string _statusMessage = string.Empty;

    public ProfileSetupViewModel()
    {
        AvatarOptions = AvatarCatalog.Presets;
        _selectedAvatar = AvatarOptions.Count > 0 ? AvatarOptions[0] : AvatarCatalog.DefaultAvatar;

        MockContacts = new ObservableCollection<ContactItem>();
        InitializeMockContacts();

        _confirmProfileCommand = new RelayCommand(_ => ConfirmProfile(), _ => CanConfirmProfile());
        _selectAvatarCommand = new RelayCommand(param =>
        {
            if (param is AvatarOption option)
            {
                SelectedAvatar = option;
            }
        });
    }

    /// <summary>
    /// Sự kiện phát ra khi người dùng xác nhận hồ sơ, trả về HelloDto sẵn sàng gửi sang TV4.
    /// </summary>
    public event EventHandler<HelloDto>? ProfileConfirmed;

    /// <summary>
    /// Danh sách ảnh Avatar preset được đóng gói sẵn trong ứng dụng.
    /// </summary>
    public IReadOnlyList<AvatarOption> AvatarOptions { get; }

    /// <summary>
    /// Danh sách liên hệ mẫu dùng để kiểm thử hiển thị Avatar (bao gồm cả trường hợp ID không hợp lệ).
    /// </summary>
    public ObservableCollection<ContactItem> MockContacts { get; }

    /// <summary>
    /// Độ dài tối đa cho phép của tên hiển thị (đồng bộ từ UDM08.Shared).
    /// </summary>
    public int MaxDisplayNameLength => ProtocolConstants.MaxDisplayNameLength;

    /// <summary>
    /// Tên hiển thị người dùng đang nhập.
    /// </summary>
    public string DisplayName
    {
        get => _displayName;
        set
        {
            if (!SetProperty(ref _displayName, value ?? string.Empty))
            {
                return;
            }

            OnPropertyChanged(nameof(CharacterCountText));
            OnPropertyChanged(nameof(PreviewDisplayName));

            // Xóa thông báo lỗi/trạng thái cũ khi người dùng bắt đầu nhập lại.
            ValidationMessage = string.Empty;
            StatusMessage = string.Empty;
            _confirmProfileCommand.RaiseCanExecuteChanged();
        }
    }

    /// <summary>
    /// Avatar đang được người dùng chọn trên lưới.
    /// </summary>
    public AvatarOption? SelectedAvatar
    {
        get => _selectedAvatar;
        set
        {
            if (!SetProperty(ref _selectedAvatar, value))
            {
                return;
            }

            OnPropertyChanged(nameof(SelectedAvatarId));
            OnPropertyChanged(nameof(PreviewAvatarUri));
            OnPropertyChanged(nameof(SelectedAvatarLabel));

            StatusMessage = string.Empty;
            _confirmProfileCommand.RaiseCanExecuteChanged();
        }
    }

    /// <summary>
    /// Mã AvatarId đang chọn (tự động dùng mã mặc định nếu chưa chọn).
    /// </summary>
    public string SelectedAvatarId => SelectedAvatar?.AvatarId ?? AvatarCatalog.DefaultAvatarId;

    /// <summary>
    /// Tên gợi nhớ của Avatar đang chọn.
    /// </summary>
    public string SelectedAvatarLabel => SelectedAvatar?.DisplayName ?? AvatarCatalog.DefaultAvatar.DisplayName;

    /// <summary>
    /// Đường dẫn WPF Pack URI dùng cho khung xem trước Avatar (có fallback khi ID không hợp lệ).
    /// </summary>
    public string PreviewAvatarUri => AvatarCatalog.ResolveResourceUri(SelectedAvatar?.AvatarId);

    /// <summary>
    /// Tên hiển thị ở khung xem trước.
    /// </summary>
    public string PreviewDisplayName =>
        string.IsNullOrWhiteSpace(DisplayName) ? "Tên hiển thị của bạn" : DisplayName.Trim();

    /// <summary>
    /// Chuỗi đếm số ký tự đã nhập (ví dụ: 9/32).
    /// </summary>
    public string CharacterCountText => $"{DisplayName.Trim().Length}/{MaxDisplayNameLength}";

    /// <summary>
    /// Thông báo lỗi kiểm tra dữ liệu (sẽ nối ProfileValidator đầy đủ ở SCRUM-133).
    /// </summary>
    public string ValidationMessage
    {
        get => _validationMessage;
        private set
        {
            if (SetProperty(ref _validationMessage, value))
            {
                OnPropertyChanged(nameof(HasValidationMessage));
            }
        }
    }

    public bool HasValidationMessage => !string.IsNullOrWhiteSpace(ValidationMessage);

    /// <summary>
    /// Thông báo trạng thái sau khi xác nhận hồ sơ thành công (dùng khi test độc lập Tuần 1).
    /// </summary>
    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (SetProperty(ref _statusMessage, value))
            {
                OnPropertyChanged(nameof(HasStatusMessage));
            }
        }
    }

    public bool HasStatusMessage => !string.IsNullOrWhiteSpace(StatusMessage);

    public ICommand ConfirmProfileCommand => _confirmProfileCommand;

    public ICommand SelectAvatarCommand => _selectAvatarCommand;

    private bool CanConfirmProfile()
    {
        return !string.IsNullOrWhiteSpace(DisplayName) && SelectedAvatar is not null;
    }

    private void ConfirmProfile()
    {
        string trimmedName = DisplayName.Trim();
        if (string.IsNullOrEmpty(trimmedName))
        {
            ValidationMessage = "Vui lòng nhập tên hiển thị.";
            return;
        }

        string resolvedAvatarId = AvatarCatalog.NormalizeOrDefault(SelectedAvatar?.AvatarId);

        var hello = new HelloDto
        {
            DisplayName = trimmedName,
            AvatarId = resolvedAvatarId
        };

        ValidationMessage = string.Empty;
        StatusMessage = $"Đã chọn hồ sơ: {hello.DisplayName} ({hello.AvatarId})";
        ProfileConfirmed?.Invoke(this, hello);
    }

    private void InitializeMockContacts()
    {
        MockContacts.Add(new ContactItem
        {
            ContactId = "user-01",
            DisplayName = "Nguyễn Thọ",
            AvatarId = "avatar_01",
            IsOnline = true
        });

        MockContacts.Add(new ContactItem
        {
            ContactId = "user-02",
            DisplayName = "Thái Châu",
            AvatarId = "avatar_02",
            IsOnline = true
        });

        MockContacts.Add(new ContactItem
        {
            ContactId = "user-03",
            DisplayName = "Trương Hậu",
            AvatarId = "avatar_08",
            IsOnline = false
        });

        // Mục mẫu cố tình dùng AvatarId không hợp lệ để kiểm chứng cơ chế ảnh dự phòng (avatar_default.png).
        MockContacts.Add(new ContactItem
        {
            ContactId = "user-fallback",
            DisplayName = "Khách (ID lỗi - test fallback)",
            AvatarId = "avatar_khong_ton_tai",
            IsOnline = true
        });
    }
}
