using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
    private EraCommandDef? ActivityCommand(int code) =>
        _eraCommands.TryGetValue(code, out var c) && c.ActionKey == "partner_activity" &&
        c.TargetParam.Length > 0 && c.ScriptHook.Length > 0 ? c : null;

    private IEnumerable<EraUiEntryDef> ActivityEntries(EraCommandDef cmd) =>
        _worldContent.UiEntries.Where(e => e.Kind == cmd.TargetParam && e.Action.Length > 0)
            .OrderBy(e => e.SortOrder).Take(64);

    private PartnerActivityProgress ProgressOf(EraCommandDef cmd, RpgNpcState npc) =>
        npc.Activities?.GetValueOrDefault(cmd.Id)?.OnDay(_state.Day) ?? new(_state.Day);

    private bool CanMeet(RpgNpcState npc) => npc.IsUnlocked && npc.CurrentRoomId == _state.CurrentRoomId;

    private (PartnerActivityStep? Step, string Reason) PreviewActivity(EraCommandDef cmd, RpgNpcState npc,
        EraUiEntryDef entry, PartnerActivityProgress p)
    {
        if (CommandBlockReason(cmd, GetCurrentRoomInternal(), hasTarget: true) is { } blocked)
            return (null, blocked);
        var step = PartnerActivityStep.Parse(_worldScriptEngine?.ActivityRules?.ReadIntegerMap(cmd.ScriptHook,
            entry.Action, p.Turns, p.Last, p.Trust, p.Strain, p.Experience, p.Jewels, p.Rapport, p.Technique,
            npc.Favorability, (int)npc.Mood, npc.DuelsFought, npc.IsFollowingPlayer));
        if (step is null) return (null, _worldContent.UiText("rpg.activity.unavailable"));
        if (step.Block != 0)
            return (null, _worldContent.UiText($"{cmd.TargetParam}.block.{step.Block}", _worldContent.UiText("rpg.activity.unavailable")));
        if (step.Stamina > _state.Stamina || step.Spirit > _state.Spirit)
            return (null, _worldContent.UiText("rpg.activity.rest"));
        if (p.Jewels + step.Jewels is < 0 or > 1_000_000 || p.Experience + step.Experience is < 0 or > 1_000_000 ||
            p.Rapport + step.Rapport is < 0 or > 100 || p.Technique + step.Technique is < 0 or > 100 ||
            p.Turns is < 0 or >= 1440)
            return (null, _worldContent.UiText("rpg.activity.unavailable"));
        return (step, "");
    }

    public ExplorationActionOutcome PerformPartnerActivity(int code, string npcId, string entryId, int revision)
    {
        lock (_sync)
        {
            if (revision != _snapshotRevision || ActivityCommand(code) is not { } cmd ||
                _state.Npcs.Find(n => n.Id == npcId && CanMeet(n)) is not { } npc ||
                ActivityEntries(cmd).FirstOrDefault(e => e.Id == entryId) is not { } entry)
                return FailCommand(_worldContent.UiText("rpg.activity.changed"));

            var p = ProgressOf(cmd, npc);
            var (step, reason) = PreviewActivity(cmd, npc, entry, p);
            if (step is null) return FailCommand(reason);

            AnchorNpcInCurrentRoomLocked(npc.Id, step.Minutes + 1);
            _state.Stamina -= step.Stamina;
            _state.Spirit -= step.Spirit;
            npc.Mood = Math.Clamp(npc.Mood + step.Mood, 0, 100);
            npc.Favorability = Math.Clamp(npc.Favorability + step.Favor, 0, 999);
            npc.DuelDrive = Math.Clamp(npc.DuelDrive + step.Drive, 0, 100);
            npc.Activities ??= [];
            npc.Activities[cmd.Id] = new(_state.Day, p.Turns + 1, Math.Clamp(p.Trust + step.Trust, 0, 100),
                Math.Clamp(p.Strain + step.Strain, 0, 100), p.Experience + step.Experience, p.Jewels + step.Jewels,
                p.Rapport + step.Rapport, p.Technique + step.Technique, entry.Action);
            int start = _feedSeq;
            string ev = $"{cmd.TargetParam}_{entry.Action}";
            _worldScriptEngine?.TryInvokeKojoEvent([$"{ev}_{npc.Id}", ev, $"{cmd.TargetParam}_default"], npc.Id);
            var line = _state.RecentFeed.LastOrDefault(x => x.Seq > start && x.SpeakerId == npc.Id)?.Text ?? "";
            AdvanceTimeInternal(step.Minutes);
            EnsureValidTargetInCurrentRoom();
            string summary = _worldContent.FormatText("rpg.activity.done", ("name", CharacterName(npc)),
                ("title", ActivityTitle(entry)), ("minutes", step.Minutes), ("favor", step.Favor));
            AppendSystemEntry(summary);
            return CommitCommand(line.Length == 0 ? summary : $"{line}\n{summary}");
        }
    }
}
