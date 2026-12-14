using System.Buffers.Binary;
using System.Net;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.AgentBridge;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Protocol;

/// <summary>仅限本地真人。保留 AgentBridge 的询问与退票语义，适配默认自动处理的两类应答。</summary>
internal sealed class PlayerConnection : INetworkTransport
{
    private readonly InMemoryNetworkTransport _wire;
    private readonly PlayerBoard _board;
    private readonly Lock _submitting = new();
    private byte[]? _counters;

    public PlayerConnection(InMemoryNetworkTransport wire, PlayerBoard board)
    {
        _wire = wire;
        _board = board;
        wire.DataReceived += Receive;
    }

    private void Receive(byte[] packet)
    {
        _board.Observe(packet);
        // 两种排序同构。先记录真正种类，再走通用排序入口，避免连锁被自动提交为原序。
        if (packet is [(byte)StocMessage.GameMsg, (byte)GameMessage.SortChain, ..])
            packet[1] = (byte)GameMessage.SortCard;
        DataReceived?.Invoke(packet);
    }

    public event Action? Connected { add => _wire.Connected += value; remove => _wire.Connected -= value; }
    public event Action<Exception?>? Disconnected { add => _wire.Disconnected += value; remove => _wire.Disconnected -= value; }
    public event Action<byte[]>? DataReceived;
    public bool IsConnected => _wire.IsConnected;
    public IPAddress RemoteIPAddress => _wire.RemoteIPAddress;
    public bool IsMessageFramed => _wire.IsMessageFramed;
    public void BeginReceive() => _wire.BeginReceive();
    public void Close(Exception? error = null)
    {
        _wire.DataReceived -= Receive;
        _wire.Close(error);
    }
    public void Dispose() => Close();

    public Task<AgentActionResult>? Reply(AgentDuelSession session, long expectedId, PlayerPrompt prompt,
        int[] picks, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Task<AgentActionResult> Submit(int[] indices) => session.SubmitActionAsync(null, indices, expectedId,
            detail: AgentObservationDetail.None, waitSettleMs: 0, cancellationToken: token);

        if (prompt.Type == "select_counter")
        {
            var allocation = Allocate(prompt, picks);
            if (allocation == null) return null;
            lock (_submitting)
            {
                // 上游在首次 await 前同步复验 expectedId 并发送。替换仅在该次同步调用中生效。
                _counters = allocation;
                try { return Submit([0]); }
                finally { _counters = null; }
            }
        }
        if (prompt.Type is "sort_card" or "sort_chain")
        {
            if (picks.Length == 1 && picks[0] == prompt.Max) return Submit([]);
            if (picks.Length != prompt.Max || picks.Distinct().Count() != prompt.Max) return null;
            int[] ranks = new int[prompt.Max];
            for (int i = 0; i < picks.Length; i++)
            {
                if ((uint)picks[i] >= ranks.Length) return null;
                ranks[picks[i]] = i;
            }
            return Submit(ranks);
        }
        if (picks.Length > prompt.Choices.Length || picks.Length > 1 && !prompt.Multi ||
            picks.Length == 0 && !prompt.CanCancel && !(prompt.Multi && prompt.Min == 0) ||
            picks.Length != picks.Distinct().Count() ||
            picks.Any(i => !prompt.Choices.Any(c => c.Index == i))) return null;
        return Submit(picks);
    }

    private static byte[]? Allocate(PlayerPrompt prompt, int[] picks)
    {
        if (picks.Length != prompt.Max || prompt.Choices.Length is < 1 or > 32) return null;
        ushort[] amounts = new ushort[prompt.Choices.Length];
        foreach (int i in picks)
        {
            if ((uint)i >= amounts.Length || amounts[i] >= prompt.Choices[i].Value) return null;
            amounts[i]++;
        }
        var result = new byte[1 + 2 * amounts.Length];
        result[0] = (byte)CtosMessage.Response;
        for (int i = 0; i < amounts.Length; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(1 + 2 * i), amounts[i]);
        return result;
    }

    private byte[]? ManualResponse(ReadOnlySpan<byte> outgoing)
    {
        if (!_submitting.IsHeldByCurrentThread || _counters == null ||
            outgoing is not [(byte)CtosMessage.Response, ..]) return null;
        if (outgoing.Length != _counters.Length) throw new InvalidDataException("指示物应答长度不符");
        var data = _counters;
        _counters = null;
        return data;
    }

    public void BeginSend(byte[] data) => _wire.BeginSend(ManualResponse(data) ?? data);

    public Task SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default) =>
        _wire.SendAsync(ManualResponse(data.Span) is { } manual ? manual : data, cancellationToken);
}
