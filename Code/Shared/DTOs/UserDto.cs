namespace UDM08.Shared.DTOs;

public sealed class UserDto
{
    public string UserId { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string AvatarId { get; set; } = string.Empty;

    public bool IsOnline { get; set; } = true;
}
