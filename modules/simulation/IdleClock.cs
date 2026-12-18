using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace EgoPro.Simulation;

/// <summary>仅调节可选闲逛的重算频率。固定行程与预约总是照常兑现。</summary>
public static class IdleClock
{
    public static int Effective(int level, bool sameRoom, bool focused, int? minutesToEvent)
    {
        if (level is < 1 or > 9) throw new ArgumentOutOfRangeException(nameof(level));
        if (sameRoom && focused) return 1;
        if (minutesToEvent is > 0 and <= 30) return Math.Min(level, 2);
        return sameRoom ? Math.Min(level, 3) : level;
    }

    public static long Next(int level, long now)
    {
        const int day = WorldMoment.MinutesPerDay;
        long Boundary(int step) => now - now % step + step;
        return level switch
        {
            1 => now + 1,
            2 => Boundary(5),
            3 => Boundary(15),
            4 => Boundary(30),
            5 => Boundary(60),
            6 => Boundary(180),
            7 => now - now % day + ((now % day) switch
            {
                < 720 => 720, < 1080 => 1080, < 1260 => 1260, _ => day
            }),
            8 => Boundary(day),
            9 => long.MaxValue,
            _ => throw new ArgumentOutOfRangeException(nameof(level))
        };
    }

    public static bool Due(int level, long now, int previousLevel, long nextAt, long stayUntil, bool wake) =>
        now >= stayUntil && (wake || previousLevel != level || now >= nextAt);

    // 与商店抽取、住民遍历顺序无关。空档可以外出，也可以留给自己。
    public static bool GoesOut(int seed, string resident, long now)
    {
        string key = FormattableString.Invariant($"idle/{seed}/{resident}/{now}");
        return (BinaryPrimitives.ReadUInt32LittleEndian(SHA256.HashData(Encoding.UTF8.GetBytes(key))) & 1) == 1;
    }
}
