using Server.Presence;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;

namespace UDM08.Tests;

/// <summary>
/// Bộ kiểm thử đơn vị (MSTest) cho AvatarIdValidator ở phía Server (TV6 - SCRUM-136).
/// </summary>
[TestClass]
public sealed class AvatarIdValidatorTests
{
    [TestMethod]
    [DataRow("avatar_01", "avatar_01")]
    [DataRow("avatar_09", "avatar_09")]
    [DataRow("  AVATAR_05  ", "avatar_05")]
    public void TryValidate_AvatarIdHopLe_TraVeTrueVaChuanHoa(string input, string expected)
    {
        var validator = new AvatarIdValidator();

        bool ok = validator.TryValidate(input, out string normalized, out ErrorCode errorCode, out string errorMessage);

        Assert.IsTrue(ok);
        Assert.AreEqual(expected, normalized);
        Assert.AreEqual(ErrorCode.None, errorCode);
        Assert.AreEqual(string.Empty, errorMessage);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("avatar_00")]
    [DataRow("avatar_10")]
    [DataRow("avatar_default")]
    [DataRow("avatar 01")]
    [DataRow("avatar_01\n")]
    [DataRow("../avatar_01")]
    [DataRow("https://example.com/avatar.png")]
    public void TryValidate_AvatarIdKhongHopLe_TraVeInvalidAvatarId(string? invalidInput)
    {
        var validator = new AvatarIdValidator();

        bool ok = validator.TryValidate(invalidInput, out string normalized, out ErrorCode errorCode, out string errorMessage);

        Assert.IsFalse(ok);
        Assert.AreEqual(string.Empty, normalized);
        Assert.AreEqual(ErrorCode.InvalidAvatarId, errorCode);
        Assert.IsFalse(string.IsNullOrWhiteSpace(errorMessage));
    }

    [TestMethod]
    public void CreateInvalidAvatarEnvelope_TraVeGoiErrorDungRequestIdVaMaLoi()
    {
        ChatEnvelope envelope = AvatarIdValidator.CreateInvalidAvatarEnvelope("req-av-01", "Avatar sai");

        Assert.AreEqual(PacketType.Error, envelope.Type);
        Assert.AreEqual("req-av-01", envelope.RequestId);

        ErrorDto? payload = envelope.GetPayload<ErrorDto>();
        Assert.IsNotNull(payload);
        Assert.AreEqual(ErrorCode.InvalidAvatarId, payload.ErrorCode);
        Assert.AreEqual("req-av-01", payload.RequestId);
        Assert.AreEqual("Avatar sai", payload.Message);
    }

    [TestMethod]
    public void PresenceService_KhiAvatarIdSai_KhongChiemTenVaTraVeInvalidAvatarId()
    {
        var service = new PresenceService();

        HelloHandlingResult rejected = service.HandleHello(
            "session-1",
            new HelloDto { DisplayName = "Thái Châu", AvatarId = "avatar_99" },
            "req-invalid-av");

        Assert.IsFalse(rejected.IsSuccess);
        Assert.AreEqual(ErrorCode.InvalidAvatarId, rejected.ErrorCode);
        Assert.AreEqual(PacketType.Error, rejected.ResponseEnvelope.Type);
        Assert.AreEqual("req-invalid-av", rejected.ResponseEnvelope.RequestId);
        Assert.AreEqual(0, service.OnlineCount);
        Assert.IsFalse(service.IsDisplayNameOnline("Thái Châu"));

        // Sau khi bị từ chối vì AvatarId sai, vẫn có thể đăng nhập lại với AvatarId hợp lệ (avatar_09).
        HelloHandlingResult accepted = service.HandleHello(
            "session-1",
            new HelloDto { DisplayName = "Thái Châu", AvatarId = "avatar_09" },
            "req-valid-av");

        Assert.IsTrue(accepted.IsSuccess);
        Assert.AreEqual("avatar_09", accepted.User!.AvatarId);
        Assert.AreEqual(1, service.OnlineCount);
    }
}
