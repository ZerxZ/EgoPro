using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Net;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Protocol;

/// <summary>仅限 A2 的本地连接。WindBot 先决策，涉及共享场地的答复在送达核心前交还玩家。</summary>
internal sealed class PartnerGuard : INetworkTransport
{
    private readonly InMemoryNetworkTransport _wire;
    private readonly Lock _sync = new();
    private readonly PartnerField _field = new();
    private byte[]? _question, _pendingHint, _questionHint;
    private byte[]? _heldResponse;
    private bool _manual;
    private int _proposal;
    private bool _awaitingPlayer, _awaitingBot, _lastWasPlayer;
    private GameMessage _message;
    public event Action<byte[]>? Review;
    public bool Manual { get { lock (_sync) return _manual; } }

    public PartnerGuard(InMemoryNetworkTransport wire)
    {
        _wire = wire;
        wire.DataReceived += Observe;
    }

    private void Observe(byte[] packet)
    {
        bool review = false;
        if (packet is [(byte)StocMessage.GameMsg, (byte)GameMessage.Retry, ..])
        {
            lock (_sync)
            {
                review = _lastWasPlayer;
                _awaitingPlayer = review;
                _awaitingBot = !review;
            }
        }
        else if (packet is [(byte)StocMessage.GameMsg, var op, ..])
        {
            lock (_sync)
            {
                Track(packet, (GameMessage)op);
                if (SeatMeter.Identify(packet) == Question.Action)
                {
                    // 同意发动不代表玩家同意后续分支或金额。协议没有说明数字用途，
                    // 直接交给真人选，避免机器人先随机决定，再用碰巧相同的答案恢复自动。
                    if ((GameMessage)op is GameMessage.AnnounceNumber or GameMessage.SelectOption)
                        _manual = true;
                    _question = packet;
                    _questionHint = _pendingHint;
                    _pendingHint = null;
                    _awaitingPlayer = review = _manual;
                    _awaitingBot = !review;
                }
            }
        }
        if (review) Offer(packet);
        else DataReceived?.Invoke(packet);
    }

    // 玩家改选后，旧的目标、素材及表示形式不再适用，待 WindBot 清空选择缓存后恢复自动。
    private void Track(byte[] packet, GameMessage message)
    {
        _field.Observe(message, packet.AsSpan(2));
        switch (message)
        {
            case GameMessage.Start:
                _question = _questionHint = _pendingHint = _heldResponse = null;
                _awaitingPlayer = _awaitingBot = _lastWasPlayer = _manual = false;
                break;
            case GameMessage.NewTurn or GameMessage.ReloadField:
                _pendingHint = null;
                break;
            case GameMessage.NewPhase or GameMessage.ChainEnd:
                _manual = false;
                _pendingHint = null;
                break;
            case GameMessage.Hint when IsSelectionHint(packet):
                _pendingHint = packet;
                break;
        }
    }

    internal static bool IsSelectionHint(byte[] packet) =>
        packet is [(byte)StocMessage.GameMsg, (byte)GameMessage.Hint, 3, ..] && packet.Length >= 8;

    private void Offer(byte[] packet)
    {
        if (_questionHint != null && packet[1] != (byte)GameMessage.Retry) Review?.Invoke(_questionHint);
        Review?.Invoke(packet);
    }

    private bool Hold(ReadOnlySpan<byte> data)
    {
        if (data is not [(byte)CtosMessage.Response, ..]) return false;
        byte[] question;
        lock (_sync)
        {
            if (!_awaitingBot || _question is null) return true; // 已交接或重复答复
            _awaitingBot = false;
            question = _question;
            _lastWasPlayer = false;
            _message = (GameMessage)question[1];
            _proposal = data.Length >= 5 ? BinaryPrimitives.ReadInt32LittleEndian(data[1..]) : -1;
            bool occupied = _message == GameMessage.SelectIdleCmd && (_proposal & 0xffff) is 0 or 3
                ? _field.HasMonsters : _field.Occupied;
            if (IsRoutine(question)) return false;
            bool mayReplaceField = _message == GameMessage.SelectIdleCmd && (_proposal & 0xffff) == 4 &&
                _field.HasFieldSpell;
            if (!mayReplaceField && !RequiresReview(_message, _proposal, occupied) &&
                !(_message == GameMessage.SelectCard && HasFriendlyChoice(question, data))) return false;
            _question = null;
            _heldResponse = data.ToArray();
            _awaitingPlayer = true;
        }
        Offer(question);
        return true;
    }

