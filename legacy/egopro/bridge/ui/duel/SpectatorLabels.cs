namespace EgoPro.GodotBridge.UI;

/// <summary>相同的队伍标记供双打轮换、横屏操作栏和结算使用。</summary>
internal static class SpectatorLabels
{
    internal static string Team(bool self) => ViewText.Get(self ? "duel.watch.side_a" : "duel.watch.side_b");

    internal static string Seat(DuelHudState state, bool self, bool second = false) =>
        state.IsTagDuel ? ViewText.Format("duel.watch.seat", ("team", Team(self)), ("seat", second ? 2 : 1))
            : Team(self);

    internal static string Turn(DuelHudState state) =>
        ViewText.Format("duel.watch.counter", ("team", Team(state.IsSelfTurn)), ("turn", state.TurnCount));
}
