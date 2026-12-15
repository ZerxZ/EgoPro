using System.Collections.Immutable;
using EgoPro.Duel;

namespace EgoPro.Game;

/// <summary>中断后只保留公开场格、张数和席位。真人的 Board 可能含自己的里侧卡身份。</summary>
internal sealed record PlayerFault(string Key, SpectatorFrame? Last, int LocalSeat, int OpponentSeat)
{
    public static PlayerFault Capture(Exception error, PlayerFrame? frame)
    {
        string key = error switch
        {
            DuelDisconnectedException => "error.arena_disconnected",
            SpectatorBotException => "error.arena_bot",
            SpectatorTimeoutException { WaitingSeats.IsEmpty: false } => "duel.timeout",
            TimeoutException => "error.arena_protocol_timeout",
            _ => "duel.interrupted"
        };
        if (frame == null || frame.Board.Turn < 1) return new(key, null, 0, 1);
        var board = frame.Board;
        var last = board with { TeamA = Visible(board.TeamA), TeamB = Visible(board.TeamB), Voices = [] };
        return new(key, last, frame.LocalSeat, frame.OpponentSeat);
    }

    private static SpectatorSide Visible(SpectatorSide side) =>
        side with { Monsters = Row(side.Monsters), Spells = Row(side.Spells) };

    private static ImmutableArray<SpectatorCard> Row(ImmutableArray<SpectatorCard> row) =>
        [.. row.Select(c => c.FaceDown || c.Code <= 0
            ? new SpectatorCard(c.Zone, 0, 0, 0, true, c.Defending) : c)];
}
