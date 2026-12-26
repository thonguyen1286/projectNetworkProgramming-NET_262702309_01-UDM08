namespace Server.Models;

/// <summary>
/// Thông tin một Client đang kết nối để hiển thị trên bảng giao diện Server.
/// </summary>
public class OnlineClientInfo
{
    public string Endpoint { get; set; } = string.Empty;
    public string DisplayName { get; set; } = "Khách";
    public string ConnectedAt { get; set; } = string.Empty;
    public string Status { get; set; } = "Online";
}