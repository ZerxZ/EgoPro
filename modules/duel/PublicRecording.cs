using System.Collections.Immutable;
using System.Text.Json;

namespace EgoPro.Duel;

/// <summary>只接收房间的观察者投影。不持有 PlayerFrame，也不采用私有询问的序号。</summary>
public sealed class PublicRecording
{
    private const int Capacity = 2048;
    private readonly List<SpectatorFrame> _frames = [];
    public IReadOnlyList<SpectatorFrame> Frames => _frames;

    public void Capture(SpectatorFrame board)
    {
        if (board.Turn <= 0 || board.ActiveTeam is not ("A" or "B")) return;
        var next = board with
        {
            Sequence = _frames.Count + 1,
            Voices = [],
            Cues = [],
            OpenChainId = 0,
            TeamA = Hide(board.TeamA),
            TeamB = Hide(board.TeamB)
        };
        if (_frames.Count > 0)
        {
            var last = _frames[^1];
            if (next.Session != last.Session || next.Turn < last.Turn) return;
            if (next.ActiveTeam == last.ActiveTeam && next.Turn == last.Turn && next.Phase == last.Phase &&
                Same(next.TeamA, last.TeamA) && Same(next.TeamB, last.TeamB)) return;
        }
        // 极长对局分层抽帧，保留开头和最新进度。常规对局保留每一次公开变化。
        if (_frames.Count == Capacity)
        {
            for (int i = 1; i < Capacity / 2; ++i)
                _frames[i] = _frames[i * 2] with { Sequence = i + 1 };
            _frames.RemoveRange(Capacity / 2, Capacity / 2);
            next = next with { Sequence = _frames.Count + 1 };
        }
        _frames.Add(next);
    }

    private static SpectatorSide Hide(SpectatorSide side)
    {
        static SpectatorCard Visible(SpectatorCard card) => card.FaceDown || card.Code <= 0
            ? new(card.Zone, 0, 0, 0, true, card.Defending) : card;
        return side with { Monsters = [.. side.Monsters.Select(Visible)], Spells = [.. side.Spells.Select(Visible)] };
    }

    private static bool Same(SpectatorSide a, SpectatorSide b) =>
        a.Lp == b.Lp && a.HandCount == b.HandCount && a.DeckCount == b.DeckCount &&
        a.ExtraCount == b.ExtraCount && a.GraveCount == b.GraveCount && a.BanishedCount == b.BanishedCount &&
        a.Monsters.SequenceEqual(b.Monsters) && a.Spells.SequenceEqual(b.Spells);

    public byte[] Encode(string session) => _frames.Count == 0 || _frames[0].Session != session
        ? [] : JsonSerializer.SerializeToUtf8Bytes(_frames);

    public static SpectatorFrame[] Decode(byte[] data, string session, int turns)
    {
        try
        {
            if (data.Length == 0) return [];
            var frames = JsonSerializer.Deserialize<SpectatorFrame[]>(data);
            if (frames is not { Length: > 0 and <= Capacity }) return [];
            int last = 0;
            for (int i = 0; i < frames.Length; ++i)
            {
                var f = frames[i];
                if (f == null || f.Session != session || f.Sequence != i + 1 || f.Turn < 1 ||
                    f.Turn < last || f.Turn > turns || f.Phase is not { Length: <= 48 } ||
                    f.ActiveTeam is not ("A" or "B") || f.ActiveSeat is < -1 or > 1 ||
                    !f.Voices.IsDefaultOrEmpty || !f.Cues.IsDefaultOrEmpty || f.OpenChainId != 0 ||
                    !Valid(f.TeamA) || !Valid(f.TeamB))
                    return [];
                last = f.Turn;
            }
            return frames;
        }
        catch (JsonException) { return []; }
    }

    private static bool Valid(SpectatorSide? side) =>
        side is
        {
            Lp: >= 0,
            HandCount: >= 0 and <= 200,
            DeckCount: >= -1 and <= 200,
            ExtraCount: >= -1 and <= 200,
            GraveCount: >= -1 and <= 200,
            BanishedCount: >= 0 and <= 200
        } &&
        (side.DeckCount == -1) == (side.ExtraCount == -1) &&
        Row(side.Monsters, 7) && Row(side.Spells, 8);

    private static bool Row(ImmutableArray<SpectatorCard> cards, int size) =>
        !cards.IsDefault && cards.Length <= size && cards.Select(c => c.Zone).Distinct().Count() == cards.Length &&
        cards.All(c => c.Zone >= 0 && c.Zone < size && (c.FaceDown
            ? c.Code == 0 && c.Attack == 0 && c.Defense == 0 : c.Code > 0));
}
