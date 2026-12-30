namespace UDM08.Client.ViewModels;

/// <summary>
/// Thuộc tính hỗ trợ hiển thị số lượng người dùng đang online và trạng thái rỗng cho ContactListView (TV6 - SCRUM-140).
/// </summary>
public sealed partial class ChatViewModel
{
    public int OnlineContactsCount => _allContacts.Count(c => c.IsOnline);

    public string OnlineCountText => $"{OnlineContactsCount} online";

    public bool HasNoContacts => Contacts.Count == 0;

    private void NotifyPresenceCounts()
    {
        OnPropertyChanged(nameof(OnlineContactsCount));
        OnPropertyChanged(nameof(OnlineCountText));
        OnPropertyChanged(nameof(HasNoContacts));
    }
}
