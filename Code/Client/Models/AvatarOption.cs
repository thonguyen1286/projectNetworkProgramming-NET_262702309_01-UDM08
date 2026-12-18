namespace UDM08.Client.Models;
/// <summary>
/// Đại diện cho một ảnh đại diện (Avatar) có sẵn được đóng gói dạng WPF Resource.
/// </summary>
public sealed class AvatarOption
{
    public string AvatarId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string ResourceUri { get; init; } = string.Empty;
}
