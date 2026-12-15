using System.Buffers.Binary;
using System.Collections.Concurrent;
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
    private readonly record struct Delivery(byte[]? Packet, SeatCards? Partner, Exception? Error = null);
    private readonly ConcurrentQueue<Delivery> _inbox = new();
    private Delivery? _battle;
    private readonly LocalHands? _hands;
    private readonly PartnerGuard? _guard;
    public SeatCards? Partner { get; private set; }
    private volatile bool _started;
    private byte[]? _counters;

    public PlayerConnection(InMemoryNetworkTransport wire, PlayerBoard board, LocalHands? hands = null,
        PartnerGuard? guard = null)
    {
        _wire = wire;
        _board = board;
        _hands = hands;
        _guard = guard;
        if (guard != null) guard.Review += Queue;
        wire.DataReceived += Receive;
        wire.Disconnected += DisconnectedFromRoom;
    }

    private void Queue(byte[] packet) => _inbox.Enqueue(new(packet, _hands?.Snapshot()[0]));

    private void DisconnectedFromRoom(Exception? error)
    {
        // 两席都必须先处理已收的最后一次费用、伤害和胜负。入座时还没有分段消费循环。
        if (_started) _inbox.Enqueue(new(null, null, error));
        else Disconnected?.Invoke(error);
    }

    private void Receive(byte[] packet)
    {
        if (_guard != null && (SeatMeter.Identify(packet) != Question.None || PartnerGuard.IsSelectionHint(packet))) return;
        // 入座、提交卡组和猜拳仍然直通。开局后只由房间循环按协议顺序驱动真人席。
        if (packet is [(byte)StocMessage.GameMsg, (byte)GameMessage.Start, ..]) _started = true;
        if (_started) Queue(packet);
        else Deliver(packet);
    }

    // AgentBridge 一次 Update 会吃完整个缓冲区。把回合交接、召唤和连锁切开，
    // 保证先读到目标仍在场的快照。收包线程与前端演出时钟彼此独立。
    public bool Advance()
    {
        Delivery item = default;
        while (_battle.HasValue || _inbox.TryDequeue(out item))
        {
            if (_battle is { } held)
            {
                item = held;
                _battle = null;
            }
            if (item.Packet is not { } packet)
            {
                Disconnected?.Invoke(item.Error);
                return false;
            }
            // Battle 与 Damage 可以分两轮送达。只查看后一包，不提前消费询问或改变盘面。
            ReadOnlySpan<byte> following = default;
            if (packet is [(byte)StocMessage.GameMsg, (byte)GameMessage.Battle, ..] && packet.Length == 28)
            {
                if (!_inbox.TryPeek(out var next))
                {
                    _battle = item;
                    return false;
                }
                if (next.Packet is [(byte)StocMessage.GameMsg, (byte)GameMessage.Damage, ..])
                    following = next.Packet;
            }
            Partner = item.Partner;
            Deliver(packet, following);
            if (packet is not [(byte)StocMessage.GameMsg, var op, ..]) continue;
            if ((GameMessage)op is GameMessage.NewPhase or GameMessage.Summoned or GameMessage.SpSummoned
                or GameMessage.FlipSummoned or GameMessage.Chained or GameMessage.ChainSolved
                or GameMessage.Attack or GameMessage.Battle or GameMessage.Damage or GameMessage.Recover or GameMessage.PayLpCost)
                return true;
        }
        return false;
    }

    private void Deliver(byte[] packet, ReadOnlySpan<byte> following = default)
    {
        _board.Observe(packet, following);
        if (packet is [(byte)StocMessage.GameMsg, (byte)GameMessage.ShuffleSetCard, ..])
        {
            packet = (byte[])packet.Clone();
            if (!SetCardShuffle.PrepareForAgent(packet))
                throw new InvalidDataException("盖卡重排位置无效");
        }
        else if (packet is [(byte)StocMessage.GameMsg, (byte)GameMessage.Swap, ..])
        {
            // 账本、演出与其他订阅者读取原包，只有 AgentBridge 使用目的位置朝向。
            packet = (byte[])packet.Clone();
            if (!PublicFieldFaces.PrepareSwapForAgent(packet))
                throw new InvalidDataException("场卡交换位置无效");
        }
        // 两种排序同构。先记录真正种类，再走通用排序入口，避免连锁被自动提交为原序。
        else if (packet is [(byte)StocMessage.GameMsg, (byte)GameMessage.SortChain, ..])
            packet[1] = (byte)GameMessage.SortCard;
        DataReceived?.Invoke(packet);
    }

    public event Action? Connected { add => _wire.Connected += value; remove => _wire.Connected -= value; }
    public event Action<Exception?>? Disconnected;
    public event Action<byte[]>? DataReceived;
    public bool IsConnected => _wire.IsConnected;
    public IPAddress RemoteIPAddress => _wire.RemoteIPAddress;
    public bool IsMessageFramed => _wire.IsMessageFramed;
    public void BeginReceive() => _wire.BeginReceive();
    public void Close(Exception? error = null)
    {
        _wire.DataReceived -= Receive;
        _wire.Disconnected -= DisconnectedFromRoom;
        if (_guard != null) _guard.Review -= Queue;
        else _wire.Close(error);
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
        if (prompt.Sum is not null && !prompt.AnalyzeSum(picks).CanSubmit) return null;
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

    // 智能保护的入座、卡组与准备完全由 WindBot 负责。镜像席只能应答交接的询问。
    private bool Allow(ReadOnlySpan<byte> data) =>
        _guard is null || _started && _guard.ClaimAnswer(data);

    public void BeginSend(byte[] data)
    {
        var outgoing = ManualResponse(data) ?? data;
        if (Allow(outgoing)) _wire.BeginSend(outgoing);
    }

    public Task SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
    {
        if (ManualResponse(data.Span) is { } manual) data = manual;
        return Allow(data.Span) ? _wire.SendAsync(data, cancellationToken) : Task.CompletedTask;
    }
}
