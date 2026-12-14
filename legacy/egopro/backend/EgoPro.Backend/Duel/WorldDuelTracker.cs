namespace EgoPro.Backend;

public sealed record WorldDuelContext(
    string NpcId = "", string PartnerNpcId = "", bool IsTag = false,
    string IncidentId = "", string CustomerId = "", string Wager = "friendly", string DungeonNodeId = "")
{
    public CircuitBout? Circuit { get; init; }
    public bool HasStakes => IncidentId.Length != 0 || CustomerId.Length != 0 || DungeonNodeId.Length != 0 ||
                             EraDuelBridgeService.GetWagerDefinition(Wager).Kind != DuelWagerKind.Friendly;
}

public sealed record WorldDuelReturn(WorldDuelContext Context, bool Won, bool Draw, int Turns, int RemainingLp);

/// <summary>世界邀请和引擎会话一对一。演出可能滞后，结算以引擎终场为准。</summary>
public sealed class WorldDuelTracker
{
    private readonly Lock _sync = new();
    private string _ticket = "";
    private string _session = "";
    private WorldDuelContext? _context;
    private WorldDuelReturn? _result;

    public string Prepare(WorldDuelContext context)
    {
        lock (_sync)
        {
            // 赛季场次从领取门票到消费结果只能持有一席。普通约战仍沿用旧的换约语义。
            if (_context is not null && (_context.Circuit is not null || context.Circuit is not null)) return "";
            _context = context;
            _ticket = Guid.NewGuid().ToString("N");
            _session = "";
            _result = null;
            return _ticket;
        }
    }

    public bool IsPending(string ticket)
    {
        lock (_sync)
            return _context is not null && _ticket == ticket && _session.Length == 0;
    }

    internal CircuitBout? PendingCircuit(string ticket)
    {
        lock (_sync) return IsPending(ticket) ? _context?.Circuit : null;
    }

    public bool Attach(string ticket, string session)
    {
        lock (_sync)
        {
            if (!IsPending(ticket) || session.Length == 0) return false;
            _session = session;
            return true;
        }
    }

    public void Complete(string session, bool won, bool draw, int turns, int remainingLp)
    {
        lock (_sync)
        {
            if (_context is null || _session.Length == 0 || _session != session) return;
            _result ??= new(_context, won && !draw, draw, Math.Max(0, turns), Math.Max(0, remainingLp));
        }
    }

    public void Abort(string session)
    {
        lock (_sync)
        {
            if (_session.Length != 0 && _session == session && _result is null)
                _context = null;
        }
    }

    public WorldDuelReturn? Take(string ticket)
    {
        lock (_sync)
        {
            if (_context is null || _ticket != ticket) return null;
            var context = _context;
            _context = null;
            // 只有成功开局后主动放弃赌约才计负。零回合不增加任务进度，-1 表示没有终场 LP。
            return _result ?? (_session.Length != 0 && context.HasStakes
                ? new WorldDuelReturn(context, false, false, 0, -1) : null);
        }
    }
}
