using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
    private string ActivityTitle(EraUiEntryDef entry) => _worldContent.UiText($"ui.entry.{entry.Id}.label", entry.Label);

    public Dictionary<string, object?> GetPartnerActivityView(int code, string npcId = "")
    {
        lock (_sync)
        {
            if (ActivityCommand(code) is not { } cmd) return [];
            var people = _state.Npcs.Where(CanMeet).ToArray();
            var npc = string.IsNullOrEmpty(npcId)
                ? people.FirstOrDefault(x => x.Id == _state.SelectedTargetNpcId) ?? people.FirstOrDefault()
                : people.FirstOrDefault(x => x.Id == npcId);
            if (npc is null) return [];
            var p = ProgressOf(cmd, npc);
            return new()
            {
                ["revision"] = _snapshotRevision, ["npc"] = npc.Id, ["name"] = CharacterName(npc),
                ["people"] = people.Select(x => new Dictionary<string, object?> { ["id"] = x.Id, ["name"] = CharacterName(x) }).ToArray(),
                ["title"] = _worldContent.UiText($"command.{cmd.Id}.label", cmd.Label),
                ["guide"] = _worldContent.UiText($"{cmd.TargetParam}.guide", cmd.Subtitle),
                ["clock"] = _worldContent.FormatText("rpg.activity.clock", ("day", _state.Day), ("clock", FormatClock()),
                    ("stamina", _state.Stamina), ("spirit", _state.Spirit)),
                ["stats"] = _worldContent.FormatText($"{cmd.TargetParam}.status", ("turns", p.Turns),
                    ("trust", p.Trust), ("strain", p.Strain), ("experience", p.Experience), ("jewels", p.Jewels),
                    ("rapport", p.Rapport), ("technique", p.Technique), ("favor", npc.Favorability), ("mood", (int)npc.Mood)),
                ["entries"] = ActivityEntries(cmd).Select(entry =>
                {
                    var (s, reason) = PreviewActivity(cmd, npc, entry, p);
                    return new Dictionary<string, object?>
                    {
                        ["id"] = entry.Id, ["title"] = ActivityTitle(entry), ["enabled"] = s != null,
                        ["detail"] = _worldContent.UiText($"ui.entry.{entry.Id}.detail", entry.Detail),
                        ["preview"] = s is null ? reason : _worldContent.FormatText($"{cmd.TargetParam}.preview",
                            ("minutes", s.Minutes), ("stamina", s.Stamina), ("spirit", s.Spirit), ("favor", s.Favor),
                            ("trust", s.Trust), ("strain", s.Strain), ("experience", s.Experience), ("jewels", s.Jewels))
                    };
                }).ToArray()
            };
        }
    }
}
