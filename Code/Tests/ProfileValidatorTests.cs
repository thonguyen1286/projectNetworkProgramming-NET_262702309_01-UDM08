using UDM08.Client.Services;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Protocol;

namespace UDM08.Tests;

/// <summary>
/// Bộ kiểm thử đơn vị (MSTest) cho ProfileValidator và AvatarCatalog (TV6 - SCRUM-133).
/// </summary>
[TestClass]
public sealed class ProfileValidatorTests
{
    [TestMethod]
    public void ValidateDisplayName_HopLeTiengVietVaBienDoDai_TraVeHopLe()
    {
        ProfileValidationResult minResult = ProfileValidator.ValidateDisplayName("An");
        ProfileValidationResult vnResult = ProfileValidator.ValidateDisplayName("  Thái Châu  ");
        ProfileValidationResult maxResult = ProfileValidator.ValidateDisplayName(
            new string('A', ProtocolConstants.MaxDisplayNameLength));

        Assert.IsTrue(minResult.IsValid);
        Assert.AreEqual(ErrorCode.None, minResult.ErrorCode);
        Assert.AreEqual("An", minResult.NormalizedDisplayName);

        Assert.IsTrue(vnResult.IsValid);
        Assert.AreEqual("Thái Châu", vnResult.NormalizedDisplayName);

        Assert.IsTrue(maxResult.IsValid);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("A")]
    [DataRow("  A  ")]
    public void ValidateDisplayName_RongHoacQuaNgan_TraVeInvalidDisplayName(string? input)
    {
        ProfileValidationResult result = ProfileValidator.ValidateDisplayName(input);

        Assert.IsFalse(result.IsValid);
        Assert.AreEqual(ErrorCode.InvalidDisplayName, result.ErrorCode);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [TestMethod]
    public void ValidateDisplayName_QuaDai_TraVeInvalidDisplayName()
    {
        string tooLong = new string('B', ProtocolConstants.MaxDisplayNameLength + 1);
        ProfileValidationResult result = ProfileValidator.ValidateDisplayName(tooLong);

        Assert.IsFalse(result.IsValid);
        Assert.AreEqual(ErrorCode.InvalidDisplayName, result.ErrorCode);
    }

    [TestMethod]
    public void ValidateDisplayName_ChuaKyTuDieuKhienHoacXuongDong_TraVeInvalidDisplayName()
    {
        Assert.AreEqual(ErrorCode.InvalidDisplayName, ProfileValidator.ValidateDisplayName("Thai\nChau").ErrorCode);
        Assert.AreEqual(ErrorCode.InvalidDisplayName, ProfileValidator.ValidateDisplayName("Thai\tChau").ErrorCode);
        Assert.AreEqual(ErrorCode.InvalidDisplayName, ProfileValidator.ValidateDisplayName("Thai\0Chau").ErrorCode);
    }

    [TestMethod]
    public void ValidateAvatarId_HopLeKhongPhanBietHoaThuong_ChuanHoaVeChuThuong()
    {
        ProfileValidationResult result = ProfileValidator.ValidateAvatarId("  AVATAR_08  ");

        Assert.IsTrue(result.IsValid);
        Assert.AreEqual(ErrorCode.None, result.ErrorCode);
        Assert.AreEqual("avatar_08", result.NormalizedAvatarId);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("avatar_99")]
    [DataRow("avatar_default")]
    [DataRow("https://example.com/a.png")]
    public void ValidateAvatarId_KhongHopLe_TraVeInvalidAvatarId(string? avatarId)
    {
        ProfileValidationResult result = ProfileValidator.ValidateAvatarId(avatarId);

        Assert.IsFalse(result.IsValid);
        Assert.AreEqual(ErrorCode.InvalidAvatarId, result.ErrorCode);
    }

    [TestMethod]
    public void AvatarCatalog_IdKhongHopLe_TraVeAnhDuPhong()
    {
        string fallbackUri = AvatarCatalog.DefaultAvatar.ResourceUri;

        Assert.AreEqual(fallbackUri, AvatarCatalog.ResolveResourceUri(null));
        Assert.AreEqual(fallbackUri, AvatarCatalog.ResolveResourceUri(""));
        Assert.AreEqual(fallbackUri, AvatarCatalog.ResolveResourceUri("avatar_khong_ton_tai"));
        Assert.AreEqual(AvatarCatalog.DefaultAvatarId, AvatarCatalog.NormalizeOrDefault("khong_hop_le"));
    }

    [TestMethod]
    public void TryCreateHello_DuLieuHopLe_TaoDuocHelloDtoChuanHoa()
    {
        bool ok = ProfileValidator.TryCreateHello(
            "  Nguyễn Thọ  ",
            "AVATAR_01",
            out HelloDto? hello,
            out ProfileValidationResult result);

        Assert.IsTrue(ok);
        Assert.IsTrue(result.IsValid);
        Assert.IsNotNull(hello);
        Assert.AreEqual("Nguyễn Thọ", hello.DisplayName);
        Assert.AreEqual("avatar_01", hello.AvatarId);
    }

    [TestMethod]
    public void TryCreateHello_AvatarSai_TraVeFalseVaNull()
    {
        bool ok = ProfileValidator.TryCreateHello(
            "Thái Châu",
            "avatar_loi",
            out HelloDto? hello,
            out ProfileValidationResult result);

        Assert.IsFalse(ok);
        Assert.IsNull(hello);
        Assert.AreEqual(ErrorCode.InvalidAvatarId, result.ErrorCode);
    }
}
