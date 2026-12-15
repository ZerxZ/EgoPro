using System.Collections.Immutable;

namespace EgoPro.Duel;

/// <summary>仅限本地房间。开局后权限固定，公开观战接口永远不携带手牌。</summary>
public sealed record LocalWatchFrame(SpectatorFrame Board, ImmutableArray<SeatCards> Seats);

public enum PartnerMode { Independent, Share, Control, Guard }
