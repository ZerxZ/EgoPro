namespace EgoPro.Backend;

/// <summary>
/// 双打主视角固定为大厅的 0、1 号席，观战同样适用。
/// 只读取公开的回合和换手通知，不读取任何其他座位的手牌。
/// 所有访问由 DuelClientPacketTracker 的锁保护。
/// </summary>
internal sealed class DuelTagRotation
{
    private readonly int[] _seats = [0, 3];
    private readonly int[] _swappedFor = [-1, -1];
    private int _turn;
    private int _team;

    public void Reset(bool selfFirst)
    {
        _turn = 0;
        _team = -1;
        _seats[0] = selfFirst ? 0 : 1;
        _seats[1] = selfFirst ? 3 : 2;
        Array.Fill(_swappedFor, -1);
    }

    public void StartTurn(int team)
    {
        _turn++;
        _team = team;
    }

    public void Swap(int team)
    {
        _seats[team] ^= 1;
        _swappedFor[team] = _team == team ? _turn : _turn + 1;
    }

    public int Seat(int turn, int team)
    {
        // 部分核心先发 NEW_TURN，再发 TAG_SWAP。标题先按 0→2→1→3（反先交换队伍）
        // 的顺序显示，收到本轮实际换手后以该通知为准。
        return _swappedFor[team] == turn
            ? _seats[team]
            : team * 2 + ((Math.Max(0, turn - 1) / 2) & 1);
    }
}
