using System.Globalization;
using System.Text.Json;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace Server.Presence;

/// <summary>
/// Dịch vụ quản lý hồ sơ phiên người dùng đang online ở phía Server:
/// xử lý gói Hello, kiểm tra tên hợp lệ / không trùng khi đang online, kiểm tra AvatarId và cấp gói Welcome.
/// </summary>
public sealed class PresenceService
{
    private static readonly string[] DefaultAvatarIds =
    {
        "avatar_01",
        "avatar_02",
        "avatar_03",
        "avatar_04",
        "avatar_05",
        "avatar_06",
        "avatar_07",
        "avatar_08",
        "avatar_09"
    };

    private readonly object _syncRoot = new();
    private readonly HashSet<string> _validAvatarIds;
    private readonly Dictionary<string, UserDto> _sessionsBySessionId = new(StringComparer.Ordinal);
    private readonly Dictionary<string, UserDto> _usersByUserId = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _displayNameToSessionId = new(StringComparer.OrdinalIgnoreCase);

    public PresenceService(IEnumerable<string>? validAvatarIds = null)
    {
        IEnumerable<string> source = validAvatarIds ?? DefaultAvatarIds;
        _validAvatarIds = new HashSet<string>(
            source.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id.Trim().ToLowerInvariant()),
            StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Số lượng người dùng đang online hiện tại.
    /// </summary>
    public int OnlineCount
    {
        get
        {
            lock (_syncRoot)
            {
                return _usersByUserId.Count;
            }
        }
    }

    /// <summary>
    /// Xử lý gói tin ChatEnvelope kiểu Hello từ một kết nối Client.
    /// </summary>
    public HelloHandlingResult HandleHello(string sessionId, ChatEnvelope? envelope)
    {
        string requestId = string.IsNullOrWhiteSpace(envelope?.RequestId)
            ? Guid.NewGuid().ToString("N")
            : envelope.RequestId;

        if (envelope is null)
        {
            return HelloHandlingResult.Failure(
                ErrorCode.InvalidPayload,
                "Gói tin Hello không được để trống.",
                requestId);
        }

        if (envelope.Type != PacketType.Hello)
        {
            return HelloHandlingResult.Failure(
                ErrorCode.UnsupportedMessageType,
                "Loại gói tin không đúng định dạng Hello.",
                requestId);
        }

        HelloDto? helloDto;
        try
        {
            helloDto = envelope.GetPayload<HelloDto>();
        }
        catch (JsonException)
        {
            return HelloHandlingResult.Failure(
                ErrorCode.InvalidJson,
                "Nội dung JSON của gói Hello không hợp lệ.",
                requestId);
        }

        return HandleHello(sessionId, helloDto, requestId);
    }

    /// <summary>
    /// Xử lý đăng ký hồ sơ phiên từ HelloDto: kiểm tra tên, AvatarId, chống trùng tên online và tạo gói Welcome.
    /// </summary>
    public HelloHandlingResult HandleHello(string sessionId, HelloDto? hello, string? requestId = null)
    {
        string resolvedRequestId = string.IsNullOrWhiteSpace(requestId)
            ? Guid.NewGuid().ToString("N")
            : requestId;

        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return HelloHandlingResult.Failure(
                ErrorCode.InvalidPayload,
                "Mã phiên kết nối (sessionId) không hợp lệ.",
                resolvedRequestId);
        }

        if (hello is null)
        {
            return HelloHandlingResult.Failure(
                ErrorCode.InvalidPayload,
                "Thiếu dữ liệu hồ sơ HelloDto.",
                resolvedRequestId);
        }

        // 1. Kiểm tra tên hiển thị hợp lệ (không rỗng, không ký tự điều khiển, độ dài Unicode 2..32).
        if (!TryNormalizeDisplayName(hello.DisplayName, out string normalizedName, out string nameError))
        {
            return HelloHandlingResult.Failure(
                ErrorCode.InvalidDisplayName,
                nameError,
                resolvedRequestId);
        }

        // 2. Kiểm tra AvatarId thuộc danh sách preset hợp lệ.
        if (!TryNormalizeAvatarId(hello.AvatarId, out string normalizedAvatarId))
        {
            return HelloHandlingResult.Failure(
                ErrorCode.InvalidAvatarId,
                "AvatarId không hợp lệ hoặc không tồn tại trong bộ ảnh hệ thống.",
                resolvedRequestId);
        }

        UserDto createdUser;
        List<UserDto> snapshot;

        // 3. Kiểm tra trùng phiên / trùng tên đang online và đăng ký vào RAM (an toàn đa luồng).
        lock (_syncRoot)
        {
            if (_sessionsBySessionId.ContainsKey(sessionId))
            {
                return HelloHandlingResult.Failure(
                    ErrorCode.DuplicateHello,
                    "Kết nối này đã hoàn tất đăng nhập Hello trước đó.",
                    resolvedRequestId);
            }

            if (_displayNameToSessionId.ContainsKey(normalizedName))
            {
                return HelloHandlingResult.Failure(
                    ErrorCode.DisplayNameTaken,
                    $"Tên hiển thị \"{normalizedName}\" đang được người dùng khác sử dụng.",
                    resolvedRequestId);
            }

            createdUser = new UserDto
            {
                UserId = Guid.NewGuid().ToString("N"),
                DisplayName = normalizedName,
                AvatarId = normalizedAvatarId,
                IsOnline = true
            };

            _sessionsBySessionId[sessionId] = createdUser;
            _usersByUserId[createdUser.UserId] = createdUser;
            _displayNameToSessionId[normalizedName] = sessionId;

            snapshot = BuildOnlineUsersSnapshotLocked();
        }

        // 4. Tạo gói Welcome trả về người gửi và gói UserListChanged (Joined) để phát cho người khác.
        var welcomeDto = new WelcomeDto
        {
            UserId = createdUser.UserId,
            DisplayName = createdUser.DisplayName,
            AvatarId = createdUser.AvatarId,
            OnlineUsers = snapshot
        };

        ChatEnvelope welcomeEnvelope = ChatEnvelope.Create(
            PacketType.Welcome,
            welcomeDto,
            resolvedRequestId);

        var joinedDto = new UserListChangedDto
        {
            ChangeType = UserListChangeType.Joined,
            ChangedUser = CloneUser(createdUser),
            OnlineUsers = CloneUsers(snapshot)
        };

        ChatEnvelope joinedEnvelope = ChatEnvelope.Create(PacketType.UserListChanged, joinedDto);

        return HelloHandlingResult.Success(
            CloneUser(createdUser),
            welcomeDto,
            welcomeEnvelope,
            joinedEnvelope);
    }

