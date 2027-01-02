using System.Collections.ObjectModel;
using System.Windows.Input;
using UDM08.Client.Models;

namespace UDM08.Client.ViewModels;

/// <summary>
/// Màn hình trò chuyện dùng dữ liệu mẫu khi xem trước và dữ liệu TCP khi kết nối.
/// </summary>
public sealed partial class ChatViewModel : ViewModelBase
{
    private const string CurrentUserId = "me";
    private const string CurrentUserName = "Bạn";

    private readonly List<ContactItem> _allContacts = new();
    private readonly Dictionary<string, ObservableCollection<MessageItem>> _messageHistories = new();
    private readonly RelayCommand _sendMessageCommand;

    private ContactItem? _selectedContact;
    private ObservableCollection<MessageItem> _currentMessages = new();
    private string _draftMessage = string.Empty;
    private string _searchText = string.Empty;
    private bool _isConnected = true;

    public ChatViewModel() : this(preview: true) { }

    private ChatViewModel(bool preview)
    {
        Contacts = new ObservableCollection<ContactItem>();
        Contacts.CollectionChanged += (_, _) => NotifyPresenceCounts();
        _sendMessageCommand = new RelayCommand(async _ => await SendMessageAsync(), _ => CanSendMessage());

        if (preview)
        {
            _userAvatarId = "avatar_06";
            InitializeMockData();
        }
    }

    public ObservableCollection<ContactItem> Contacts { get; }

    public ContactItem? SelectedContact
    {
        get => _selectedContact;
        set
        {
            if (!SetProperty(ref _selectedContact, value))
            {
                return;
            }

            TypingStatus = string.Empty;
            LoadMessagesForSelectedContact();
            _sendMessageCommand.RaiseCanExecuteChanged();
        }
    }

    public ObservableCollection<MessageItem> CurrentMessages
    {
        get => _currentMessages;
        private set => SetProperty(ref _currentMessages, value);
    }

    public string DraftMessage
    {
        get => _draftMessage;
        set
        {
            if (SetProperty(ref _draftMessage, value))
            {
                _sendMessageCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                ApplyContactFilter();
            }
        }
    }

