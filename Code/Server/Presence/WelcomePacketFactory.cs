using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;

namespace Server.Presence;

/// <summary>
/// Lớp khởi tạo UserId phiên và đóng gói gói tin Welcome / UserListChanged phía Server (SCRUM-137).
/// </summary>
public static class WelcomePacketFactory
{
    public const string UserIdPrefix = "usr-";

    /// <summary>
    /// Sinh mã UserId duy nhất cho mỗi phiên đăng nhập (tiền tố "usr-").
    /// </summary>
    public static string CreateSessionUserId()
    {
        return $"{UserIdPrefix}{Guid.NewGuid():N}";
    }

    /// <summary>
    /// Tạo nội dung WelcomeDto chứa thông tin phiên hiện tại và bản sao độc lập danh sách người dùng đang online.
    /// </summary>
    public static WelcomeDto CreateWelcomeDto(UserDto sessionUser, IEnumerable<UserDto> onlineUsers)
    {
        ArgumentNullException.ThrowIfNull(sessionUser);
        ArgumentNullException.ThrowIfNull(onlineUsers);

        return new WelcomeDto
        {
            UserId = sessionUser.UserId,
            DisplayName = sessionUser.DisplayName,
            AvatarId = sessionUser.AvatarId,
            OnlineUsers = CloneUsers(onlineUsers)
        };
    }

    /// <summary>
    /// Đóng gói WelcomeDto thành ChatEnvelope kiểu PacketType.Welcome và giữ nguyên RequestId của gói Hello.
    /// </summary>
    public static ChatEnvelope CreateWelcomeEnvelope(WelcomeDto welcomeDto, string requestId)
    {
        ArgumentNullException.ThrowIfNull(welcomeDto);
        return ChatEnvelope.Create(PacketType.Welcome, welcomeDto, requestId);
    }

    /// <summary>
    /// Tạo gói UserListChanged (Joined) khi có người dùng mới vào hệ thống.
    /// </summary>
    public static ChatEnvelope CreateUserJoinedEnvelope(UserDto joinedUser, IEnumerable<UserDto> onlineUsers)
    {
        ArgumentNullException.ThrowIfNull(joinedUser);
        ArgumentNullException.ThrowIfNull(onlineUsers);

        var dto = new UserListChangedDto
        {
            ChangeType = UserListChangeType.Joined,
            ChangedUser = CloneUser(joinedUser),
            OnlineUsers = CloneUsers(onlineUsers)
        };

        return ChatEnvelope.Create(PacketType.UserListChanged, dto);
    }

    /// <summary>
    /// Tạo gói UserListChanged (Left) khi một người dùng rời khỏi hệ thống.
    /// </summary>
    public static ChatEnvelope CreateUserLeftEnvelope(UserDto leftUser, IEnumerable<UserDto> onlineUsers)
    {
        ArgumentNullException.ThrowIfNull(leftUser);
        ArgumentNullException.ThrowIfNull(onlineUsers);

        UserDto offlineCopy = CloneUser(leftUser);
        offlineCopy.IsOnline = false;

        var dto = new UserListChangedDto
        {
            ChangeType = UserListChangeType.Left,
            ChangedUser = offlineCopy,
            OnlineUsers = CloneUsers(onlineUsers)
        };

        return ChatEnvelope.Create(PacketType.UserListChanged, dto);
    }

    /// <summary>
    /// Tạo gói UserListChanged (Snapshot) chứa toàn bộ danh sách online hiện tại.
    /// </summary>
    public static ChatEnvelope CreateUserListSnapshotEnvelope(IEnumerable<UserDto> onlineUsers, string? requestId = null)
    {
        ArgumentNullException.ThrowIfNull(onlineUsers);

        var dto = new UserListChangedDto
        {
            ChangeType = UserListChangeType.Snapshot,
            ChangedUser = null,
            OnlineUsers = CloneUsers(onlineUsers)
        };

        return ChatEnvelope.Create(PacketType.UserListChanged, dto, requestId);
    }

    public static UserDto CloneUser(UserDto source)
    {
        return new UserDto
        {
            UserId = source.UserId,
            DisplayName = source.DisplayName,
            AvatarId = source.AvatarId,
            IsOnline = source.IsOnline
        };
    }

    public static List<UserDto> CloneUsers(IEnumerable<UserDto> users)
    {
        return users.Select(CloneUser).ToList();
    }
}
