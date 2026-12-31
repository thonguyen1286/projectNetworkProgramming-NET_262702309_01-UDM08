using Server.Chat;
using UDM08.Shared.DTOs;
using UDM08.Shared.Packets;

namespace Server.Presence;

/// <summary>
/// Phát gói UserListChanged (Joined / Left / Snapshot) tới các Client đang online (SCRUM-139).
/// </summary>
public sealed class PresenceBroadcaster
{
    private readonly PresenceService _presence;
    private readonly ISessionSender _sender;

    public PresenceBroadcaster(PresenceService presence, ISessionSender sender)
    {
        _presence = presence;
        _sender = sender;
    }

    /// <summary>
    /// Xử lý Hello và phát UserListChanged (Joined) cho các Client cũ (không gửi trùng cho chính Client mới).
    /// </summary>
    public async Task<HelloHandlingResult> HandleHelloAndBroadcastAsync(
        string sessionId,
        HelloDto? hello,
        string? requestId = null,
        CancellationToken ct = default)
    {
        HelloHandlingResult result = _presence.HandleHello(sessionId, hello, requestId);
        if (!result.IsSuccess || result.User is null || result.Welcome is null)
        {
            return result;
        }

        ChatEnvelope joined = result.UserJoinedBroadcastEnvelope
            ?? WelcomePacketFactory.CreateUserJoinedEnvelope(result.User, result.Welcome.OnlineUsers);

        await BroadcastAsync(joined, result.Welcome.OnlineUsers, excludeUserId: result.User.UserId, ct);
        return result;
    }

    /// <summary>
    /// Xóa phiên khi Client rời đi và phát UserListChanged (Left) tới các Client còn lại.
    /// </summary>
    public async Task<UserDto?> HandleDisconnectAndBroadcastAsync(string sessionId, CancellationToken ct = default)
    {
        UserDto? removed = _presence.RemoveSession(sessionId);
        if (removed is null)
        {
            return null;
        }

        IReadOnlyList<UserDto> remaining = _presence.GetOnlineUsers();
        ChatEnvelope left = WelcomePacketFactory.CreateUserLeftEnvelope(removed, remaining);
        await BroadcastAsync(left, remaining, excludeUserId: removed.UserId, ct);
        return removed;
    }

    /// <summary>
    /// Gửi gói UserListChanged (Snapshot) chứa toàn bộ danh sách đang online cho một Client.
    /// </summary>
    public async Task<bool> SendSnapshotAsync(string userId, string? requestId = null, CancellationToken ct = default)
    {
        if (!_sender.IsOnline(userId))
        {
            return false;
        }

        ChatEnvelope snapshot = WelcomePacketFactory.CreateUserListSnapshotEnvelope(_presence.GetOnlineUsers(), requestId);
        try
        {
            await _sender.SendAsync(userId, snapshot, ct);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return false; }
    }

    private async Task BroadcastAsync(
        ChatEnvelope envelope,
        IEnumerable<UserDto> users,
        string excludeUserId,
        CancellationToken ct)
    {
        foreach (UserDto user in users)
        {
            if (user.UserId == excludeUserId || !_sender.IsOnline(user.UserId))
            {
                continue;
            }

            try
            {
                await _sender.SendAsync(user.UserId, envelope, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch { /* Cô lập lỗi ghi của 1 Client để không ảnh hưởng các Client khác */ }
        }
    }
}
