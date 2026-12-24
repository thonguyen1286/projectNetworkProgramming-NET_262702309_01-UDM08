using System.IO;
using System.Net.Sockets;
using System.Text.Json;
using System.Windows.Threading;
using UDM08.Client.Models;
using UDM08.Client.Services;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace UDM08.Client.ViewModels;

public sealed partial class ChatViewModel : IDisposable
{
    private readonly IChatClientService? _client;
    private readonly Dispatcher? _dispatcher;
    private string? _userId;
    private string? _userName;
    private string? _lastSendId;
    private string _networkStatus = string.Empty;
    private string _typingStatus = string.Empty;
    private bool _sending;
    private bool _disposed;

    public ChatViewModel(IChatClientService client, Dispatcher dispatcher) : this(preview: false)
    {
        dispatcher.VerifyAccess();
        _dispatcher = dispatcher;
        _client = client;
        // PacketReceived đã bao gồm các gói được phân loại, chỉ đăng ký một lần.
        client.PacketReceived += OnPacket;
        client.ConnectionLost += OnConnectionLost;
    }

    public string NetworkStatus
    {
        get => _networkStatus;
        private set => SetProperty(ref _networkStatus, value);
    }

    public string TypingStatus
    {
        get => _typingStatus;
        private set => SetProperty(ref _typingStatus, value);
    }

    public Task StartAsync(HelloDto profile)
    {
        NetworkStatus = "Đang chờ máy chủ xác nhận hồ sơ…";
        return TrySendAsync(ChatEnvelope.Create(PacketType.Hello, profile));
    }

    private async Task<bool> SendToServerAsync(string recipientId, string content)
    {
        _sending = true;
        _sendMessageCommand.RaiseCanExecuteChanged();
        var request = new SendMessageDto { RecipientId = recipientId, Content = content };
        var packet = ChatEnvelope.Create(PacketType.SendMessage, request);
        _lastSendId = packet.RequestId;
        NetworkStatus = "Chưa có xác nhận từ máy chủ.";
        try
        {
            return await TrySendAsync(packet);
        }
        finally
        {
            _sending = false;
            if (!_disposed) _sendMessageCommand.RaiseCanExecuteChanged();
        }
    }

    private async Task<bool> TrySendAsync(ChatEnvelope packet)
    {
        if (_client is null || _disposed) return false;
        try
        {
            await _client.SendAsync(packet);
            return !_disposed;
        }
        catch (Exception ex) when (ex is IOException or SocketException or InvalidOperationException
            or ProtocolException or OperationCanceledException)
        {
            if (!_disposed) NetworkStatus = $"Không gửi được dữ liệu. {ex.Message}";
            return false;
        }
    }

    private void OnPacket(ChatEnvelope packet) => PostToUi(() => ApplyPacket(packet));

    private void OnConnectionLost(Exception error) => PostToUi(() => EndSession("Đã mất kết nối."));

    private void PostToUi(Action update)
    {
        if (_dispatcher is null || _dispatcher.HasShutdownStarted) return;
        _dispatcher.InvokeAsync(() =>
        {
            // Cửa sổ có thể đã đóng trong lúc sự kiện còn nằm trong hàng đợi.
            if (_disposed) return;
            try { update(); }
            catch (JsonException) { NetworkStatus = "Dữ liệu từ máy chủ không hợp lệ."; }
        });
    }

