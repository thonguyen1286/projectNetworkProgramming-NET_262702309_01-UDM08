using UDM08.Shared.Enums;

namespace UDM08.Shared.DTOs;

public sealed class HelloDto
{
    public string DisplayName { get; set; } = string.Empty;

    public string AvatarId { get; set; } = string.Empty;
}

public sealed class WelcomeDto
{
    public string UserId { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string AvatarId { get; set; } = string.Empty;

    public List<UserDto> OnlineUsers { get; set; } = new List<UserDto>();
}

public sealed class UserListChangedDto
{
    public UserListChangeType ChangeType { get; set; } = UserListChangeType.Snapshot;

    public UserDto? ChangedUser { get; set; }

    public List<UserDto> OnlineUsers { get; set; } = new List<UserDto>();
}
