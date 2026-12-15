using System.Collections.Immutable;

namespace EgoPro.Duel;

/// <summary>仅含观众可见的盘面。Sequence 是本场可见变化的序号，不计私有事件。</summary>
public sealed record SpectatorFrame(string Session, long Sequence, int Turn, string Phase,
    string ActiveTeam, SpectatorSide TeamA, SpectatorSide TeamB, int ActiveSeat = -1, string FirstTeam = "")
{
    public ImmutableArray<SpectatorVoice> Voices { get; init; } = [];
    public ImmutableArray<DuelCue> Cues { get; init; } = [];
    public long OpenChainId { get; init; }
}

/// <summary>仅表示公开的发言时机。席位在事件发生时确定，台词由客户端按阵容选取。</summary>
public readonly record struct SpectatorVoice(int Seat, int Turn, string Kind);

/// <summary>房间实时进度，独立于已播放帧。席位按大厅入座顺序，等待时长取最早尚未回复的一席，无人待答时为协议静止时长。</summary>
public sealed record SpectatorProgress(string Session, long Sequence, ImmutableArray<int> WaitingSeats, TimeSpan WaitTime);

public sealed record SpectatorSide(int Lp, int HandCount, int DeckCount, int ExtraCount,
    int GraveCount, int BanishedCount, ImmutableArray<SpectatorCard> Monsters, ImmutableArray<SpectatorCard> Spells);

/// <summary>Zone 从 0 开始。盖放、未知位置与未知身份的卡只保留位置和表示形式。</summary>
public readonly record struct SpectatorCard(int Zone, int Code, int Attack, int Defense, bool FaceDown, bool Defending);
