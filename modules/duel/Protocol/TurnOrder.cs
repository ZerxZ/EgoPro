namespace EgoPro.Duel.Protocol;

/// <summary>仅把原始的核心侧号映射到大厅席位。AgentObservation 的队伍、LP 和胜负已经按大厅视角转换。</summary>
internal sealed class TurnOrder(bool tag)
{
    private readonly Lock _sync = new();
    private readonly int[] _holders = [-1, -1];
    private readonly bool[] _swappedBeforeTurn = new bool[2];
    // 观众收包与 AgentDuelSession 处理包不同步。只存每回合一个席号，避免拿下一回合的搭档画旧帧。
    private readonly List<int> _actors = [];
    private int _currentSide = -1;

    public string FirstTeam { get; private set; } = "";

    public void Start(bool swapped)
    {
        lock (_sync)
        {
            FirstTeam = swapped ? "B" : "A";
            // 双打后攻队的奇数席持初始手牌，第二回合第一次 TagSwap 才交给偶数席。
            _holders[0] = swapped ? (tag ? 2 : 1) : 0;
            _holders[1] = tag ? (swapped ? 1 : 3) : (swapped ? 0 : 1);
        }
    }

    public void BeginTurn(int side)
    {
        lock (_sync)
        {
            _currentSide = side;
            // 原生核心先 NEW_TURN 再 TAG_SWAP。交接完成前不发布旧持牌人的名字。
            bool ready = !tag || _actors.Count == 0 || _swappedBeforeTurn[side];
            _actors.Add(ready ? _holders[side] : -1);
            _swappedBeforeTurn[side] = false;
        }
    }

    public void Swap(int side)
    {
        lock (_sync)
        {
            _holders[side] ^= 1;
            if (_currentSide == side) _actors[^1] = _holders[side];
            else _swappedBeforeTurn[side] = true;
        }
    }

    public int Actor(int turn, string activeTeam)
    {
        lock (_sync)
        {
            if (turn < 1 || turn > _actors.Count) return -1;
            int seat = _actors[turn - 1];
            if (seat < 0) return -1;
            if ((seat < (tag ? 2 : 1) ? "A" : "B") != activeTeam)
                throw new InvalidDataException("回合席位与观众队伍不一致");
            return seat;
        }
    }

    // 发动者可以是非回合方。交接完成前不猜测哪一席持牌。
    public int Holder(int? side = null)
    {
        lock (_sync)
        {
            if (_currentSide < 0 || _actors[^1] < 0 || side is < 0 or > 1) return -1;
            return _holders[side ?? _currentSide];
        }
    }
}
