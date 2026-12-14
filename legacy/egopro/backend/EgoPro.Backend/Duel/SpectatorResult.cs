using EgoPro.Backend.Content;

namespace EgoPro.Backend;

/// <summary>观众没有自己的胜负。胜负方向以棋盘左下方的 A 队为基准。</summary>
internal static class SpectatorResult
{
    internal static string Reason(EraGameContentSnapshot content, bool won, bool draw, int reason)
    {
        if (draw) return content.UiText("duel.watch.draw");
        string key = reason switch
        {
            0 => "surrender",
            1 => "lp",
            2 => "deck",
            3 => "timeout",
            4 => "disconnect",
            >= 0x10 => "special",
            _ => "end",
        };
        bool describesA = reason >= 0x10 ? won : !won;
        string side = content.UiText(describesA ? "duel.watch.side_a" : "duel.watch.side_b");
        return content.FormatText($"duel.watch.{key}", ("team", side));
    }
}
