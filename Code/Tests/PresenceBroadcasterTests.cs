using Server.Chat;
using Server.Presence;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;

namespace UDM08.Tests;

/// <summary>
/// Kiểm thử PresenceBroadcaster phát gói UserListChanged khi Client đăng nhập/rời đi (TV6 - SCRUM-139).
/// </summary>
[TestClass]
public sealed class PresenceBroadcasterTests
{
    private sealed class FakeSender : ISessionSender
    {
        public HashSet<string> Online { get; } = new();
        public HashSet<string> Failing { get; } = new();
        public List<(string UserId, ChatEnvelope Envelope)> Sent { get; } = new();

        public bool IsOnline(string userId) => Online.Contains(userId);

        public Task SendAsync(string userId, ChatEnvelope envelope, CancellationToken ct = default)
        {
            if (Failing.Contains(userId)) throw new InvalidOperationException("Lỗi mạng giả lập");
            Sent.Add((userId, envelope));
            return Task.CompletedTask;
        }
    }

    [TestMethod]
    public async Task HandleHello_ClientMoiDangNhap_ChiGuiJoinedChoClientCuKhongNhanDoi()
    {
        var sender = new FakeSender();
        var broadcaster = new PresenceBroadcaster(new PresenceService(), sender);

        HelloHandlingResult r1 = await broadcaster.HandleHelloAndBroadcastAsync(
            "s1", new HelloDto { DisplayName = "Nguyễn Thọ", AvatarId = "avatar_01" }, "req-1");
        string u1 = r1.User!.UserId;
        sender.Online.Add(u1);

        HelloHandlingResult r2 = await broadcaster.HandleHelloAndBroadcastAsync(
            "s2", new HelloDto { DisplayName = "Thái Châu", AvatarId = "avatar_02" }, "req-2");
        string u2 = r2.User!.UserId;

        Assert.HasCount(2, r2.Welcome!.OnlineUsers); // Client mới nhận snapshot qua Welcome.
        Assert.HasCount(1, sender.Sent);             // Chỉ u1 nhận Joined, không gửi trùng cho u2.
        Assert.AreEqual(u1, sender.Sent[0].UserId);

        UserListChangedDto? payload = sender.Sent[0].Envelope.GetPayload<UserListChangedDto>();
        Assert.AreEqual(UserListChangeType.Joined, payload!.ChangeType);
        Assert.AreEqual(u2, payload.ChangedUser!.UserId);
    }

    [TestMethod]
    public async Task HandleHello_LoiTrungTen_KhongBroadcast()
    {
        var sender = new FakeSender();
        var broadcaster = new PresenceBroadcaster(new PresenceService(), sender);

        HelloHandlingResult r1 = await broadcaster.HandleHelloAndBroadcastAsync(
            "s1", new HelloDto { DisplayName = "Thái Châu", AvatarId = "avatar_01" }, "req-1");
        sender.Online.Add(r1.User!.UserId);

        HelloHandlingResult r2 = await broadcaster.HandleHelloAndBroadcastAsync(
            "s2", new HelloDto { DisplayName = "thái châu", AvatarId = "avatar_02" }, "req-2");

        Assert.IsFalse(r2.IsSuccess);
        Assert.HasCount(0, sender.Sent);
    }

    [TestMethod]
    public async Task HandleDisconnect_ClientRoiDi_PhatLeftChoNguoiConLai()
    {
        var sender = new FakeSender();
        var broadcaster = new PresenceBroadcaster(new PresenceService(), sender);

        string u1 = (await broadcaster.HandleHelloAndBroadcastAsync("s1", new HelloDto { DisplayName = "An", AvatarId = "avatar_01" })).User!.UserId;
        sender.Online.Add(u1);
        string u2 = (await broadcaster.HandleHelloAndBroadcastAsync("s2", new HelloDto { DisplayName = "Bình", AvatarId = "avatar_02" })).User!.UserId;
        sender.Online.Add(u2);
        sender.Sent.Clear();

        sender.Online.Remove(u2);
        UserDto? removed = await broadcaster.HandleDisconnectAndBroadcastAsync("s2");

        Assert.IsNotNull(removed);
        Assert.HasCount(1, sender.Sent);
        Assert.AreEqual(u1, sender.Sent[0].UserId);
        Assert.AreEqual(UserListChangeType.Left, sender.Sent[0].Envelope.GetPayload<UserListChangedDto>()!.ChangeType);
    }

    [TestMethod]
    public async Task Broadcast_MotClientLoiGui_KhongLamGianDoanClientKhac()
    {
        var sender = new FakeSender();
        var broadcaster = new PresenceBroadcaster(new PresenceService(), sender);

        string u1 = (await broadcaster.HandleHelloAndBroadcastAsync("s1", new HelloDto { DisplayName = "An", AvatarId = "avatar_01" })).User!.UserId;
        sender.Online.Add(u1);
        sender.Failing.Add(u1); // u1 lỗi mạng.

        string u2 = (await broadcaster.HandleHelloAndBroadcastAsync("s2", new HelloDto { DisplayName = "Bình", AvatarId = "avatar_02" })).User!.UserId;
        sender.Online.Add(u2);
        sender.Sent.Clear();

        await broadcaster.HandleHelloAndBroadcastAsync("s3", new HelloDto { DisplayName = "Châu", AvatarId = "avatar_03" });

        Assert.HasCount(1, sender.Sent);
        Assert.AreEqual(u2, sender.Sent[0].UserId);
    }

    [TestMethod]
    public async Task SendSnapshot_GuiDanhSachOnlineChoClientMoi()
    {
        var sender = new FakeSender();
        var broadcaster = new PresenceBroadcaster(new PresenceService(), sender);

        string u1 = (await broadcaster.HandleHelloAndBroadcastAsync("s1", new HelloDto { DisplayName = "An", AvatarId = "avatar_01" })).User!.UserId;
        sender.Online.Add(u1);

        bool ok = await broadcaster.SendSnapshotAsync(u1, "req-snap");

        Assert.IsTrue(ok);
        Assert.HasCount(1, sender.Sent);
        Assert.AreEqual(UserListChangeType.Snapshot, sender.Sent[0].Envelope.GetPayload<UserListChangedDto>()!.ChangeType);
    }
}
