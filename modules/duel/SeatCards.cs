using System.Collections.Immutable;

namespace EgoPro.Duel;

/// <summary>仅限本地授权视角。换下后保留本席上次持牌内容，未知余量为 -1，未知卡号为 0。</summary>
public readonly record struct SeatCards(int Seat, ImmutableArray<int> Hand, int Remaining, bool Active)
{
    public bool Seen { get; init; } = Active;
}