    private static bool IsRoutine(byte[] question) => (GameMessage)question[1] switch
    {
        // 战斗重选、直接攻击和唯一必发连锁均没有可拒绝的场上资源授权。
        GameMessage.SelectYesNo => question.Length == 7 &&
            BinaryPrimitives.ReadInt32LittleEndian(question.AsSpan(3)) is 30 or 31,
        GameMessage.SelectChain => question.Length == 27 && question[3] == 1 && question[14] != 0,
        _ => false
    };

    // 空场发动也可能支付共享 LP，由 PartnerPolicy 按主包声明复核。
    internal static bool RequiresReview(GameMessage message, int value, bool occupied) => message switch
    {
        GameMessage.SelectIdleCmd => (value & 0xffff) == 5 || occupied && (value & 0xffff) is 0 or 1 or 3,
        GameMessage.SelectBattleCmd => (value & 0xffff) == 0,
        GameMessage.SelectEffectYn or GameMessage.SelectYesNo => value == 1,
        GameMessage.SelectChain => value >= 0,
        GameMessage.SelectSum or GameMessage.SelectUnselect or GameMessage.SelectCounter => occupied,
        GameMessage.SelectTribute => true,
        _ => false
    };

    private bool HasFriendlyChoice(byte[] question, ReadOnlySpan<byte> answer)
    {
        if (answer is [_, 255, 255, 255, 255]) return false;
        if (answer.Length < 2 || answer[1] + 2 != answer.Length) return true;
        foreach (byte index in answer[2..])
        {
            int offset = 11 + 8 * index;
            if (offset + 2 >= question.Length ||
                _field.IsFriendly(question[offset], (byte)(question[offset + 1] & 0x7f))) return true;
        }
        return false;
    }

    // 镜像连接仅在交接后获得一次回复权。退票也只交还原提交者。
    public bool ClaimAnswer(ReadOnlySpan<byte> data)
    {
        lock (_sync)
        {
            if (!_awaitingPlayer || data is not [(byte)CtosMessage.Response, ..]) return false;
            _awaitingPlayer = false;
            _lastWasPlayer = true;
            if (_heldResponse == null || !data.SequenceEqual(_heldResponse)) _manual = true;
            _heldResponse = null;
            return true;
        }
    }

    public ImmutableArray<int> Propose(PlayerPrompt prompt)
    {
        lock (_sync)
        {
            if (!_awaitingPlayer || _manual || _heldResponse == null) return [];
            if (_message is GameMessage.SelectCard or GameMessage.SelectTribute or GameMessage.SelectSum)
                return PartnerSelection.Resolve(_message, prompt, _heldResponse.AsSpan(1));
            if (_heldResponse.Length != 5) return [];
            int index = Suggested(prompt);
            return index < 0 ? [] : [index];
        }
    }

    private int Suggested(PlayerPrompt prompt)
    {
        string kind = _message switch
        {
            GameMessage.SelectIdleCmd => (_proposal & 0xffff) switch
            {
                0 => "summon", 1 => "spsummon", 3 => "set_monster", 4 => "set_spell", 5 => "activate", _ => ""
            },
            GameMessage.SelectBattleCmd => "activate",
            GameMessage.SelectChain => "chain_activate",
            GameMessage.SelectEffectYn or GameMessage.SelectYesNo => "yes",
            _ => ""
        };
        if (kind.Length == 0) return -1;
        int index = _message == GameMessage.SelectChain ? _proposal : _proposal >> 16;
        return prompt.Choices.Where(c => c.Kind == kind).ElementAtOrDefault(index)?.Index ?? -1;
    }

    public void BeginSend(byte[] data)
    {
        if (!Hold(data)) _wire.BeginSend(data);
    }
    public Task SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default) =>
        Hold(data.Span) ? Task.CompletedTask : _wire.SendAsync(data, cancellationToken);

    public event Action? Connected { add => _wire.Connected += value; remove => _wire.Connected -= value; }
    public event Action<Exception?>? Disconnected { add => _wire.Disconnected += value; remove => _wire.Disconnected -= value; }
    public event Action<byte[]>? DataReceived;
    public bool IsConnected => _wire.IsConnected;
    public IPAddress RemoteIPAddress => _wire.RemoteIPAddress;
    public bool IsMessageFramed => _wire.IsMessageFramed;
    public void BeginReceive() => _wire.BeginReceive();
    public void Close(Exception? error = null)
    {
        _wire.DataReceived -= Observe;
        _wire.Close(error);
    }
    public void Dispose() => Close();
}
