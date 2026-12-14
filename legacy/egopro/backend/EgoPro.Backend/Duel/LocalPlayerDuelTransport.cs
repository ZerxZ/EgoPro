using System.Net;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.AgentBridge;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Backend;

/// <summary>
/// 只用于本地主玩家的完整消息帧。原包先由 DuelClientPacketTracker 记录，
/// 再将同构的连锁排序请求交给 AgentBridge 的卡片排序处理器。
/// </summary>
public sealed class LocalPlayerDuelTransport : INetworkTransport
{
    private readonly InMemoryNetworkTransport _inner;
    private readonly object _submission = new();
    private byte[]? _counterResponse;

    public LocalPlayerDuelTransport(InMemoryNetworkTransport inner)
    {
        _inner = inner;
        _inner.DataReceived += ReceivePacket;
    }

    public event Action? Connected { add => _inner.Connected += value; remove => _inner.Connected -= value; }
    public event Action<Exception?>? Disconnected { add => _inner.Disconnected += value; remove => _inner.Disconnected -= value; }
    public event Action<byte[]>? DataReceived;
    public bool IsConnected => _inner.IsConnected;
    public IPAddress RemoteIPAddress => _inner.RemoteIPAddress;
    public bool IsMessageFramed => _inner.IsMessageFramed;
    public void BeginReceive() => _inner.BeginReceive();

    private void ReceivePacket(byte[] packet)
    {
        if (packet.Length >= 4 && packet[0] == (byte)StocMessage.GameMsg &&
            packet[1] == (byte)GameMessage.SortChain && packet[3] > 0 && packet.Length == 4 + packet[3] * 7)
        {
            packet = (byte[])packet.Clone();
            packet[1] = (byte)GameMessage.SortCard;
        }
        DataReceived?.Invoke(packet);
    }

    /// <summary>
    /// AgentBridge 在 SubmitActionAsync 的首次 await 前同步校验票据并发送响应。
    /// 仅在这段同步调用栈内替换一次自动分配响应。后台收包、其他座位、超时及重试均不共享替换状态。
    /// </summary>
    public Task<AgentActionResult>? TrySubmitCounters(AgentDuelSession session, AgentPendingPrompt prompt,
        DuelClientPacketTracker.SelectCounterMeta? meta, int? start, IReadOnlyList<int>? amounts, CancellationToken ct)
    {
        if (prompt.PromptType != "select_counter" || meta?.Cards.Count != prompt.Choices.Count) return null;
        byte[]? response = DuelCounterResponse.Create(meta, start, amounts);
        if (response is null) return null;

        lock (_submission)
        {
            ct.ThrowIfCancellationRequested();
            if (session.GetPendingPrompt()?.PromptId != prompt.PromptId) return null;
            _counterResponse = response;
            try
            {
                return session.SubmitActionAsync(actionIndex: 0, expectedPromptId: prompt.PromptId,
                    waitSettleMs: 60, cancellationToken: ct);
            }
            finally { _counterResponse = null; }
        }
    }

    private byte[]? TakeResponse(ReadOnlySpan<byte> packet)
    {
        if (packet.IsEmpty || packet[0] != (byte)CtosMessage.Response || !Monitor.IsEntered(_submission) ||
            _counterResponse is not { } response || response.Length != packet.Length) return null;
        _counterResponse = null;
        return response;
    }

    public void BeginSend(byte[] data) => _inner.BeginSend(TakeResponse(data) ?? data);

    public Task SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return _inner.SendAsync(TakeResponse(data.Span) is { } response ? response : data, cancellationToken);
    }

    public void Close(Exception? error = null)
    {
        _inner.DataReceived -= ReceivePacket;
        _inner.Close(error);
    }

    public void Dispose() => Close();
}
