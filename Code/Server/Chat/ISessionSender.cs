using UDM08.Shared.Packets;

namespace Server.Chat;

public interface ISessionSender {
    
    bool IsOnline(string userId);

    Task SendAsync(string userId, ChatEnvelope envelope, CancellationToken cancellationToken = default);
}
