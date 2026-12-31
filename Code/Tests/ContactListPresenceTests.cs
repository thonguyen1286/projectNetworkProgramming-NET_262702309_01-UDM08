using System.Windows.Threading;
using UDM08.Client.Services;
using UDM08.Client.ViewModels;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;

namespace UDM08.Tests;

/// <summary>
/// Kiểm thử cập nhật danh bạ online theo thời gian thực khi nhận UserListChanged trên Client (TV6 - SCRUM-141).
/// </summary>
[TestClass]
public sealed class ContactListPresenceTests
{
    private sealed class StubChatClient : IChatClientService
    {
        public bool IsConnected { get; set; } = true;
        public event Action<ChatEnvelope>? PacketReceived;
#pragma warning disable CS0067
        public event Action<ChatEnvelope>? MessageReceived;
        public event Action<ChatEnvelope>? ResponseReceived;
        public event Action<ChatEnvelope>? UserListChanged;
        public event Action<ChatEnvelope>? TypingReceived;
        public event Action<ChatEnvelope>? SessionPacketReceived;
#pragma warning restore CS0067
        public event Action<Exception>? ConnectionLost;

        public void RaisePacket(ChatEnvelope packet) => PacketReceived?.Invoke(packet);
        public void RaiseLost() => ConnectionLost?.Invoke(new IOException("Mất kết nối"));
        public Task ConnectAsync(string ip, int port, CancellationToken ct = default) => Task.CompletedTask;
        public Task DisconnectAsync() => Task.CompletedTask;
        public Task SendAsync(ChatEnvelope packet, CancellationToken ct = default) => Task.CompletedTask;
        public Task<MessageSendResult> SendMessageAsync(SendMessageDto request, CancellationToken ct = default)
            => Task.FromResult(new MessageSendResult("req-1", null));
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private static void RunOnSta(Action<ChatViewModel, StubChatClient, Action> body)
    {
        Exception? caught = null;
        var thread = new Thread(() =>
        {
            Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
            var client = new StubChatClient();
            using var vm = new ChatViewModel(client, dispatcher);
            void Flush() => dispatcher.Invoke(() => { }, DispatcherPriority.Background);

            try
            {
                // Đăng nhập phiên hiện tại (u-me) với danh sách ban đầu có 1 người khác (u-1).
                client.RaisePacket(ChatEnvelope.Create(PacketType.Welcome, new WelcomeDto
                {
                    UserId = "u-me",
                    DisplayName = "Thái Châu",
                    AvatarId = "avatar_01",
                    OnlineUsers =
                    [
                        new UserDto { UserId = "u-me", DisplayName = "Thái Châu", AvatarId = "avatar_01", IsOnline = true },
                        new UserDto { UserId = "u-1", DisplayName = "Nguyễn Thọ", AvatarId = "avatar_02", IsOnline = true }
                    ]
                }));
                Flush();
                body(vm, client, Flush);
            }
            catch (Exception ex) { caught = ex; }
            finally { dispatcher.InvokeShutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (caught is not null) throw new AssertFailedException(caught.Message, caught);
    }

    [TestMethod]
    public void UserListChanged_JoinedMoiVaLapLai_CapNhatKhongNhanDoi()
    {
        RunOnSta((vm, client, flush) =>
        {
            Assert.HasCount(1, vm.Contacts);
            Assert.AreEqual("1 online", vm.OnlineCountText);

            var joinedUser = new UserDto { UserId = "u-2", DisplayName = "Duy Anh", AvatarId = "avatar_03", IsOnline = true };
            var pkt = ChatEnvelope.Create(PacketType.UserListChanged, new UserListChangedDto
            {
                ChangeType = UserListChangeType.Joined,
                ChangedUser = joinedUser
            });

            // Nhận Joined 2 lần liên tiếp cùng 1 UserId -> chỉ xuất hiện đúng 1 lần, không nhân đôi.
            client.RaisePacket(pkt);
            client.RaisePacket(pkt);
            flush();

            Assert.HasCount(2, vm.Contacts);
            Assert.AreEqual("2 online", vm.OnlineCountText);
            Assert.AreEqual(1, vm.Contacts.Count(c => c.ContactId == "u-2"));
        });
    }

    [TestMethod]
    public void UserListChanged_Left_XoaKhoiDanhBaVaGiamSoOnline()
    {
        RunOnSta((vm, client, flush) =>
        {
            client.RaisePacket(ChatEnvelope.Create(PacketType.UserListChanged, new UserListChangedDto
            {
                ChangeType = UserListChangeType.Left,
                ChangedUser = new UserDto { UserId = "u-1", DisplayName = "Nguyễn Thọ", AvatarId = "avatar_02", IsOnline = false }
            }));
            flush();

            Assert.HasCount(0, vm.Contacts);
            Assert.AreEqual("0 online", vm.OnlineCountText);
            Assert.IsTrue(vm.HasNoContacts);
        });
    }

    [TestMethod]
    public void UserListChanged_Snapshot_DongBoDanhSachVaGiuNguyenUnreadCount()
    {
        RunOnSta((vm, client, flush) =>
        {
            vm.Contacts[0].UnreadCount = 3;

            client.RaisePacket(ChatEnvelope.Create(PacketType.UserListChanged, new UserListChangedDto
            {
                ChangeType = UserListChangeType.Snapshot,
                OnlineUsers =
                [
                    new UserDto { UserId = "u-me", DisplayName = "Thái Châu", AvatarId = "avatar_01", IsOnline = true },
                    new UserDto { UserId = "u-1", DisplayName = "Nguyễn Thọ", AvatarId = "avatar_02", IsOnline = true },
                    new UserDto { UserId = "u-3", DisplayName = "Trương Hậu", AvatarId = "avatar_04", IsOnline = true }
                ]
            }));
            flush();

            Assert.HasCount(2, vm.Contacts);
            Assert.AreEqual("2 online", vm.OnlineCountText);
            Assert.AreEqual(3, vm.Contacts.First(c => c.ContactId == "u-1").UnreadCount);
        });
    }

    [TestMethod]
    public void ConnectionLost_CapNhatOnlineCountVeKhong()
    {
        RunOnSta((vm, client, flush) =>
        {
            client.RaiseLost();
            flush();

            Assert.AreEqual(0, vm.OnlineContactsCount);
            Assert.AreEqual("0 online", vm.OnlineCountText);
        });
    }
}
