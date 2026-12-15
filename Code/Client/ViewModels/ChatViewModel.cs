using System.Collections.ObjectModel;
using System.Windows.Input;
using UDM08.Client.Models;

namespace UDM08.Client.ViewModels;

/// <summary>
/// ViewModel for the main chat screen (Week 1 local mock data implementation).
/// </summary>
public sealed class ChatViewModel : ViewModelBase
{
    private const string CurrentUserId = "me";
    private const string CurrentUserName = "Bạn";

    private readonly Dictionary<string, ObservableCollection<MessageItem>> _messageHistories = new();
    private readonly RelayCommand _sendMessageCommand;

    private ContactItem? _selectedContact;
    private ObservableCollection<MessageItem> _currentMessages = new();
    private string _draftMessage = string.Empty;

    public ChatViewModel()
    {
        Contacts = new ObservableCollection<ContactItem>();
        _sendMessageCommand = new RelayCommand(_ => SendMessage(), _ => CanSendMessage());

        InitializeMockData();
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

    public ICommand SendMessageCommand => _sendMessageCommand;

    private bool CanSendMessage()
    {
        return SelectedContact is not null && !string.IsNullOrWhiteSpace(DraftMessage);
    }

    private void SendMessage()
    {
        if (SelectedContact is null)
        {
            return;
        }

        string trimmed = DraftMessage.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return;
        }

        var message = new MessageItem
        {
            MessageId = Guid.NewGuid().ToString("N"),
            ContactId = SelectedContact.ContactId,
            SenderId = CurrentUserId,
            SenderName = CurrentUserName,
            Content = trimmed,
            SentAt = DateTimeOffset.Now,
            IsSentByMe = true
        };

        CurrentMessages.Add(message);
        SelectedContact.LastMessagePreview = trimmed;
        DraftMessage = string.Empty;
    }

    private void LoadMessagesForSelectedContact()
    {
        if (SelectedContact is null)
        {
            CurrentMessages = new ObservableCollection<MessageItem>();
            return;
        }

        if (!_messageHistories.TryGetValue(SelectedContact.ContactId, out ObservableCollection<MessageItem>? history))
        {
            history = new ObservableCollection<MessageItem>();
            _messageHistories[SelectedContact.ContactId] = history;
        }

        CurrentMessages = history;
        SelectedContact.UnreadCount = 0;
    }

