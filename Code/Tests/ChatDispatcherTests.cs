using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using UDM08.Client;
using UDM08.Client.Services;
using UDM08.Client.ViewModels;
using UDM08.Shared.DTOs;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;
using UDM08.Shared.Protocol;

namespace UDM08.Tests;

[TestClass]
public class ChatDispatcherTests
{
    private static readonly UserDto An = new() { UserId = "an", DisplayName = "An", AvatarId = "avatar_01" };
    private static readonly UserDto Binh = new() { UserId = "binh", DisplayName = "Bình" };

    // Dùng vòng lặp Dispatcher thật để kiểm tra thông báo cho binding WPF từ luồng đọc TCP.
    private static async Task RunOnUiAsync(Func<ChatViewModel, TcpChatService, TcpClient, Task> check)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            var ui = Dispatcher.CurrentDispatcher;
            ui.InvokeAsync(async () =>
            {
                try
                {
                    using var server = new TcpListener(IPAddress.Loopback, 0);
                    server.Start();
                    await using var service = new TcpChatService();
                    await service.ConnectAsync("127.0.0.1", ((IPEndPoint)server.LocalEndpoint).Port);
                    using var peer = await server.AcceptTcpClientAsync();
                    using var model = new ChatViewModel(service, ui);
                    await check(model, service, peer);
                }
                catch (Exception ex) { done.TrySetException(ex); }
                finally { ui.BeginInvokeShutdown(DispatcherPriority.Send); }
            });
            Dispatcher.Run();
            done.TrySetResult();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(15));
    }

    private static async Task UntilAsync(Func<bool> condition, int timeoutSeconds = 5)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        while (!condition()) await Task.Delay(10, timeout.Token);
    }

    private static Task Welcome(NetworkStream stream) =>
        FrameWriter.WriteFrameAsync(stream, ChatEnvelope.Create(PacketType.Welcome, new WelcomeDto
        {
            UserId = "me", DisplayName = "Hậu", AvatarId = "avatar_02",
            OnlineUsers = [new UserDto { UserId = "me" }, An]
        }));

    private static Task Message(NetworkStream stream, UserDto sender, string to = "me", string avatarId = "") =>
        FrameWriter.WriteFrameAsync(stream, ChatEnvelope.Create(PacketType.MessageReceived, new MessageDto
        {
            SenderId = sender.UserId, SenderName = sender.DisplayName, RecipientId = to,
            SenderAvatarId = avatarId,
            Content = "Xin chào 👋", MessageId = "m1", SentAtUtc = DateTimeOffset.UtcNow
        }));

    [TestMethod]
    public Task WelcomeAndMessage_NotifyBindingsOnUiThread() => RunOnUiAsync(async (model, service, peer) =>
    {
        var ui = Dispatcher.CurrentDispatcher;
        var notifications = new List<bool>();
        bool receivedOffUi = false;
        service.MessageReceived += _ => Volatile.Write(ref receivedOffUi, !ui.CheckAccess());
        model.Contacts.CollectionChanged += (_, _) => notifications.Add(ui.CheckAccess());
        model.PropertyChanged += (_, _) => notifications.Add(ui.CheckAccess());
        Assert.IsEmpty(model.Contacts);
        var stream = peer.GetStream();
        await model.StartAsync(new HelloDto { DisplayName = "Hậu", AvatarId = "avatar_02" });
        var hello = await ClientFrameReader.ReadAsync(stream);
        Assert.AreEqual(PacketType.Hello, hello?.Type);
        Assert.AreEqual("Hậu", hello?.GetPayload<HelloDto>()?.DisplayName);
        await Welcome(stream);
        await UntilAsync(() => model.Contacts.Count == 1);
        var contact = model.Contacts.Single();
        Assert.AreEqual(An.UserId, contact.ContactId);
        Assert.AreEqual(An.AvatarId, contact.AvatarId);
        model.SelectedContact = contact;
        contact.PropertyChanged += (_, _) => notifications.Add(ui.CheckAccess());
        model.CurrentMessages.CollectionChanged += (_, _) => notifications.Add(ui.CheckAccess());
        await FrameWriter.WriteFrameAsync(stream, ChatEnvelope.Create(PacketType.TypingIndicator,
            new TypingIndicatorDto { SenderId = "an", RecipientId = "me", IsTyping = true }));
        await UntilAsync(() => model.TypingStatus.Length > 0);
        await Message(stream, An, "other");
        await Message(stream, An);
        await UntilAsync(() => model.CurrentMessages.Count > 0 && Volatile.Read(ref receivedOffUi));
        Assert.AreEqual("Xin chào 👋", model.CurrentMessages.Single().Content);
        Assert.AreEqual(An.AvatarId, model.CurrentMessages.Single().SenderAvatarId);
        Assert.AreEqual(string.Empty, model.TypingStatus);
        Assert.AreEqual(0, contact.UnreadCount);
        Assert.IsNotEmpty(notifications);
        Assert.IsTrue(notifications.All(onUi => onUi));
    });

    [TestMethod]
    public Task Roster_PreservesSelectionHistoryAndUnreadCount() => RunOnUiAsync(async (model, _, peer) =>
    {
        var ui = Dispatcher.CurrentDispatcher;
        bool onUi = true;
        model.Contacts.CollectionChanged += (_, _) => onUi &= ui.CheckAccess();
        var stream = peer.GetStream();
        await Welcome(stream);
        await UntilAsync(() => model.Contacts.Count == 1);
        var selected = model.SelectedContact = model.Contacts.Single();
        await FrameWriter.WriteFrameAsync(stream, ChatEnvelope.Create(PacketType.UserListChanged,
            new UserListChangedDto { ChangeType = UserListChangeType.Joined, ChangedUser = Binh }));
        await UntilAsync(() => model.Contacts.Count == 2);
        var other = model.Contacts.Single(c => c.ContactId == "binh");
        other.PropertyChanged += (_, _) => onUi &= ui.CheckAccess();
        await Message(stream, Binh, avatarId: "avatar_03");
        await UntilAsync(() => other.UnreadCount == 1);
        Assert.AreSame(selected, model.SelectedContact);
        Assert.IsEmpty(model.CurrentMessages);
        await FrameWriter.WriteFrameAsync(stream, ChatEnvelope.Create(PacketType.UserListChanged,
            new UserListChangedDto { OnlineUsers = [Binh, Binh] }));
        await UntilAsync(() => model.SelectedContact is null);
        Assert.AreSame(other, model.Contacts.Single());
        model.SelectedContact = other;
        Assert.AreEqual(0, other.UnreadCount);
        Assert.AreEqual("m1", model.CurrentMessages.Single().MessageId);
        Assert.AreEqual("avatar_03", model.CurrentMessages.Single().SenderAvatarId);
        await FrameWriter.WriteFrameAsync(stream, ChatEnvelope.Create(PacketType.UserListChanged,
            new UserListChangedDto { ChangeType = UserListChangeType.Left, ChangedUser = Binh }));
        await UntilAsync(() => model.Contacts.Count == 0);
        Assert.IsNull(model.SelectedContact);
        Assert.IsTrue(onUi);
    });

    [TestMethod]
    public Task SendAndDisconnect_UpdateStatusOnDispatcher() => RunOnUiAsync(async (model, _, peer) =>
    {
        var ui = Dispatcher.CurrentDispatcher;
        bool onUi = true;
        model.PropertyChanged += (_, _) => onUi &= ui.CheckAccess();
        var stream = peer.GetStream();
        await Welcome(stream);
        await UntilAsync(() => model.Contacts.Count == 1);
        model.SelectedContact = model.Contacts.Single();
        model.DraftMessage = "Chào An";
        model.SendMessageCommand.Execute(null);
        var packet = await ClientFrameReader.ReadAsync(stream);
        Assert.IsNotNull(packet);
        Assert.AreEqual(PacketType.SendMessage, packet.Type);
        Assert.AreEqual("an", packet.GetPayload<SendMessageDto>()?.RecipientId);
        await FrameWriter.WriteFrameAsync(stream, ChatEnvelope.Create(PacketType.MessageAccepted,
            new MessageAcceptedDto { MessageId = "m2" }, packet.RequestId));
        await UntilAsync(() => model.NetworkStatus == "Máy chủ đã nhận tin." && model.DraftMessage == "");
        Assert.IsTrue(model.CurrentMessages.Single().IsSentByMe);
        Assert.AreEqual("avatar_02", model.CurrentMessages.Single().SenderAvatarId);
        model.DraftMessage = "Tin tiếp theo";
        Assert.IsTrue(model.SendMessageCommand.CanExecute(null));
        peer.Close();
        await UntilAsync(() => model.NetworkStatus == "Đã mất kết nối.");
        Assert.IsFalse(model.SendMessageCommand.CanExecute(null));
        Assert.IsTrue(onUi);
    });

    [TestMethod]
    public Task Send_ChangesToUnconfirmedAfterFiveSecondsWithoutRetry() => RunOnUiAsync(async (model, _, peer) =>
    {
        var ui = Dispatcher.CurrentDispatcher;
        var stream = peer.GetStream();
        await Welcome(stream);
        await UntilAsync(() => model.Contacts.Count == 1);
        model.SelectedContact = model.Contacts.Single();
        var timer = Stopwatch.StartNew();
        var first = await SendFromUiAsync(model, stream, "A");
        var message = model.CurrentMessages.Single();
        Assert.AreEqual("Đang gửi", message.DeliveryStatus);
        bool updatedOnUi = false;
        message.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(message.DeliveryStatus)) updatedOnUi = ui.CheckAccess();
        };
        await UntilAsync(() => message.DeliveryStatus == "Chưa xác nhận", timeoutSeconds: 8);
        Assert.IsTrue(timer.Elapsed >= TimeSpan.FromMilliseconds(4900));
        Assert.IsTrue(updatedOnUi);
        Assert.AreEqual("Chưa xác nhận", model.NetworkStatus);

        // Frame kế tiếp phải là tin B, không phải bản gửi lại của tin A.
        var next = await SendFromUiAsync(model, stream, "B");
        Assert.AreNotEqual(first.RequestId, next.RequestId);
        await FrameWriter.WriteFrameAsync(stream, ChatEnvelope.CreateEmpty(PacketType.MessageAccepted, first.RequestId));
        await FrameWriter.WriteFrameAsync(stream, ChatEnvelope.CreateEmpty(PacketType.MessageAccepted, next.RequestId));
        await UntilAsync(() => model.CurrentMessages[1].DeliveryStatus == "Server đã nhận");
        Assert.AreEqual("Chưa xác nhận", message.DeliveryStatus);
        Assert.HasCount(2, model.CurrentMessages);
    });

    [TestMethod]
    public Task Send_LateErrorForFirstMessagePreservesSecondAck() => RunOnUiAsync(async (model, _, peer) =>
    {
        var stream = peer.GetStream();
        await Welcome(stream);
        await UntilAsync(() => model.Contacts.Count == 1);
        model.SelectedContact = model.Contacts.Single();
        var first = await SendFromUiAsync(model, stream, "A");
        var second = await SendFromUiAsync(model, stream, "B");
        Assert.AreNotEqual(first.RequestId, second.RequestId);
        await FrameWriter.WriteFrameAsync(stream, ChatEnvelope.Create(PacketType.MessageAccepted,
            new MessageAcceptedDto { MessageId = "m2" }, second.RequestId));
        await UntilAsync(() => model.NetworkStatus == "Máy chủ đã nhận tin.");
        Assert.AreEqual("Đang gửi", model.CurrentMessages[0].DeliveryStatus);
        Assert.AreEqual("Server đã nhận", model.CurrentMessages[1].DeliveryStatus);

        await FrameWriter.WriteFrameAsync(stream, ChatEnvelope.Create(PacketType.Error,
            new ErrorDto { RequestId = first.RequestId, Message = "Lỗi của A" }, first.RequestId));
        // Đợi cả luồng sự kiện WPF xử lý hết những gói đứng trước tin đến này.
        await Message(stream, An);
        await UntilAsync(() => model.CurrentMessages.Count == 3 && model.CurrentMessages[0].DeliveryStatus != "Đang gửi");
        StringAssert.Contains(model.CurrentMessages[0].DeliveryStatus, "Lỗi của A");
        Assert.AreEqual("Server đã nhận", model.CurrentMessages[1].DeliveryStatus);
        Assert.AreEqual("Máy chủ đã nhận tin.", model.NetworkStatus);
    });

    private static async Task<ChatEnvelope> SendFromUiAsync(ChatViewModel model, NetworkStream stream, string text)
    {
        model.DraftMessage = text;
        Assert.IsTrue(model.SendMessageCommand.CanExecute(null));
        model.SendMessageCommand.Execute(null);
        var packet = await ClientFrameReader.ReadAsync(stream).WaitAsync(TimeSpan.FromSeconds(3));
        Assert.IsNotNull(packet);
        Assert.AreEqual(PacketType.SendMessage, packet.Type);
        Assert.AreEqual(text, packet.GetPayload<SendMessageDto>()?.Content);
        return packet;
    }

    [TestMethod]
    public Task MainWindow_BindsLiveContactsAndMessagesWithoutSampleData() => RunOnUiAsync(async (model, _, peer) =>
    {
        var window = new MainWindow(model);
        try
        {
            await Dispatcher.Yield(DispatcherPriority.Background);
            var lists = FindLists(window).ToList();
            var contacts = lists.OfType<ListBox>().Single(c => c.ItemsSource == model.Contacts);
            Assert.IsEmpty(contacts.Items);
            var stream = peer.GetStream();
            await Welcome(stream);
            await UntilAsync(() => contacts.Items.Count == 1);
            contacts.SelectedIndex = 0;
            await UntilAsync(() => model.SelectedContact?.ContactId == "an");
            await Message(stream, An);
            await UntilAsync(() => model.CurrentMessages.Count == 1);
            var messages = lists.Single(c => c.ItemsSource == model.CurrentMessages);
            Assert.AreSame(model.CurrentMessages.Single(), messages.Items[0]);
        }
        finally { window.Close(); }
    });

    private static IEnumerable<ItemsControl> FindLists(DependencyObject root)
    {
        if (root is ItemsControl list) yield return list;
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            foreach (var item in FindLists(child)) yield return item;
    }

    [TestMethod]
    public Task Dispose_SkipsQueuedAndLaterPackets() => RunOnUiAsync(async (model, service, peer) =>
    {
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.PacketReceived += p => (p.Type == PacketType.Welcome ? first : second).TrySetResult();
        var stream = peer.GetStream();
        // Chặn luồng UI đến khi luồng nhận đã xếp Welcome vào hàng đợi.
        await Dispatcher.CurrentDispatcher.InvokeAsync(() =>
        {
            stream.Write(FrameWriter.BuildFrame(ChatEnvelope.Create(PacketType.Welcome,
                new WelcomeDto { UserId = "me", OnlineUsers = [An] })));
            Assert.IsTrue(first.Task.Wait(TimeSpan.FromSeconds(3)));
            model.Dispose();
        });
        await Message(stream, An);
        await second.Task.WaitAsync(TimeSpan.FromSeconds(3));
        await Dispatcher.Yield(DispatcherPriority.Background);
        Assert.IsEmpty(model.Contacts);
        Assert.AreEqual(string.Empty, model.NetworkStatus);
    });
}
