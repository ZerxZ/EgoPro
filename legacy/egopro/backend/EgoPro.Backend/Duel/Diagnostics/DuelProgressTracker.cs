using YGOProSharp.AgentBridge;

namespace EgoPro.Backend;

/// <summary>每局独立的有界计数器。锁内不访问房间、Godot 或事件订阅者。</summary>
internal sealed class DuelProgressTracker
{
    private sealed class Seat(string role)
    {
        public readonly string Role = role;
        public DuelRequestKind Pending;
        public int Requests;
        public int Replies;
        public int Retries;
        public bool Disconnected;
        public long Since;
    }

    private readonly Lock _gate = new();
    private readonly TimeProvider _clock;
    private readonly string _sessionId;
    private readonly string _engine;
    private readonly bool _spectator;
    private readonly Seat[] _seats;
    private AgentSessionState _state;
    private int _turn;
    private long _lastActivity;
    private int _lastReplySlot = -1;
    private long _lastReply;
    private long _localPrompt;
    private int _afterSeq;
    private long _lastPlayback;
    private long _backlogSince;
    private int _firstSeq;
    private int _presented;
    private int _ack;
    private int _staleActions;

    public DuelProgressTracker(string sessionId, string engine, bool tag, bool spectator, bool solitaire,
        TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        _sessionId = sessionId;
        _engine = engine;
        _spectator = spectator;
        _seats = new Seat[tag ? 4 : 2];
        for (int i = 0; i < _seats.Length; i++)
            _seats[i] = new Seat(i == 0 && !spectator ? "local" : i == 1 && solitaire ? "dummy" : "windbot");
        _lastActivity = _clock.GetTimestamp();
    }

    public void Request(int slot, DuelRequestKind kind, bool retry)
    {
        lock (_gate)
        {
            Seat seat = _seats[slot];
            seat.Pending = kind;
            seat.Since = _lastActivity = _clock.GetTimestamp();
            seat.Requests++;
            if (retry) seat.Retries++;
            if (seat.Role == "local") ClearLocalPrompt();
        }
    }

    public void Reply(int slot, DuelRequestKind kind)
    {
        lock (_gate)
        {
            Seat seat = _seats[slot];
            // 初次提交牌组和换备使用同一包头。只统计有匹配询问的回包。
            if (seat.Pending != kind) return;
            seat.Pending = DuelRequestKind.None;
            seat.Replies++;
            _lastReplySlot = slot;
            _lastReply = _lastActivity = _clock.GetTimestamp();
            if (seat.Role == "local") ClearLocalPrompt();
        }
    }

    public void Disconnect(int slot)
    {
        lock (_gate)
        {
            _seats[slot].Disconnected = true;
            _lastActivity = _clock.GetTimestamp();
        }
    }

    public void Observe(AgentSessionState state, int turn, long pendingPromptId = 0)
    {
        lock (_gate)
        {
            // 队列组装期间，其他调用方可能已经提交了这一询问。下一次观察纠正短暂的过期记录。
            if (_localPrompt != 0 && _localPrompt != pendingPromptId) ClearLocalPrompt();
            if (_state == state && _turn == turn) return;
            _state = state;
            _turn = turn;
            _lastActivity = _clock.GetTimestamp();
            if (state is AgentSessionState.DuelEnded or AgentSessionState.Disconnected)
            {
                ClearLocalPrompt();
                foreach (Seat seat in _seats) seat.Pending = DuelRequestKind.None;
            }
        }
    }

    public void Present(int seq)
    {
        lock (_gate)
        {
            if (_firstSeq == 0) _firstSeq = seq;
            if (_presented == _ack) _backlogSince = _clock.GetTimestamp();
            _presented = seq;
        }
    }

    public int ExposePrompt(long prompt)
    {
        lock (_gate)
        {
            _localPrompt = prompt;
            _lastPlayback = _clock.GetTimestamp();
            return _afterSeq = _presented;
        }
    }

    private void ClearLocalPrompt()
    {
        _localPrompt = 0;
        _afterSeq = 0;
    }

    public void Acknowledge(int seq)
    {
        lock (_gate)
        {
            if (seq <= _ack || seq < _firstSeq || seq > _presented) return;
            _ack = seq;
            _backlogSince = _lastPlayback = _clock.GetTimestamp();
        }
    }

    public int LastAck { get { lock (_gate) return _ack; } }
    public void StaleAction() { lock (_gate) _staleActions++; }

    public DuelProgress Snapshot()
    {
        lock (_gate)
        {
            long now = _clock.GetTimestamp();
            long Age(long start) => (long)_clock.GetElapsedTime(start, now).TotalMilliseconds;
            DuelSeatProgress[] seats = new DuelSeatProgress[_seats.Length];
            for (int i = 0; i < seats.Length; i++)
            {
                Seat s = _seats[i];
                seats[i] = new(i, s.Role, s.Pending.ToString(), s.Pending == DuelRequestKind.None ? 0 : Age(s.Since),
                    s.Requests, s.Replies, s.Retries, s.Disconnected);
            }
            var (reason, since) = CurrentWait();
            return new(_sessionId, _engine, _spectator, _state.ToString(), _turn,
                reason, Age(since), _localPrompt, _afterSeq, _presented, _ack,
                _ack < _presented ? Age(_backlogSince) : 0,
                _lastReplySlot, _lastReplySlot < 0 ? 0 : Age(_lastReply), _staleActions, seats);
        }
    }

    private (string Reason, long Since) CurrentWait()
    {
        if (_state == AgentSessionState.DuelEnded) return ("ended", _lastActivity);
        if (_state == AgentSessionState.Disconnected || _seats.Any(s => s.Disconnected))
            return ("disconnected", _lastActivity);

        // 猜拳可以同时等待两位决斗者。按真实的收包席位判断，不能根据当前回合推测。
        Seat? bot = _seats.Where(s => s.Role != "local" && s.Pending != DuelRequestKind.None).MinBy(s => s.Since);
        if (bot is not null) return (bot.Role, bot.Since);
        if (_state == AgentSessionState.SideDecking) return ("side_deck", _lastActivity);
        if (_afterSeq > _ack) return ("presentation", _lastPlayback);
        if (_localPrompt > 0) return ("local", _lastPlayback);
        if (_seats[0] is { Role: "local", Pending: not DuelRequestKind.None } local)
            return ("dispatch", local.Since);
        return ("room", _lastActivity);
    }
}
