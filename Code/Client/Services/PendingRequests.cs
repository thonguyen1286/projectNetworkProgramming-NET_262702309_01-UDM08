using System.Collections.Concurrent;
using UDM08.Shared.Enums;
using UDM08.Shared.Packets;

namespace UDM08.Client.Services;

internal sealed class PendingRequests
{
    private readonly ConcurrentDictionary<string, TaskCompletionSource<ChatEnvelope>> requests =
        new(StringComparer.Ordinal);

    public Task<ChatEnvelope> Register(string requestId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requestId);
        // Không chạy tiếp mã của bên gửi ngay trên luồng nhận TCP.
        var source = new TaskCompletionSource<ChatEnvelope>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!requests.TryAdd(requestId, source))
            throw new InvalidOperationException("RequestId đang được sử dụng.");
        return source.Task;
    }

    public bool TryComplete(ChatEnvelope response)
    {
        if (response.Type is not (PacketType.MessageAccepted or PacketType.Error)
            || string.IsNullOrWhiteSpace(response.RequestId)) return false;

        return requests.TryRemove(response.RequestId, out var source) && source.TrySetResult(response);
    }

    public void Cancel(string requestId)
    {
        if (requests.TryRemove(requestId, out var source))
            source.TrySetCanceled();
    }

    public void CancelAll()
    {
        foreach (string requestId in requests.Keys)
            Cancel(requestId);
    }
}
