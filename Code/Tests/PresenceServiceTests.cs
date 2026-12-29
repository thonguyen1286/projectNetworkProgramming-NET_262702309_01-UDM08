using Server.Presence;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace UDM08.Tests;

/// <summary>
/// Bộ kiểm thử đơn vị (MSTest) cho PresenceService phía Server (TV6 - SCRUM-135).
/// </summary>
[TestClass]
public sealed class PresenceServiceTests
{
    [TestMethod]
    public void HandleHello_HopLe_TraVeWelcomeKemDanhSachOnlineVaDungRequestId()
    {
        var service = new PresenceService();
        ChatEnvelope helloEnvelope = ChatEnvelope.Create(
            PacketType.Hello,
            new HelloDto { DisplayName = "  Thái Châu  ", AvatarId = "AVATAR_02" },
            requestId: "req-hello-01");

        HelloHandlingResult result = service.HandleHello("session-1", helloEnvelope);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(ErrorCode.None, result.ErrorCode);
        Assert.IsNotNull(result.User);
        Assert.IsNotNull(result.Welcome);
        Assert.AreEqual(PacketType.Welcome, result.ResponseEnvelope.Type);
        Assert.AreEqual("req-hello-01", result.ResponseEnvelope.RequestId);

        WelcomeDto? welcomePayload = result.ResponseEnvelope.GetPayload<WelcomeDto>();
        Assert.IsNotNull(welcomePayload);
        Assert.AreEqual("Thái Châu", welcomePayload.DisplayName);
        Assert.AreEqual("avatar_02", welcomePayload.AvatarId);
        Assert.IsFalse(string.IsNullOrWhiteSpace(welcomePayload.UserId));
        Assert.HasCount(1, welcomePayload.OnlineUsers);
        Assert.AreEqual(1, service.OnlineCount);
    }

    [TestMethod]
    public void HandleHello_NhieuNguoiOnline_WelcomeChuaDuDanhSachBanDau()
    {
        var service = new PresenceService();
        service.HandleHello("session-1", new HelloDto { DisplayName = "Nguyễn Thọ", AvatarId = "avatar_01" }, "req-1");

        HelloHandlingResult second = service.HandleHello(
            "session-2",
            new HelloDto { DisplayName = "Thái Châu", AvatarId = "avatar_02" },
            "req-2");

        Assert.IsTrue(second.IsSuccess);
        Assert.IsNotNull(second.Welcome);
        Assert.HasCount(2, second.Welcome.OnlineUsers);
        Assert.IsTrue(second.Welcome.OnlineUsers.Any(u => u.DisplayName == "Nguyễn Thọ"));
        Assert.IsTrue(second.Welcome.OnlineUsers.Any(u => u.DisplayName == "Thái Châu"));
    }

    [TestMethod]
    public void HandleHello_TrungTenDangOnlineKhongPhanBietHoaThuong_TuChoiVoiDisplayNameTaken()
    {
        var service = new PresenceService();
        service.HandleHello("session-1", new HelloDto { DisplayName = "Thái Châu", AvatarId = "avatar_01" }, "req-1");

        HelloHandlingResult duplicate = service.HandleHello(
            "session-2",
            new HelloDto { DisplayName = "  thái châu  ", AvatarId = "avatar_03" },
            "req-dup");

        Assert.IsFalse(duplicate.IsSuccess);
        Assert.AreEqual(ErrorCode.DisplayNameTaken, duplicate.ErrorCode);
        Assert.AreEqual(PacketType.Error, duplicate.ResponseEnvelope.Type);
        Assert.AreEqual("req-dup", duplicate.ResponseEnvelope.RequestId);

        ErrorDto? error = duplicate.ResponseEnvelope.GetPayload<ErrorDto>();
        Assert.IsNotNull(error);
        Assert.AreEqual(ErrorCode.DisplayNameTaken, error.ErrorCode);
        Assert.AreEqual("req-dup", error.RequestId);
        Assert.AreEqual(1, service.OnlineCount);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("A")]
    [DataRow("Thai\nChau")]
    public void HandleHello_TenKhongHopLe_TuChoiVoiInvalidDisplayName(string? invalidName)
    {
        var service = new PresenceService();

        HelloHandlingResult result = service.HandleHello(
            "session-1",
            new HelloDto { DisplayName = invalidName ?? string.Empty, AvatarId = "avatar_01" },
            "req-bad-name");

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(ErrorCode.InvalidDisplayName, result.ErrorCode);
        Assert.AreEqual(PacketType.Error, result.ResponseEnvelope.Type);
        Assert.AreEqual(0, service.OnlineCount);
    }

