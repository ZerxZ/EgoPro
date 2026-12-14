namespace EgoPro.Backend;

/// <summary>把角色现有的进度任务投影到剧场。委托与每日接单使用独立接口。</summary>
public sealed partial class DuelBackendService
{
    private static bool MissionReady(LobbyMissionView item) => !item.Claimed && item.Current >= item.Target;

    private static string MissionCategory(LobbyMissionView item) =>
        string.IsNullOrWhiteSpace(item.Category) ? "other" : item.Category.Trim();

    public Dictionary<string, object?> GetStoryMissions(string category, bool recordVisit = false)
    {
        bool attached = _lobbyProgression.HasActiveSave;
        if (recordVisit && attached)
        {
            _lobbyProgression.RecordMissionProgress("visit_mission");
            var milestones = RpgWorld.GetCircuitMilestones();
            _lobbyProgression.RecordMissionProgress("circuit_training", milestones.Licenses);
            if (milestones.Closed) _lobbyProgression.RecordMissionProgress("circuit_inquiry");
            if (milestones.Loan) _lobbyProgression.RecordMissionProgress("circuit_loan");
            if (milestones.Owned) _lobbyProgression.RecordMissionProgress("circuit_owned");
        }
        var missions = _lobbyProgression.GetMissions();
        int ready = attached ? missions.Count(MissionReady) : 0;
        var groups = missions.GroupBy(MissionCategory, StringComparer.OrdinalIgnoreCase)
            .Where(g => !g.Key.Equals("all", StringComparison.OrdinalIgnoreCase)).ToArray();
        string selected = groups.FirstOrDefault(g => g.Key.Equals(category, StringComparison.OrdinalIgnoreCase))?.Key ?? "all";
        var categories = new List<Dictionary<string, object?>> { MissionTab("all", missions, attached) };
        foreach (var group in groups) categories.Add(MissionTab(group.Key, group, attached));

        var entries = missions.Where(m => selected == "all" ||
            MissionCategory(m).Equals(selected, StringComparison.OrdinalIgnoreCase)).Select(m =>
        {
            bool canClaim = attached && MissionReady(m);
            return new Dictionary<string, object?>
            {
                ["id"] = m.Id,
                ["title"] = _eraContent.UiText($"mission.{m.Id}.title", m.Title),
                ["meta"] = _eraContent.UiText($"mission.{m.Id}.meta", m.RightMeta),
                ["reward"] = _eraContent.UiText($"mission.{m.Id}.reward", m.RewardText),
                ["glyph"] = m.RewardGlyph,
                ["current"] = Math.Clamp(m.Current, 0, m.Target), ["target"] = m.Target,
                ["progress"] = _eraContent.FormatText("rpg.missions.progress",
                    ("current", Math.Clamp(m.Current, 0, m.Target)), ("target", m.Target)),
                ["claimed"] = m.Claimed, ["ready"] = canClaim,
                ["action"] = m.Claimed ? _eraContent.UiText("rpg.missions.claimed") :
                    MissionReady(m) ? _eraContent.UiText("rpg.missions.claim") : _eraContent.UiText("rpg.missions.progressing")
            };
        }).ToArray();
        return new()
        {
            ["character"] = _worldSaves.ActiveCharacterId, ["category"] = selected,
            ["categories"] = categories.ToArray(), ["entries"] = entries,
            ["coins"] = _cardShop.GetEconomySummary().Coins, ["ready"] = ready,
            ["guide"] = attached ? _eraContent.UiText("rpg.missions.guide") : _eraContent.UiText("rpg.missions.no_save"),
            ["summary"] = _eraContent.FormatText("rpg.missions.summary",
                ("claimed", missions.Count(m => m.Claimed)), ("total", missions.Count), ("ready", ready)),
            ["claim_all"] = ready > 0 ? _eraContent.FormatText("rpg.missions.claim_all", ("count", ready)) :
                _eraContent.UiText("rpg.missions.no_rewards")
        };
    }

    private Dictionary<string, object?> MissionTab(string id, IEnumerable<LobbyMissionView> rows, bool attached)
    {
        string title = _eraContent.UiText($"rpg.missions.category.{id}", id);
        return new()
        {
            ["id"] = id, ["ready"] = attached ? rows.Count(MissionReady) : 0,
            ["label"] = _eraContent.FormatText("rpg.missions.category_label",
                ("title", title), ("remaining", rows.Count(m => !m.Claimed)))
        };
    }

    public LobbyRewardClaimResult ClaimStoryMissions(string expectedCharacter, string id, bool all)
    {
        LobbyRewardClaimResult Failure(string key) => new(false, 0, 0, 0, 0, _eraContent.UiText(key));
        if (!_lobbyProgression.HasActiveSave) return Failure("rpg.missions.no_save");
        if (!string.Equals(expectedCharacter, _worldSaves.ActiveCharacterId, StringComparison.Ordinal))
            return Failure("rpg.missions.changed");
        var result = all ? _lobbyProgression.ClaimAllMissions() : _lobbyProgression.ClaimMission(id);
        if (!result.Success) return result;

        string message = _eraContent.FormatText("rpg.missions.received",
            ("count", result.ClaimedCount), ("dp", result.TotalCoinsGained));
        if (result.TotalPacksGranted > 0)
            message += "　" + _eraContent.FormatText("rpg.missions.opened",
                ("packs", result.TotalPacksGranted), ("cards", result.TotalCardsPulled));
        else if (result.TotalCardsPulled > 0)
            message += "　" + _eraContent.FormatText("rpg.missions.cards", ("cards", result.TotalCardsPulled));
        return result with { Message = message };
    }
}