    public bool IsConnected
    {
        get => _isConnected;
        private set
        {
            if (SetProperty(ref _isConnected, value))
            {
                _sendMessageCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public ICommand SendMessageCommand => _sendMessageCommand;

    private void ApplyContactFilter()
    {
        ContactItem? previousSelection = SelectedContact;
        string query = SearchText.Trim();

        IEnumerable<ContactItem> filtered = string.IsNullOrEmpty(query)
            ? _allContacts
            : _allContacts.Where(c => c.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase));

        Contacts.Clear();
        foreach (ContactItem contact in filtered)
        {
            Contacts.Add(contact);
        }

        SelectedContact = previousSelection is not null && Contacts.Contains(previousSelection)
            ? previousSelection : null;
    }

    private bool CanSendMessage()
    {
        return IsConnected
            && SelectedContact is not null
            && !string.IsNullOrWhiteSpace(DraftMessage)
            && (_client is null || (_client.IsConnected && _userId != null && SelectedContact.IsOnline && !_disposed));
    }

    private async Task SendMessageAsync()
    {
        if (!CanSendMessage() || SelectedContact is not { } contact) return;

        string trimmed = DraftMessage.Trim();

        var message = new MessageItem
        {
            MessageId = Guid.NewGuid().ToString("N"),
            ContactId = contact.ContactId,
            SenderId = _userId ?? CurrentUserId,
            SenderName = _userName ?? CurrentUserName,
            SenderAvatarId = _userAvatarId,
            Content = trimmed,
            SentAtUtc = DateTimeOffset.UtcNow,
            IsSentByMe = true,
            DeliveryStatus = _client is null ? "Server đã nhận" : "Đang gửi"
        };

        CurrentMessages.Add(message);
        contact.LastMessagePreview = trimmed;
        DraftMessage = string.Empty;
        if (_client != null) await SendToServerAsync(message);
    }

    private void LoadMessagesForSelectedContact()
    {
        if (SelectedContact is null)
        {
            CurrentMessages = new ObservableCollection<MessageItem>();
            return;
        }

        CurrentMessages = HistoryFor(SelectedContact.ContactId);
        SelectedContact.UnreadCount = 0;
    }

    private ObservableCollection<MessageItem> HistoryFor(string contactId)
    {
        if (!_messageHistories.TryGetValue(contactId, out var history))
            _messageHistories[contactId] = history = new ObservableCollection<MessageItem>();
        return history;
    }

    private void InitializeMockData()
    {
        DateTimeOffset nowUtc = DateTimeOffset.UtcNow;

        var mockConversations = new (ContactItem Contact, MessageItem[] Messages)[]
        {
            (
                new ContactItem
                {
                    ContactId = "user-01",
                    DisplayName = "Nguyễn Thọ",
                    AvatarId = "avatar_01",
                    IsOnline = true,
                    UnreadCount = 0
                },
                new[]
                {
                    CreateMockMessage("user-01", "user-01", "Nguyễn Thọ", "Chào bạn, tuần này nhóm mình làm phần layout WPF đúng không?", nowUtc.AddMinutes(-52), false),
                    CreateMockMessage("user-01", CurrentUserId, CurrentUserName, "Đúng rồi, mình đang dựng ChatViewModel với dữ liệu mẫu trước.", nowUtc.AddMinutes(-49), true),
                    CreateMockMessage("user-01", "user-01", "Nguyễn Thọ", "Nhớ thêm trường AvatarId với IsOnline để tuần sau nối avatar nhé.", nowUtc.AddMinutes(-45), false),
                    CreateMockMessage("user-01", CurrentUserId, CurrentUserName, "Ok luôn, mình đã chừa sẵn AvatarId, IsOnline và UnreadCount rồi.", nowUtc.AddMinutes(-40), true),
                    CreateMockMessage("user-01", "user-01", "Nguyễn Thọ", "Tuyệt vời, xong thì đẩy lên branch cho mọi người review nha.", nowUtc.AddMinutes(-35), false)
                }
            ),
            (
                new ContactItem
                {
                    ContactId = "user-02",
                    DisplayName = "Thái Châu",
                    AvatarId = "avatar_02",
                    IsOnline = true,
                    UnreadCount = 2
                },
                new[]
                {
                    CreateMockMessage("user-02", CurrentUserId, CurrentUserName, "Bảo ơi, phần socket client bên bạn tới đâu rồi?", nowUtc.AddHours(-2).AddMinutes(-15), true),
                    CreateMockMessage("user-02", "user-02", "Thái Châu", "Mình đang test bắt tay kết nối với server của TV2.", nowUtc.AddHours(-2).AddMinutes(-10), false),
                    CreateMockMessage("user-02", CurrentUserId, CurrentUserName, "Tuần 1 mình chạy local mock trước, tuần sau ghép TCP vào ViewModel nhé.", nowUtc.AddHours(-2).AddMinutes(-5), true),
                    CreateMockMessage("user-02", "user-02", "Thái Châu", "Ok, có gì mình gửi interface service qua để bạn inject.", nowUtc.AddHours(-1).AddMinutes(-50), false)
                }
            ),
            (
                new ContactItem
                {
                    ContactId = "user-03",
                    DisplayName = "Trương Hậu",
                    AvatarId = "avatar_03",
                    IsOnline = false,
                    UnreadCount = 0
                },
                new[]
                {
                    CreateMockMessage("user-03", "user-03", "Trương Hậu", "File UDM08.Shared đã có DTO rồi đó, bạn xem qua chưa?", nowUtc.AddHours(-5).AddMinutes(-20), false),
                    CreateMockMessage("user-03", CurrentUserId, CurrentUserName, "Mình xem rồi, có UserDto với MessageDto khá rõ ràng.", nowUtc.AddHours(-5).AddMinutes(-14), true),
                    CreateMockMessage("user-03", "user-03", "Trương Hậu", "Nhớ đừng sửa file nào trong Shared với Tests nha.", nowUtc.AddHours(-5).AddMinutes(-10), false),
                    CreateMockMessage("user-03", CurrentUserId, CurrentUserName, "Mình nắm rõ quy tắc đó rồi, chỉ code trong Client thôi.", nowUtc.AddHours(-5).AddMinutes(-3), true),
                    CreateMockMessage("user-03", "user-03", "Trương Hậu", "Ok, chiều nay họp nhanh 15 phút kiểm tra tiến độ nhé.", nowUtc.AddHours(-4).AddMinutes(-55), false)
                }
            ),
            (
                new ContactItem
                {
                    ContactId = "user-04",
                    DisplayName = "Phạm Hoàng Nam",
                    AvatarId = "avatar_04",
                    IsOnline = true,
                    UnreadCount = 1
                },
                new[]
                {
                    CreateMockMessage("user-04", CurrentUserId, CurrentUserName, "Nam ơi, bạn check giúp mình màu bubble tin nhắn gửi đi nhé.", nowUtc.AddDays(-1).AddMinutes(-30), true),
                    CreateMockMessage("user-04", "user-04", "Phạm Hoàng Nam", "Mình thấy dùng tông xanh dương cho tin mình gửi và xám nhạt cho tin đến là dễ nhìn nhất.", nowUtc.AddDays(-1).AddMinutes(-25), false),
                    CreateMockMessage("user-04", CurrentUserId, CurrentUserName, "Chuẩn luôn, để mình căn lề phải cho tin mình gửi.", nowUtc.AddDays(-1).AddMinutes(-20), true),
                    CreateMockMessage("user-04", "user-04", "Phạm Hoàng Nam", "Ok, nhớ thêm cả giờ gửi nhỏ bên dưới mỗi tin nhắn nha.", nowUtc.AddDays(-1).AddMinutes(-15), false)
                }
            ),
            (
                new ContactItem
                {
                    ContactId = "user-05",
                    DisplayName = "Đinh Hồ Duy Anh",
                    AvatarId = "avatar_05",
                    IsOnline = false,
                    UnreadCount = 3
                },
                new[]
                {
                    CreateMockMessage("user-05", "user-05", "Đinh Hồ Duy Anh", "Tối nay bạn có online test thử luồng chuyển qua lại giữa các contact không?", nowUtc.AddDays(-2).AddMinutes(-45), false),
                    CreateMockMessage("user-05", CurrentUserId, CurrentUserName, "Có nha, mình đang test giữ lịch sử riêng theo ContactId.", nowUtc.AddDays(-2).AddMinutes(-40), true),
                    CreateMockMessage("user-05", "user-05", "Đinh Hồ Duy Anh", "Gửi thử tin mới xong chuyển sang người khác rồi quay lại xem còn không nhé.", nowUtc.AddDays(-2).AddMinutes(-36), false),
                    CreateMockMessage("user-05", CurrentUserId, CurrentUserName, "Mình lưu trong Dictionary theo ContactId nên chuyển qua lại vẫn giữ nguyên.", nowUtc.AddDays(-2).AddMinutes(-30), true),
                    CreateMockMessage("user-05", "user-05", "Đinh Hồ Duy Anh", "Quá ổn, vậy xong sớm rồi đó!", nowUtc.AddDays(-2).AddMinutes(-25), false)
                }
            )
        };

        foreach ((ContactItem contact, MessageItem[] messages) in mockConversations)
        {
            var history = new ObservableCollection<MessageItem>(messages.Select(msg => new MessageItem
            {
                MessageId = msg.MessageId,
                ContactId = msg.ContactId,
                SenderId = msg.SenderId,
                SenderName = msg.SenderName,
                SenderAvatarId = msg.IsSentByMe ? _userAvatarId : contact.AvatarId,
                Content = msg.Content,
                SentAtUtc = msg.SentAtUtc,
                IsSentByMe = msg.IsSentByMe
            }));
            _messageHistories[contact.ContactId] = history;

            if (messages.Length > 0)
            {
                contact.LastMessagePreview = messages[^1].Content;
            }

            _allContacts.Add(contact);
            Contacts.Add(contact);
        }

        if (Contacts.Count > 0)
        {
            SelectedContact = Contacts[0];
        }
    }

    private static MessageItem CreateMockMessage(
        string contactId,
        string senderId,
        string senderName,
        string content,
        DateTimeOffset sentAtUtc,
        bool isSentByMe)
    {
        return new MessageItem
        {
            MessageId = Guid.NewGuid().ToString("N"),
            ContactId = contactId,
            SenderId = senderId,
            SenderName = senderName,
            Content = content,
            SentAtUtc = sentAtUtc,
            IsSentByMe = isSentByMe
        };
    }
}
