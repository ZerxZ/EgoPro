using EgoPro.Cards;
using EgoPro.Duel;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

// 共享公开演出字段。调用方提供各自的读卡边界，观战不接触玩家的手牌、实例账本或询问。
internal static class CuePresenter
{
    internal static Items Show(IEnumerable<DuelCue> cues, Func<DuelCue, Map> face,
        Func<int, CardData?> original, Func<int, CardData?>? local)
    {
        var items = new Items();
        foreach (var cue in cues)
        {
            var card = cue.Code > 0 ? face(cue) : new Map();
            var data = cue.Code > 0 ? original(cue.Code) : null;
            int index = cue.Activation?.Index ?? -1;
            // CDB 只提供整段卡文，仍然展示发动，不能据此标记第一条效果。
            bool pendulum = data != null && index == data.Effects.Count && data.PendulumEffect.Length > 0;
            if (data == null || !pendulum && index >= data.Effects.Count) index = -1;
            var defender = cue.TargetCode > 0 ? original(cue.TargetCode) ?? local?.Invoke(cue.TargetCode) : null;
            items.Add(new Map
            {
                ["kind"] = cue.Kind, ["side"] = cue.Side, ["zone"] = cue.Zone, ["slot"] = cue.Slot,
                ["chain_id"] = cue.ChainId, ["destination_side"] = cue.DestinationSide,
                ["resolving"] = cue.ResolvingLink, ["finished"] = cue.FinishedLinks.ToArray(),
                ["destination"] = cue.Destination, ["link"] = cue.Link, ["amount"] = cue.Amount,
                ["depleted"] = cue.Depleted, ["final_blow"] = cue.FinalBlow,
                ["target_slot"] = cue.TargetSlot, ["index"] = index, ["pendulum"] = pendulum,
                ["target_defending"] = cue.TargetDefending, ["defender"] = defender?.Name ?? "",
                ["card"] = card
            });
        }
        return items;
    }
}
