using UDM08.Shared.DTOs;

namespace Server.Chat;

public static class SenderIdentityGuard {

    // lấy thông tin người gửi chính thức từ phiên đăng nhập trên Server
    public static UserDto? ResolveAuthenticatedSender(UserDto? sessionUser) {

        if (sessionUser == null || string.IsNullOrWhiteSpace(sessionUser.UserId)) {

            return null;

        }

        return new UserDto {
            UserId = sessionUser.UserId.Trim(),
            DisplayName = sessionUser.DisplayName?.Trim() ?? string.Empty,
            AvatarId = sessionUser.AvatarId?.Trim() ?? string.Empty,
            IsOnline = true
        };

    }

    // trả về true nếu gói tin có gửi kèm SenderId nhưng khác với phiên thật
    public static bool IsSpoofedSenderId(string sessionUserId, string? claimedSenderId) {

        if (string.IsNullOrWhiteSpace(claimedSenderId)) {

            return false;

        }

        return !string.Equals(sessionUserId.Trim(), claimedSenderId.Trim(), StringComparison.Ordinal);

    }

}
