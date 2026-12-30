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
    private string _userAvatarId = string.Empty;
    private string? _helloId;
    private MessageItem? _latestSend;
    private string _networkStatus = string.Empty;
    private string _typingStatus = string.Empty;
    private bool _disposed;

    public ChatViewModel(IChatClientService client, Dispatcher dispatcher) : this(preview: false)
    {
        dispatcher.VerifyAccess();
        _dispatcher = dispatcher;
        _client = client;
        _isConnected = client.IsConnected;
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

    public async Task StartAsync(HelloDto profile)
    {
        if (_client is null || _disposed) return;
        RefreshConnectionState();
        NetworkStatus = "Đang chờ máy chủ xác nhận hồ sơ…";
        var packet = ChatEnvelope.Create(PacketType.Hello, profile);
        _helloId = packet.RequestId;
        try
        {
            await _client.SendAsync(packet);
        }
        catch (Exception ex) when (IsSendError(ex))
        {
            if (!_disposed && _helloId == packet.RequestId) NetworkStatus = $"Không gửi được hồ sơ. {ex.Message}";
        }
    }

    private static bool IsSendError(Exception ex) => ex is IOException or SocketException
        or InvalidOperationException or ProtocolException or OperationCanceledException;

    private async Task SendToServerAsync(MessageItem message)
    {
        if (_client is null || _disposed) return;
        _latestSend = message;
        NetworkStatus = "Đang gửi…";
        string status;
        bool accepted = false;
        try
        {
            // Mỗi lần gửi chờ riêng phản hồi theo RequestId, kể cả khi tin sau được xác nhận trước.
            var result = await _client.SendMessageAsync(new SendMessageDto
            {
                RecipientId = message.ContactId,
                Content = message.Content
            });
            status = result.StatusText;
            accepted = result.Status == MessageSendStatus.Accepted;
            if (result.Status == MessageSendStatus.Error &&
                result.Response?.GetPayload<ErrorDto>()?.Message is { Length: > 0 } reason)
                status = $"Lỗi – {reason}";
        }
        catch (Exception ex) when (IsSendError(ex) || ex is JsonException)
        {
            RefreshConnectionState();
            status = $"Lỗi – {ex.Message}";
        }

        if (_disposed) return;
        message.DeliveryStatus = status;
        if (_latestSend != message) return;
        _latestSend = null;
        NetworkStatus = accepted ? "Máy chủ đã nhận tin." : status;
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
                _helloId = null;
                _userId = welcome.UserId;
                _userName = welcome.DisplayName;
                _userAvatarId = welcome.AvatarId ?? string.Empty;
                IsConnected = _client?.IsConnected ?? true;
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
            // ACK và lỗi gửi tin đã được xử lý trong SendMessageAsync.
            case PacketType.Error when packet.RequestId == _helloId:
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
            SenderAvatarId = string.IsNullOrWhiteSpace(message.SenderAvatarId)
                ? contact.AvatarId : message.SenderAvatarId,
            Content = message.Content, SentAtUtc = message.SentAtUtc, IsSentByMe = false
        });
        contact.LastMessagePreview = message.Content;
        if (SelectedContact != contact) contact.UnreadCount++;
        else TypingStatus = string.Empty;
    }

    private void RefreshConnectionState()
    {
        IsConnected = _client is null || (_client.IsConnected && !_disposed);
    }

    private void EndSession(string status)
    {
        _userId = null;
        _userAvatarId = string.Empty;
        _latestSend = null;
        _helloId = null;
        IsConnected = false;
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
