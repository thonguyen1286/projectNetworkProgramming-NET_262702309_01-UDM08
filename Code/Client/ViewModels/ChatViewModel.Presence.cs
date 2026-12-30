using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;

namespace UDM08.Client.ViewModels;

/// <summary>
/// Cập nhật danh bạ online theo thời gian thực khi nhận UserListChanged và đếm số người online (TV6 - SCRUM-140, SCRUM-141).
/// </summary>
public sealed partial class ChatViewModel
{
    public int OnlineContactsCount => _allContacts.Count(c => c.IsOnline);

    public string OnlineCountText => $"{OnlineContactsCount} online";

    public bool HasNoContacts => Contacts.Count == 0;

    /// <summary>
    /// Áp dụng gói UserListChanged (Snapshot / Joined / Left) lên danh bạ mà không nhân đôi người dùng.
    /// </summary>
    public void ApplyUserListChanged(UserListChangedDto? change)
    {
        if (change is null || _userId is null)
        {
            return;
        }

        if (change.ChangeType == UserListChangeType.Snapshot || change.ChangedUser is null)
        {
            UpdateContacts(change.OnlineUsers, UserListChangeType.Snapshot);
        }
        else
        {
            if (change.ChangeType == UserListChangeType.Left &&
                SelectedContact?.ContactId == change.ChangedUser.UserId)
            {
                TypingStatus = string.Empty;
            }

            UpdateContacts([change.ChangedUser], change.ChangeType);
        }

        NotifyPresenceCounts();
    }

    private void NotifyPresenceCounts()
    {
        OnPropertyChanged(nameof(OnlineContactsCount));
        OnPropertyChanged(nameof(OnlineCountText));
        OnPropertyChanged(nameof(HasNoContacts));
    }
}
