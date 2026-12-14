namespace EgoPro.Backend;

/// <summary>仅为配置模拟等级的具名角色存储空闲行动时钟。到场、交互和工作不受此时钟节流。</summary>
public sealed class NpcIdleCheckpoint
{
    public int Level { get; set; }
    public long NextAt { get; set; }
    public long StayUntil { get; set; }

    internal bool Due(int level, long now, int fieldPeriodEnd)
    {
        // 同一档内按绝对时段取样，快进只重新考虑最后一次行动，不补跑数百次闲逛。
        if (Level == level && NextAt > now) return false;
        Level = level;
        NextAt = level switch
        {
            1 => now + 1,
            2 => Next(5),
            3 => Next(15),
            4 => Next(30),
            5 => Next(60),
            6 => Next(180),
            7 => now / 1440 * 1440 + fieldPeriodEnd,
            8 => Next(1440),
            9 => long.MaxValue, // 仅被交互、到场、离场或外部状态变化唤醒
            _ => throw new ArgumentOutOfRangeException(nameof(level)),
        };
        return true;

        long Next(int minutes) => (now / minutes + 1) * minutes;
    }

    // 移动抽样与共享的天气、卡店随机流分离。读档不会因其他居民遍历顺序改变行动结果。
    internal static Random MovementRandom(string id, int seed, long now)
    {
        unchecked
        {
            uint hash = 2166136261u ^ (uint)seed;
            foreach (char ch in id) hash = (hash ^ ch) * 16777619u;
            hash = (hash ^ (uint)(now >> 32)) * 16777619u;
            return new Random((int)((hash ^ (uint)now) * 16777619u));
        }
    }
}
