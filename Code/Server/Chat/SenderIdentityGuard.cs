using UDM08.Shared.DTOs;

namespace Server.Chat;

public static class SenderIdentityGuard {

    // chuẩn hóa thông tin người gửi trực tiếp từ phiên đã đăng nhập trên Server
    public static UserDto? ResolveAuthenticatedSender(UserDto? sessionUser) {

        if (sessionUser == null || string.IsNullOrWhiteSpace(sessionUser.UserId)) {

            return null;

        }

        UserDto authenticated = new UserDto {
            UserId = sessionUser.UserId.Trim(),
            DisplayName = sessionUser.DisplayName?.Trim() ?? string.Empty,
            AvatarId = sessionUser.AvatarId?.Trim() ?? string.Empty,
            IsOnline = true
        };

        return authenticated;

    }

}