    /// <summary>
    /// Xóa hồ sơ phiên khi Client ngắt kết nối hoặc gửi Goodbye, giải phóng tên hiển thị.
    /// </summary>
    public UserDto? RemoveSession(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return null;
        }

        lock (_syncRoot)
        {
            if (!_sessionsBySessionId.Remove(sessionId, out UserDto? removed))
            {
                return null;
            }

            _usersByUserId.Remove(removed.UserId);
            _displayNameToSessionId.Remove(removed.DisplayName);

            UserDto offlineCopy = CloneUser(removed);
            offlineCopy.IsOnline = false;
            return offlineCopy;
        }
    }

    /// <summary>
    /// Lấy bản sao danh sách tất cả người dùng đang online.
    /// </summary>
    public IReadOnlyList<UserDto> GetOnlineUsers()
    {
        lock (_syncRoot)
        {
            return BuildOnlineUsersSnapshotLocked();
        }
    }

    /// <summary>
    /// Tra cứu người dùng đang online theo sessionId.
    /// </summary>
    public UserDto? GetUserBySessionId(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return null;
        }

        lock (_syncRoot)
        {
            return _sessionsBySessionId.TryGetValue(sessionId, out UserDto? user)
                ? CloneUser(user)
                : null;
        }
    }

    /// <summary>
    /// Tra cứu người dùng đang online theo UserId.
    /// </summary>
    public UserDto? GetUserById(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return null;
        }

        lock (_syncRoot)
        {
            return _usersByUserId.TryGetValue(userId, out UserDto? user)
                ? CloneUser(user)
                : null;
        }
    }

    /// <summary>
    /// Kiểm tra tên hiển thị đã có người dùng nào đang online sử dụng hay chưa (không phân biệt hoa/thường).
    /// </summary>
    public bool IsDisplayNameOnline(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            return false;
        }

        lock (_syncRoot)
        {
            return _displayNameToSessionId.ContainsKey(displayName.Trim());
        }
    }

    private bool TryNormalizeDisplayName(string? displayName, out string normalizedName, out string errorMessage)
    {
        normalizedName = string.Empty;

        if (string.IsNullOrWhiteSpace(displayName))
        {
            errorMessage = "Tên hiển thị không được để trống.";
            return false;
        }

        string trimmed = displayName.Trim();

        if (trimmed.Any(char.IsControl))
        {
            errorMessage = "Tên hiển thị không được chứa ký tự điều khiển hoặc xuống dòng.";
            return false;
        }

        int charCount = new StringInfo(trimmed).LengthInTextElements;

        if (charCount < ProtocolConstants.MinDisplayNameLength)
        {
            errorMessage = $"Tên hiển thị phải có ít nhất {ProtocolConstants.MinDisplayNameLength} ký tự.";
            return false;
        }

        if (charCount > ProtocolConstants.MaxDisplayNameLength)
        {
            errorMessage = $"Tên hiển thị không được vượt quá {ProtocolConstants.MaxDisplayNameLength} ký tự.";
            return false;
        }

        normalizedName = trimmed;
        errorMessage = string.Empty;
        return true;
    }

    private bool TryNormalizeAvatarId(string? avatarId, out string normalizedAvatarId)
    {
        normalizedAvatarId = string.Empty;

        if (string.IsNullOrWhiteSpace(avatarId))
        {
            return false;
        }

        string candidate = avatarId.Trim().ToLowerInvariant();
        if (!_validAvatarIds.Contains(candidate))
        {
            return false;
        }

        normalizedAvatarId = candidate;
        return true;
    }

    private List<UserDto> BuildOnlineUsersSnapshotLocked()
    {
        return _usersByUserId.Values
            .OrderBy(u => u.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .Select(CloneUser)
            .ToList();
    }

    private static UserDto CloneUser(UserDto source)
    {
        return new UserDto
        {
            UserId = source.UserId,
            DisplayName = source.DisplayName,
            AvatarId = source.AvatarId,
            IsOnline = source.IsOnline
        };
    }

    private static List<UserDto> CloneUsers(IEnumerable<UserDto> users)
    {
        return users.Select(CloneUser).ToList();
    }
}