    private void ApplyPacket(ChatEnvelope packet)
    {
        switch (packet.Type)
        {
            case PacketType.Welcome when packet.GetPayload<WelcomeDto>() is { } welcome:
                if (string.IsNullOrWhiteSpace(welcome.UserId)) return;
                _userId = welcome.UserId;
                _userName = welcome.DisplayName;
                UpdateContacts(welcome.OnlineUsers);
                NetworkStatus = "Đã kết nối.";
                break;
            case PacketType.UserListChanged when packet.GetPayload<UserListChangedDto>() is { } change:
                if (change.ChangeType == UserListChangeType.Snapshot || change.ChangedUser is null)
                    UpdateContacts(change.OnlineUsers);
                else
                    UpdateContacts([change.ChangedUser], change.ChangeType);
                break;
            case PacketType.MessageReceived when packet.GetPayload<MessageDto>() is { } message:
                ReceiveMessage(message);
                break;
            case PacketType.TypingIndicator when packet.GetPayload<TypingIndicatorDto>() is { } typing:
                if (_userId == typing.RecipientId && SelectedContact?.ContactId == typing.SenderId)
                    TypingStatus = typing.IsTyping ? "Đang nhập…" : string.Empty;
                break;
            case PacketType.MessageAccepted when packet.RequestId == _lastSendId:
                NetworkStatus = "Máy chủ đã nhận tin.";
                break;
            case PacketType.Error:
                NetworkStatus = packet.GetPayload<ErrorDto>()?.Message ?? "Máy chủ báo lỗi.";
                break;
            case PacketType.Goodbye:
                EndSession("Máy chủ đã kết thúc phiên.");
                break;
        }
    }

    private void UpdateContacts(List<UserDto>? users, UserListChangeType change = UserListChangeType.Snapshot)
    {
        if (users is null || _userId is null) return;
        var contacts = _allContacts.ToDictionary(c => c.ContactId);
        var online = change == UserListChangeType.Snapshot
            ? new Dictionary<string, ContactItem>() : contacts;

        foreach (var user in users)
        {
            if (user is null || string.IsNullOrWhiteSpace(user.UserId) || user.UserId == _userId) continue;
            if (!contacts.TryGetValue(user.UserId, out var contact))
                contacts[user.UserId] = contact = new ContactItem { ContactId = user.UserId };

            contact.IsOnline = change != UserListChangeType.Left && user.IsOnline;
            if (!contact.IsOnline)
            {
                online.Remove(contact.ContactId);
                continue;
            }

            contact.DisplayName = user.DisplayName ?? string.Empty;
            contact.AvatarId = user.AvatarId ?? string.Empty;
            online[contact.ContactId] = contact;
        }

        _allContacts.Clear();
        _allContacts.AddRange(online.Values);
        ApplyContactFilter();
        _sendMessageCommand.RaiseCanExecuteChanged();
    }

    private void ReceiveMessage(MessageDto message)
    {
        if (_userId is null || message.RecipientId != _userId || message.SenderId == _userId
            || string.IsNullOrWhiteSpace(message.SenderId) || string.IsNullOrWhiteSpace(message.Content)) return;

        var contact = _allContacts.Find(c => c.ContactId == message.SenderId);
        if (contact is null)
        {
            contact = new ContactItem
            {
                ContactId = message.SenderId, DisplayName = message.SenderName ?? string.Empty,
                AvatarId = message.SenderAvatarId ?? string.Empty, IsOnline = true
            };
            _allContacts.Add(contact);
            ApplyContactFilter();
        }

        HistoryFor(contact.ContactId).Add(new MessageItem
        {
            MessageId = message.MessageId, ContactId = contact.ContactId,
            SenderId = contact.ContactId, SenderName = contact.DisplayName,
            Content = message.Content, SentAtUtc = message.SentAtUtc, IsSentByMe = false
        });
        contact.LastMessagePreview = message.Content;
        if (SelectedContact != contact) contact.UnreadCount++;
        else TypingStatus = string.Empty;
    }

    private void EndSession(string status)
    {
        _userId = null;
        _lastSendId = null;
        NetworkStatus = status;
        TypingStatus = string.Empty;
        foreach (var contact in _allContacts) contact.IsOnline = false;
        _sendMessageCommand.RaiseCanExecuteChanged();
    }

    public void Dispose()
    {
        if (_client is null || _disposed) return;
        _disposed = true;
        _client.PacketReceived -= OnPacket;
        _client.ConnectionLost -= OnConnectionLost;
    }
}