    [TestMethod]
    public void HandleHello_TenQuaDai_TuChoiVoiInvalidDisplayName()
    {
        var service = new PresenceService();
        string tooLong = new string('X', ProtocolConstants.MaxDisplayNameLength + 1);

        HelloHandlingResult result = service.HandleHello(
            "session-1",
            new HelloDto { DisplayName = tooLong, AvatarId = "avatar_01" },
            "req-long");

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(ErrorCode.InvalidDisplayName, result.ErrorCode);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("avatar_99")]
    [DataRow("avatar_default")]
    public void HandleHello_AvatarIdSai_TuChoiVoiInvalidAvatarId(string invalidAvatarId)
    {
        var service = new PresenceService();

        HelloHandlingResult result = service.HandleHello(
            "session-1",
            new HelloDto { DisplayName = "Thái Châu", AvatarId = invalidAvatarId },
            "req-bad-avatar");

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(ErrorCode.InvalidAvatarId, result.ErrorCode);
        Assert.AreEqual(PacketType.Error, result.ResponseEnvelope.Type);
        Assert.AreEqual(0, service.OnlineCount);
    }

    [TestMethod]
    public void HandleHello_GuiHaiLanTrenCungPhien_TuChoiVoiDuplicateHello()
    {
        var service = new PresenceService();
        service.HandleHello("session-1", new HelloDto { DisplayName = "Thái Châu", AvatarId = "avatar_01" }, "req-1");

        HelloHandlingResult second = service.HandleHello(
            "session-1",
            new HelloDto { DisplayName = "Tên Khác", AvatarId = "avatar_02" },
            "req-2");

        Assert.IsFalse(second.IsSuccess);
        Assert.AreEqual(ErrorCode.DuplicateHello, second.ErrorCode);
        Assert.AreEqual(1, service.OnlineCount);
    }

    [TestMethod]
    public void RemoveSession_KhiNguoiDungRoiPhong_GiaiPhongTenDeKetNoiLai()
    {
        var service = new PresenceService();
        service.HandleHello("session-1", new HelloDto { DisplayName = "Thái Châu", AvatarId = "avatar_01" }, "req-1");

        UserDto? removed = service.RemoveSession("session-1");

        Assert.IsNotNull(removed);
        Assert.IsFalse(removed.IsOnline);
        Assert.AreEqual(0, service.OnlineCount);
        Assert.IsFalse(service.IsDisplayNameOnline("Thái Châu"));

        HelloHandlingResult rejoined = service.HandleHello(
            "session-2",
            new HelloDto { DisplayName = "Thái Châu", AvatarId = "avatar_04" },
            "req-rejoin");

        Assert.IsTrue(rejoined.IsSuccess);
        Assert.AreEqual(1, service.OnlineCount);
    }

    [TestMethod]
    public void HandleHello_DongThoiCungTen_ChiMotPhienThanhCong()
    {
        var service = new PresenceService();
        var results = new HelloHandlingResult[20];

        Parallel.For(0, results.Length, i =>
        {
            results[i] = service.HandleHello(
                $"session-{i}",
                new HelloDto { DisplayName = "Người Dùng Trùng", AvatarId = "avatar_01" },
                $"req-{i}");
        });

        Assert.AreEqual(1, results.Count(r => r.IsSuccess));
        Assert.AreEqual(19, results.Count(r => !r.IsSuccess && r.ErrorCode == ErrorCode.DisplayNameTaken));
        Assert.AreEqual(1, service.OnlineCount);
    }
}
