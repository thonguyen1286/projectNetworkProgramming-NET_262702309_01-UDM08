using System.Windows;
using System.Windows.Media;
using UDM08.Client.Services;

namespace UDM08.Tests;

/// <summary>
/// Kiểm thử AvatarHelper lấy đúng đường dẫn/ảnh đại diện theo AvatarId và cơ chế fallback (TV6 - SCRUM-143).
/// </summary>
[TestClass]
public sealed class AvatarHelperTests
{
    [TestMethod]
    public void ResolveUri_AvatarHopLeVaSai_TraDungUriHoacMacDinh()
    {
        Assert.EndsWith("/avatar_03.png", AvatarHelper.ResolveUri("AVATAR_03"));
        Assert.EndsWith("/avatar_default.png", AvatarHelper.ResolveUri(null));
        Assert.EndsWith("/avatar_default.png", AvatarHelper.ResolveUri("avatar_99"));
    }

    [TestMethod]
    public void ResolveSenderAvatarId_UuTienAvatarNguoiGuiHoacFallbackContact()
    {
        Assert.AreEqual("avatar_02", AvatarHelper.ResolveSenderAvatarId("AVATAR_02", "avatar_01"));
        Assert.AreEqual("avatar_05", AvatarHelper.ResolveSenderAvatarId("", "avatar_05"));
        Assert.AreEqual(AvatarCatalog.DefaultAvatarId, AvatarHelper.ResolveSenderAvatarId("sai", "cung_sai"));
    }

    [TestMethod]
    public void GetAvatarImage_IdKhongHopLe_FallbackVeAnhMacDinhVaDuocCache()
    {
        ImageSource? first = null;
        ImageSource? second = null;
        ImageSource? fallback = null;
        Exception? err = null;

        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null) _ = new Application();
                first = AvatarHelper.GetAvatarImage("avatar_01");
                second = AvatarHelper.GetAvatarImage("AVATAR_01");
                fallback = AvatarHelper.GetAvatarImage("khong_ton_tai");
            }
            catch (Exception ex) { err = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.IsNull(err, err?.ToString());
        Assert.IsNotNull(first);
        Assert.AreSame(first, second); // Dùng chung bản cache đã Freeze.
        Assert.IsNotNull(fallback);
        Assert.AreSame(AvatarHelper.GetAvatarImage(null), fallback);
    }
}
