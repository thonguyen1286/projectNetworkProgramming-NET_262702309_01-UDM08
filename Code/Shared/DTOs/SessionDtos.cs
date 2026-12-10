using UDM08.Shared.Enums;

namespace UDM08.Shared.DTOs;

/// <summary>
/// Represents an online user in the session and contact list.
/// </summary>
public sealed class UserDto
{
    public string UserId { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string AvatarId { get; set; } = string.Empty;

    public bool IsOnline { get; set; } = true;
}

/// <summary>
/// Client -> Server: Initial handshake with display name and selected AvatarId.
/// </summary>
public sealed class HelloDto
{
    public string DisplayName { get; set; } = string.Empty;

    public string AvatarId { get; set; } = string.Empty;
}

/// <summary>
/// Server -> Client: Handshake response assigning session UserId and initial online user list.
/// </summary>
public sealed class WelcomeDto
{
    public string UserId { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string AvatarId { get; set; } = string.Empty;

    public List<UserDto> OnlineUsers { get; set; } = [];
}

/// <summary>
/// Server -> Clients: Broadcast when a user joins or leaves the online list.
/// </summary>
public sealed class UserListChangedDto
{
    public UserListChangeType ChangeType { get; set; } = UserListChangeType.Snapshot;

    public UserDto? ChangedUser { get; set; }

    public List<UserDto> OnlineUsers { get; set; } = [];
}
