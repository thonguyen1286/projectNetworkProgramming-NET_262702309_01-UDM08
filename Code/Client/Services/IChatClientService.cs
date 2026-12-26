using UDM08.Shared.DTOs;
using UDM08.Shared.Packets;

namespace UDM08.Client.Services;

/// <summary>
/// Kết nối TCP dùng chung cho cửa sổ kết nối, danh bạ và trò chuyện.
/// Các sự kiện có thể đến từ luồng mạng.
/// </summary>
public interface IChatClientService : IAsyncDisposable
{
    bool IsConnected { get; }

    event Action<ChatEnvelope>? PacketReceived;
    event Action<ChatEnvelope>? MessageReceived;
    event Action<ChatEnvelope>? ResponseReceived;
    event Action<ChatEnvelope>? UserListChanged;
    event Action<ChatEnvelope>? TypingReceived;
    event Action<ChatEnvelope>? SessionPacketReceived;
    event Action<Exception>? ConnectionLost;

    Task ConnectAsync(string ip, int port, CancellationToken cancellationToken = default);
    Task DisconnectAsync();
    Task SendAsync(ChatEnvelope packet, CancellationToken cancellationToken = default);
    Task<MessageSendResult> SendMessageAsync(SendMessageDto message, CancellationToken cancellationToken = default);
}
