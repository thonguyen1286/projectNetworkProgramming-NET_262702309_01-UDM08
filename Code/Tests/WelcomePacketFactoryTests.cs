using Server.Presence;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;

namespace UDM08.Tests;

/// <summary>
/// Bộ kiểm thử đơn vị (MSTest) cho việc cấp UserId phiên và đóng gói Welcome kèm danh sách online ban đầu (TV6 - SCRUM-137).
/// </summary>
[TestClass]
public sealed class WelcomePacketFactoryTests
{
    [TestMethod]
    public void CreateSessionUserId_SinhMaDuyNhatCoTienToUsr()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < 100; i++)
        {
            string id = WelcomePacketFactory.CreateSessionUserId();
            Assert.IsTrue(id.StartsWith(WelcomePacketFactory.UserIdPrefix, StringComparison.Ordinal));
            Assert.IsTrue(ids.Add(id), "UserId phiên sinh ra bị trùng.");
        }

        Assert.HasCount(100, ids);
    }

    [TestMethod]
    public void CreateWelcomeEnvelope_ChuaUserIdPhienVaDanhSachOnlineBanDauVaDungRequestId()
    {
        var currentUser = new UserDto
        {
            UserId = "usr-001",
            DisplayName = "Thái Châu",
            AvatarId = "avatar_02",
            IsOnline = true
        };

        var onlineUsers = new List<UserDto>
        {
            new() { UserId = "usr-000", DisplayName = "Nguyễn Thọ", AvatarId = "avatar_01", IsOnline = true },
            currentUser
        };

        WelcomeDto dto = WelcomePacketFactory.CreateWelcomeDto(currentUser, onlineUsers);
        ChatEnvelope envelope = WelcomePacketFactory.CreateWelcomeEnvelope(dto, "req-welcome-01");

        Assert.AreEqual(PacketType.Welcome, envelope.Type);
        Assert.AreEqual("req-welcome-01", envelope.RequestId);

        WelcomeDto? decoded = envelope.GetPayload<WelcomeDto>();
        Assert.IsNotNull(decoded);
        Assert.AreEqual("usr-001", decoded.UserId);
        Assert.AreEqual("Thái Châu", decoded.DisplayName);
        Assert.AreEqual("avatar_02", decoded.AvatarId);
        Assert.HasCount(2, decoded.OnlineUsers);
    }

    [TestMethod]
    public void HandleHello_NhieuNguoiDangNhapLienTiep_MoiPhienCoUserIdRiengVaNhanDuDanhSachOnline()
    {
        var service = new PresenceService();

        HelloHandlingResult r1 = service.HandleHello("s-1", new HelloDto { DisplayName = "An", AvatarId = "avatar_01" }, "req-1");
        HelloHandlingResult r2 = service.HandleHello("s-2", new HelloDto { DisplayName = "Bình", AvatarId = "avatar_02" }, "req-2");
        HelloHandlingResult r3 = service.HandleHello("s-3", new HelloDto { DisplayName = "Châu", AvatarId = "avatar_03" }, "req-3");

        Assert.IsTrue(r1.IsSuccess && r2.IsSuccess && r3.IsSuccess);
        Assert.IsTrue(r1.User!.UserId.StartsWith("usr-", StringComparison.Ordinal));
        Assert.IsTrue(r2.User!.UserId.StartsWith("usr-", StringComparison.Ordinal));
        Assert.IsTrue(r3.User!.UserId.StartsWith("usr-", StringComparison.Ordinal));
        Assert.AreNotEqual(r1.User.UserId, r2.User.UserId);
        Assert.AreNotEqual(r2.User.UserId, r3.User.UserId);

        Assert.HasCount(1, r1.Welcome!.OnlineUsers);
        Assert.HasCount(2, r2.Welcome!.OnlineUsers);
        Assert.HasCount(3, r3.Welcome!.OnlineUsers);
        Assert.IsTrue(r3.Welcome.OnlineUsers.All(u => u.IsOnline));
    }

    [TestMethod]
    public void HandleHello_TachBanSaoDanhSachOnline_SuaBenNgoaiKhongAnhHuongRamServer()
    {
        var service = new PresenceService();
        HelloHandlingResult r1 = service.HandleHello("s-1", new HelloDto { DisplayName = "Thái Châu", AvatarId = "avatar_01" }, "req-1");

        // Thử chỉnh sửa trực tiếp danh sách trả về trong WelcomeDto.
        r1.Welcome!.OnlineUsers[0].DisplayName = "Bị sửa bên ngoài";
        r1.Welcome.OnlineUsers.Clear();

        IReadOnlyList<UserDto> serverUsers = service.GetOnlineUsers();
        Assert.HasCount(1, serverUsers);
        Assert.AreEqual("Thái Châu", serverUsers[0].DisplayName);
    }

    [TestMethod]
    public void HandleHello_SauKhiNguoiCuRoiPhong_WelcomeMoiKhongChuaNguoiOffline()
    {
        var service = new PresenceService();
        service.HandleHello("s-1", new HelloDto { DisplayName = "An", AvatarId = "avatar_01" }, "req-1");
        service.HandleHello("s-2", new HelloDto { DisplayName = "Bình", AvatarId = "avatar_02" }, "req-2");
        service.RemoveSession("s-1");

        HelloHandlingResult r3 = service.HandleHello("s-3", new HelloDto { DisplayName = "Châu", AvatarId = "avatar_03" }, "req-3");

        Assert.IsTrue(r3.IsSuccess);
        Assert.HasCount(2, r3.Welcome!.OnlineUsers);
        Assert.IsFalse(r3.Welcome.OnlineUsers.Any(u => u.DisplayName == "An"));
        Assert.IsTrue(r3.Welcome.OnlineUsers.Any(u => u.DisplayName == "Bình"));
        Assert.IsTrue(r3.Welcome.OnlineUsers.Any(u => u.DisplayName == "Châu"));
    }
}