    private void InitializeMockData()
    {
        DateTimeOffset now = DateTimeOffset.Now;

        var mockConversations = new (ContactItem Contact, MessageItem[] Messages)[]
        {
            (
                new ContactItem
                {
                    ContactId = "user-01",
                    DisplayName = "Nguyễn Thọ",
                    AvatarUrl = "https://api.dicebear.com/7.x/avataaars/svg?seed=MinhAnh",
                    IsOnline = true,
                    UnreadCount = 0
                },
                new[]
                {
                    CreateMockMessage("user-01", "user-01", "Nguyễn Thọ", "Chào bạn, tuần này nhóm mình làm phần layout WPF đúng không?", now.AddMinutes(-52), false),
                    CreateMockMessage("user-01", CurrentUserId, CurrentUserName, "Đúng rồi, mình đang dựng ChatViewModel với dữ liệu mẫu trước.", now.AddMinutes(-49), true),
                    CreateMockMessage("user-01", "user-01", "Nguyễn Thọ", "Nhớ thêm trường AvatarUrl với IsOnline để tuần sau nối avatar nhé.", now.AddMinutes(-45), false),
                    CreateMockMessage("user-01", CurrentUserId, CurrentUserName, "Ok luôn, mình đã chừa sẵn AvatarUrl, IsOnline và UnreadCount rồi.", now.AddMinutes(-40), true),
                    CreateMockMessage("user-01", "user-01", "Nguyễn Thọ", "Tuyệt vời, xong thì đẩy lên branch cho mọi người review nha.", now.AddMinutes(-35), false)
                }
            ),
            (
                new ContactItem
                {
                    ContactId = "user-02",
                    DisplayName = "Thái Châu",
                    AvatarUrl = "https://api.dicebear.com/7.x/avataaars/svg?seed=QuocBao",
                    IsOnline = true,
                    UnreadCount = 2
                },
                new[]
                {
                    CreateMockMessage("user-02", CurrentUserId, CurrentUserName, "Bảo ơi, phần socket client bên bạn tới đâu rồi?", now.AddHours(-2).AddMinutes(-15), true),
                    CreateMockMessage("user-02", "user-02", "Thái Châu", "Mình đang test bắt tay kết nối với server của TV2.", now.AddHours(-2).AddMinutes(-10), false),
                    CreateMockMessage("user-02", CurrentUserId, CurrentUserName, "Tuần 1 mình chạy local mock trước, tuần sau ghép TCP vào ViewModel nhé.", now.AddHours(-2).AddMinutes(-5), true),
                    CreateMockMessage("user-02", "user-02", "Thái Châu", "Ok, có gì mình gửi interface service qua để bạn inject.", now.AddHours(-1).AddMinutes(-50), false)
                }
            ),
            (
                new ContactItem
                {
                    ContactId = "user-03",
                    DisplayName = "Trương Hậu",
                    AvatarUrl = "https://api.dicebear.com/7.x/avataaars/svg?seed=ThaoVy",
                    IsOnline = false,
                    UnreadCount = 0
                },
                new[]
                {
                    CreateMockMessage("user-03", "user-03", "Trương Hậu", "File UDM08.Shared đã có DTO rồi đó, bạn xem qua chưa?", now.AddHours(-5).AddMinutes(-20), false),
                    CreateMockMessage("user-03", CurrentUserId, CurrentUserName, "Mình xem rồi, có UserDto với MessageDto khá rõ ràng.", now.AddHours(-5).AddMinutes(-14), true),
                    CreateMockMessage("user-03", "user-03", "Trương Hậu", "Nhớ đừng sửa file nào trong Shared với Tests nha.", now.AddHours(-5).AddMinutes(-10), false),
                    CreateMockMessage("user-03", CurrentUserId, CurrentUserName, "Mình nắm rõ quy tắc đó rồi, chỉ code trong Client thôi.", now.AddHours(-5).AddMinutes(-3), true),
                    CreateMockMessage("user-03", "user-03", "Trương Hậu", "Ok, chiều nay họp nhanh 15 phút kiểm tra tiến độ nhé.", now.AddHours(-4).AddMinutes(-55), false)
                }
            ),
            (
                new ContactItem
                {
                    ContactId = "user-04",
                    DisplayName = "Phạm Hoàng Nam",
                    AvatarUrl = "https://api.dicebear.com/7.x/avataaars/svg?seed=HoangNam",
                    IsOnline = true,
                    UnreadCount = 1
                },
                new[]
                {
                    CreateMockMessage("user-04", CurrentUserId, CurrentUserName, "Nam ơi, bạn check giúp mình màu bubble tin nhắn gửi đi nhé.", now.AddDays(-1).AddMinutes(-30), true),
                    CreateMockMessage("user-04", "user-04", "Phạm Hoàng Nam", "Mình thấy dùng tông xanh dương cho tin mình gửi và xám nhạt cho tin đến là dễ nhìn nhất.", now.AddDays(-1).AddMinutes(-25), false),
                    CreateMockMessage("user-04", CurrentUserId, CurrentUserName, "Chuẩn luôn, để mình căn lề phải cho tin mình gửi.", now.AddDays(-1).AddMinutes(-20), true),
                    CreateMockMessage("user-04", "user-04", "Phạm Hoàng Nam", "Ok, nhớ thêm cả giờ gửi nhỏ bên dưới mỗi tin nhắn nha.", now.AddDays(-1).AddMinutes(-15), false)
                }
            ),
            (
                new ContactItem
                {
                    ContactId = "user-05",
                    DisplayName = "Đinh Hồ Duy Anh",
                    AvatarUrl = "https://api.dicebear.com/7.x/avataaars/svg?seed=KhanhLinh",
                    IsOnline = false,
                    UnreadCount = 3
                },
                new[]
                {
                    CreateMockMessage("user-05", "user-05", "Đinh Hồ Duy Anh", "Tối nay bạn có online test thử luồng chuyển qua lại giữa các contact không?", now.AddDays(-2).AddMinutes(-45), false),
                    CreateMockMessage("user-05", CurrentUserId, CurrentUserName, "Có nha, mình đang test giữ lịch sử riêng theo ContactId.", now.AddDays(-2).AddMinutes(-40), true),
                    CreateMockMessage("user-05", "user-05", "Đinh Hồ Duy Anh", "Gửi thử tin mới xong chuyển sang người khác rồi quay lại xem còn không nhé.", now.AddDays(-2).AddMinutes(-36), false),
                    CreateMockMessage("user-05", CurrentUserId, CurrentUserName, "Mình lưu trong Dictionary theo ContactId nên chuyển qua lại vẫn giữ nguyên.", now.AddDays(-2).AddMinutes(-30), true),
                    CreateMockMessage("user-05", "user-05", "Đinh Hồ Duy Anh", "Quá ổn, vậy xong sớm rồi đó!", now.AddDays(-2).AddMinutes(-25), false)
                }
            )
        };

        foreach ((ContactItem contact, MessageItem[] messages) in mockConversations)
        {
            var history = new ObservableCollection<MessageItem>(messages);
            _messageHistories[contact.ContactId] = history;

            if (messages.Length > 0)
            {
                contact.LastMessagePreview = messages[^1].Content;
            }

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
        DateTimeOffset sentAt,
        bool isSentByMe)
    {
        return new MessageItem
        {
            MessageId = Guid.NewGuid().ToString("N"),
            ContactId = contactId,
            SenderId = senderId,
            SenderName = senderName,
            Content = content,
            SentAt = sentAt,
            IsSentByMe = isSentByMe
        };
    }
}
