using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace UDM08.Client.Models;

/// <summary>
/// Represents a recipient/contact item displayed in the left sidebar.
/// </summary>
public sealed class ContactItem : INotifyPropertyChanged
{
    private string _displayName = string.Empty;
    private string _avatarId = string.Empty;
    private bool _isOnline;
    private int _unreadCount;
    private string _lastMessagePreview = string.Empty;

    public string ContactId { get; init; } = string.Empty;

    public string DisplayName
    {
        get => _displayName;
        set
        {
            if (SetProperty(ref _displayName, value))
            {
                OnPropertyChanged(nameof(AvatarInitial));
            }
        }
    }

    public string AvatarId
    {
        get => _avatarId;
        set => SetProperty(ref _avatarId, value);
    }

    public string AvatarInitial
    {
        get
        {
            if (string.IsNullOrWhiteSpace(DisplayName))
            {
                return "?";
            }

            return char.ToUpperInvariant(DisplayName.Trim()[0]).ToString();
        }
    }

    public bool IsOnline
    {
        get => _isOnline;
        set => SetProperty(ref _isOnline, value);
    }

    public int UnreadCount
    {
        get => _unreadCount;
        set
        {
            if (SetProperty(ref _unreadCount, value))
            {
                OnPropertyChanged(nameof(HasUnread));
            }
        }
    }

    public bool HasUnread => UnreadCount > 0;

    public string LastMessagePreview
    {
        get => _lastMessagePreview;
        set => SetProperty(ref _lastMessagePreview, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
