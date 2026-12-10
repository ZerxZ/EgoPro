namespace EgoPro.Backend;

/// <summary>
/// Storyteller pacing personality governing dynamic city events &amp; incident cadence inside Starlight City.
/// </summary>
public sealed record EgoStorytellerProfile(
    string Id,
    string Name,
    string ShortLabel,
    string Subtitle,
    string AccentHex,
    float BaseIntervalSeconds,
    float IntervalVarianceSeconds,
    int WeightRaid,
    int WeightDropPod,
    int WeightCaravan,
    int WeightLeagueBounty,
    int WeightMediation,
    int WeightResonance);

/// <summary>
/// Starlight City dynamic incident archetypes ("一切纷争与机遇均通过卡牌决斗裁决").
/// </summary>
public enum EgoIncidentKind
{
    RaidRivalDuelist = 0,
    DropPodEgoCache = 1,
    CaravanCardTraders = 2,
    QuestLeagueBounty = 3,
    QuestDuelMediation = 4,
    ConditionDuelResonance = 5,
}

/// <summary>
/// Live unresolved city incident &amp; dispatch waiting for player resolution inside Starlight City.
/// </summary>
public sealed class EgoStorytellerIncident
{
    public required string IncidentId { get; init; }
    public required EgoIncidentKind Kind { get; init; }
    public required string Title { get; init; }
    public required string ShortLabel { get; init; }
    public required string Body { get; init; }
    public required string Urgency { get; init; } // "urgent_red" | "neutral_gold" | "positive_cyan" | "positive_green"
    public required string AccentHex { get; init; }
    public required string ZoneId { get; init; }
    public required string ActorKind { get; init; } // "raid_invader" | "drop_pod" | "caravan_trader" | "league_champion" | "mediation_challenger" | "none"
    public required string PoiKind { get; init; }   // "RaidEntry" | "DropPodSpot" | "CaravanPlaza" | "ArenaCourt" | "none"
    public required bool RequiresDuel { get; init; }
    public required string OpponentName { get; init; }
    public required string BotDeckId { get; init; }
    public required int RewardCoins { get; init; }
    public required int RewardReputation { get; init; }
    public required int RewardCardCode { get; init; }
    public required CardShopRarity RewardCardRarity { get; init; }
    public required string RewardCardName { get; init; }
    public required string ActionLabel { get; init; }
    public float RemainingSeconds { get; set; } = 180f;
}

/// <summary>
/// Pure C# dynamic city storyteller engine for Starlight City ("一切纷争与机遇均通过决斗裁决").
/// Zero Godot dependencies; drives automated &amp; manual district incidents, city dispatches,
/// and direct Ego archetype card + DP rewards via <see cref="PlayerCardShopService"/>.
/// </summary>
public sealed class EgoDuelStorytellerService
{
    private const int MaxActiveLetters = 4;

    private static readonly EgoStorytellerProfile s_minimalDefaultProfile = new(
        Id: "order_cass",
        Name: "星轨司书 · 维拉",
        ShortLabel: "司书 · 维拉",
        Subtitle: "秩序递增节拍：交替编排踢馆挑战、星轨空投与联盟悬赏，攻守平衡。",
        AccentHex: "#38E1FF",
        BaseIntervalSeconds: 46f,
        IntervalVarianceSeconds: 10f,
        WeightRaid: 24,
        WeightDropPod: 24,
        WeightCaravan: 20,
        WeightLeagueBounty: 18,
        WeightMediation: 18,
        WeightResonance: 14);

    private readonly object _sync = new();
    private readonly PlayerCardShopService _cardShop;
    private readonly Random _rng;
    private readonly List<EgoStorytellerProfile> _profiles = [];
    private readonly List<Content.EraIncidentTemplateDef> _incidentTemplates = [];
    private readonly List<EgoStorytellerIncident> _activeIncidents = new(MaxActiveLetters + 1);
    private readonly List<string> _historyLog = new(24);

    private EgoStorytellerProfile _currentProfile = s_minimalDefaultProfile;
    private float _nextIncidentTimerSeconds = 22f;
    private float _resonanceBuffRemainingSeconds;
    private int _incidentSequence;
    private int _totalResolvedCount;
    private EgoIncidentKind? _lastKind;

    public EgoDuelStorytellerService(PlayerCardShopService cardShop, int? seed = null, Content.EraGameContentSnapshot? content = null)
    {
        _cardShop = cardShop;
        _rng = seed.HasValue ? new Random(seed.Value) : new Random();
        LoadFromContent(content ?? Content.EraGameContentRegistry.GetOrLoadDefault());
        if (_profiles.Count == 0)
            _profiles.Add(s_minimalDefaultProfile);
        AppendLog($"✦ 叙事司仪「{_currentProfile.Name}」已接管星辉城的日常节拍。");
    }

    public IReadOnlyList<EgoStorytellerProfile> Profiles
    {
        get { lock (_sync) return _profiles.ToList(); }
    }

    public IReadOnlyList<Content.EraIncidentTemplateDef> IncidentTemplates
    {
        get { lock (_sync) return _incidentTemplates.ToList(); }
    }

    /// <summary>
    /// 热重载外部 EraScript (<c>data/storytellers/*.erc</c> 与启用 Mod) 中的全部叙事司仪与动态事件模板。
    /// </summary>
    public void LoadFromContent(Content.EraGameContentSnapshot? content)
    {
        if (content is null) return;
        lock (_sync)
        {
            if (content.Storytellers.Count > 0)
            {
                string prevId = _currentProfile.Id;
                _profiles.Clear();
                foreach (Content.EraStorytellerDef st in content.Storytellers)
                {
                    _profiles.Add(new EgoStorytellerProfile(
                        st.Id, st.Name, st.ShortLabel, st.Subtitle, st.AccentHex,
                        st.BaseIntervalSeconds, st.IntervalVarianceSeconds,
                        st.WeightRaid, st.WeightDropPod, st.WeightCaravan,
                        st.WeightLeagueBounty, st.WeightMediation, st.WeightResonance));
                }
                _currentProfile = _profiles.FirstOrDefault(p => p.Id.Equals(prevId, StringComparison.OrdinalIgnoreCase)) ?? _profiles[0];
            }

            if (content.IncidentTemplates.Count > 0)
            {
                _incidentTemplates.Clear();
                _incidentTemplates.AddRange(content.IncidentTemplates);
            }
        }
    }

    /// <summary>供 EraScript <c>Story.register_storyteller(...)</c> 动态注册或覆写叙事司仪。</summary>
    public bool RegisterStoryteller(EgoStorytellerProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.Id)) return false;
        lock (_sync)
        {
            int idx = _profiles.FindIndex(p => p.Id.Equals(profile.Id, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0) _profiles[idx] = profile;
            else _profiles.Add(profile);
            if (_currentProfile.Id.Equals(profile.Id, StringComparison.OrdinalIgnoreCase))
                _currentProfile = profile;
            return true;
        }
    }

    /// <summary>供 EraScript <c>Story.register_incident_template(...)</c> 动态注册自定义都市事件模板。</summary>
    public bool RegisterIncidentTemplate(Content.EraIncidentTemplateDef template)
    {
        if (string.IsNullOrWhiteSpace(template.Id)) return false;
        lock (_sync)
        {
            int idx = _incidentTemplates.FindIndex(t => t.Id.Equals(template.Id, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0) _incidentTemplates[idx] = template;
            else _incidentTemplates.Add(template);
            return true;
        }
    }

    /// <summary>供 EraScript <c>Story.push_incident(template_id)</c> 立即投递指定自定义事件模板。</summary>
    public bool TriggerTemplateById(string templateId, string activeZoneId)
    {
        lock (_sync)
        {
            Content.EraIncidentTemplateDef? tpl = _incidentTemplates.FirstOrDefault(t =>
                t.Id.Equals(templateId?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (tpl is null) return false;
            if (_activeIncidents.Count >= MaxActiveLetters)
                _activeIncidents.RemoveAt(0);

            EgoIncidentKind kind = ParseIncidentKind(tpl.Kind);
            string safeZone = string.IsNullOrWhiteSpace(activeZoneId) ? "dist_starlight_city" : activeZoneId;
            string id = $"inc_{++_incidentSequence}_{tpl.Id}";
            EgoStorytellerIncident inc = BuildIncidentFromTemplate(id, safeZone, kind, tpl, rewardMultiplier: 1.0f, preserveScriptActorKind: true);
            _activeIncidents.Add(inc);
            AppendLog($"✦ [{_currentProfile.ShortLabel}] 脚本事件：{inc.Title}");
            return true;
        }
    }

    public string ActiveStorytellerId
    {
        get { lock (_sync) return _currentProfile.Id; }
    }

    public int ActiveIncidentCount
    {
        get { lock (_sync) return _activeIncidents.Count; }
    }

    public IReadOnlyDictionary<string, object?> SetStoryteller(string storytellerId)
    {
        lock (_sync)
        {
            EgoStorytellerProfile? found = _profiles.FirstOrDefault(p =>
                string.Equals(p.Id, storytellerId?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (found is null)
                return BuildResult(false, $"未知叙事者：{storytellerId}");

            _currentProfile = found;
            _nextIncidentTimerSeconds = MathF.Min(_nextIncidentTimerSeconds, RollNextIntervalSeconds(found));
            string msg = $"✦ 已切换叙事者为「{found.Name}」— {found.Subtitle}";
            AppendLog(msg);
            return BuildResult(true, msg);
        }
    }

    /// <summary>Advances the Starlight City storyteller clock while exploring. Returns true if state changed.</summary>
    public bool Tick(float deltaSeconds, string activeZoneId)
    {
        if (deltaSeconds <= 0f)
            return false;

        lock (_sync)
        {
            bool changed = false;

            if (_resonanceBuffRemainingSeconds > 0f)
            {
                _resonanceBuffRemainingSeconds = MathF.Max(0f, _resonanceBuffRemainingSeconds - deltaSeconds);
                if (_resonanceBuffRemainingSeconds <= 0f)
                    changed = true;
            }

            // Expire old unresolved dispatches gently after their window passes
            for (int i = _activeIncidents.Count - 1; i >= 0; i--)
            {
                _activeIncidents[i].RemainingSeconds -= deltaSeconds;
                if (_activeIncidents[i].RemainingSeconds <= 0f)
                {
                    AppendLog($"· 电报「{_activeIncidents[i].Title}」已随时间流逝自然结束。");
                    _activeIncidents.RemoveAt(i);
                    changed = true;
                }
            }

            if (_activeIncidents.Count < MaxActiveLetters)
            {
                _nextIncidentTimerSeconds -= deltaSeconds;
                if (_nextIncidentTimerSeconds <= 0f)
                {
                    string safeZone = string.IsNullOrWhiteSpace(activeZoneId) ? "dist_starlight_city" : activeZoneId;
                    TriggerIncidentInternal(safeZone, forcedKind: null);
                    _nextIncidentTimerSeconds = RollNextIntervalSeconds(_currentProfile);
                    changed = true;
                }
            }

            return changed;
        }
    }

    /// <summary>Immediately triggers one storyteller incident (optional specific <paramref name="forcedKind"/> for testing or manual draw).</summary>
    public IReadOnlyDictionary<string, object?> TriggerNow(string activeZoneId, EgoIncidentKind? forcedKind = null)
    {
        lock (_sync)
        {
            if (_activeIncidents.Count >= MaxActiveLetters)
            {
                int removeIdx = _activeIncidents.FindIndex(static i => i.Urgency != "urgent_red");
                if (removeIdx < 0) removeIdx = 0;
                _activeIncidents.RemoveAt(removeIdx);
            }

            string safeZone = string.IsNullOrWhiteSpace(activeZoneId) ? "dist_starlight_city" : activeZoneId;
            EgoStorytellerIncident created = TriggerIncidentInternal(safeZone, forcedKind);
            _nextIncidentTimerSeconds = RollNextIntervalSeconds(_currentProfile);

            var res = BuildResult(true, $"[{_currentProfile.ShortLabel}] 新电报：{created.Title}");
            res["incident"] = SerializeIncident(created);
            return res;
        }
    }

    /// <summary>
    /// Resolves an active incident (e.g., player won the duel, opened the Ego Drop Pod, or claimed Resonance buff),
    /// crediting DP coins, reputation, and original Ego cards directly into <see cref="PlayerCardShopService"/>.
    /// </summary>
    public IReadOnlyDictionary<string, object?> ResolveIncident(string incidentId, bool playerWon = true)
    {
        EgoStorytellerIncident? inc;
        lock (_sync)
        {
            inc = _activeIncidents.FirstOrDefault(i => string.Equals(i.IncidentId, incidentId, StringComparison.Ordinal));
            if (inc is null)
                return BuildResult(false, "该叙事事件已结算或已过期。");

            _activeIncidents.Remove(inc);
        }

        if (!playerWon)
        {
            lock (_sync)
            {
                string lossMsg = $"💨 在「{inc.Title}」中惜败，对手留下狠话后扬长而去……整理好「Ego」卡组下次赢回来！";
                AppendLog(lossMsg);
                return BuildResult(true, lossMsg);
            }
        }

        int finalCoins = inc.RewardCoins;
        if (_resonanceBuffRemainingSeconds > 0f)
            finalCoins = (int)MathF.Round(finalCoins * 1.25f / 5f) * 5;

        if (inc.Kind == EgoIncidentKind.ConditionDuelResonance)
        {
            lock (_sync)
            {
                _resonanceBuffRemainingSeconds = 90f;
            }
        }

        IReadOnlyDictionary<string, object?> shopReward = _cardShop.GrantStorytellerReward(
            bonusCoins: finalCoins,
            bonusReputation: inc.RewardReputation,
            bonusCardCode: inc.RewardCardCode,
            rarity: inc.RewardCardRarity,
            reason: inc.Title);

        lock (_sync)
        {
            _totalResolvedCount++;
            string msg = shopReward.TryGetValue("message", out object? m) && m is string s && !string.IsNullOrWhiteSpace(s)
                ? s
                : $"🏆 已完美解决「{inc.Title}」！";
            AppendLog(msg);

            var res = BuildResult(true, msg);
            res["resolved_incident_id"] = inc.IncidentId;
            res["coins_gained"] = finalCoins;
            res["rep_gained"] = inc.RewardReputation;
            res["reward_card_code"] = inc.RewardCardCode;
            res["reward_card_name"] = inc.RewardCardName;
            if (shopReward.TryGetValue("snapshot", out object? shopSnap))
                res["card_shop_snapshot"] = shopSnap;
            return res;
        }
    }

    public IReadOnlyDictionary<string, object?> DismissIncident(string incidentId)
    {
        lock (_sync)
        {
            EgoStorytellerIncident? inc = _activeIncidents.FirstOrDefault(i => string.Equals(i.IncidentId, incidentId, StringComparison.Ordinal));
            if (inc is null)
                return BuildResult(false, "该事件信件已关闭。");

            _activeIncidents.Remove(inc);
            string msg = $"🗂 已收起信件「{inc.Title}」。";
            AppendLog(msg);
            return BuildResult(true, msg);
        }
    }

    public IReadOnlyDictionary<string, object?> GetSnapshot()
    {
        lock (_sync)
        {
            return BuildSnapshotInternal();
        }
    }

    private EgoStorytellerIncident TriggerIncidentInternal(string zoneId, EgoIncidentKind? forcedKind)
    {
        EgoIncidentKind kind = forcedKind ?? PickWeightedIncidentKind(_currentProfile);
        _lastKind = kind;
        _incidentSequence++;
        string id = $"inc_{_incidentSequence:D4}";

        (int coins, int rep, _) = _cardShop.GetEconomySummary();
        float threatPoints = 100f + coins / 15f + rep * 4f;
        float rewardMult = Math.Clamp(1.0f + (threatPoints - 100f) / 600f, 1.0f, 1.65f);

        var matching = _incidentTemplates
            .Where(t => ParseIncidentKind(t.Kind) == kind)
            .ToList();

        Content.EraIncidentTemplateDef tpl = matching.Count > 0
            ? matching[_rng.Next(matching.Count)]
            : BuildMinimalFallbackTemplate(kind);

        EgoStorytellerIncident inc = BuildIncidentFromTemplate(id, zoneId, kind, tpl, rewardMult, preserveScriptActorKind: false);
        _activeIncidents.Add(inc);
        AppendLog($"📨 [{_currentProfile.ShortLabel}] {inc.Title}");
        return inc;
    }

    private EgoStorytellerIncident BuildIncidentFromTemplate(
        string id,
        string zoneId,
        EgoIncidentKind kind,
        Content.EraIncidentTemplateDef tpl,
        float rewardMultiplier,
        bool preserveScriptActorKind)
    {
        int scaledCoins = rewardMultiplier <= 1.001f
            ? Math.Max(0, tpl.RewardDp)
            : Math.Max(40, (int)MathF.Round(tpl.RewardDp * rewardMultiplier / 10f) * 10);

        string actor = tpl.Actors is { Count: > 0 } ? tpl.Actors[_rng.Next(tpl.Actors.Count)] : tpl.ShortLabel;

        int code = 0;
        string cardName = "";
        if (tpl.RewardCardMin > 0)
        {
            (code, cardName) = PickEgoCardRange(tpl.RewardCardMin, Math.Max(tpl.RewardCardMin, tpl.RewardCardMax));
        }
        else if (kind != EgoIncidentKind.ConditionDuelResonance)
        {
            (code, cardName) = PickEgoCardRange(90000201, 90000215);
        }

        CardShopRarity rarity = !string.IsNullOrWhiteSpace(tpl.RewardRarity)
            && Enum.TryParse<CardShopRarity>(tpl.RewardRarity, ignoreCase: true, out var parsedRarity)
                ? parsedRarity
                : (tpl.RequiresDuel ? CardShopRarity.UR : CardShopRarity.SR);

        string actorKind = preserveScriptActorKind && !string.IsNullOrWhiteSpace(tpl.Kind)
            ? tpl.Kind
            : MapDefaultActorKind(kind);

        string poiKind = !string.IsNullOrWhiteSpace(tpl.PoiKind)
            ? tpl.PoiKind
            : MapDefaultPoiKind(kind, tpl.RequiresDuel);

        string body = tpl.Body
            .Replace("{actor}", actor, StringComparison.Ordinal)
            .Replace("{card}", cardName, StringComparison.Ordinal)
            .Replace("{coins}", scaledCoins.ToString(), StringComparison.Ordinal);

        return new EgoStorytellerIncident
        {
            IncidentId = id,
            Kind = kind,
            Title = tpl.Title,
            ShortLabel = tpl.ShortLabel,
            Body = body,
            Urgency = tpl.Urgency,
            AccentHex = tpl.AccentHex,
            ZoneId = zoneId,
            ActorKind = actorKind,
            PoiKind = poiKind,
            RequiresDuel = tpl.RequiresDuel,
            OpponentName = tpl.RequiresDuel ? actor : "",
            BotDeckId = tpl.RequiresDuel ? tpl.BotDeckId : "",
            RewardCoins = scaledCoins,
            RewardReputation = tpl.RewardReputation,
            RewardCardCode = code,
            RewardCardRarity = rarity,
            RewardCardName = cardName,
            ActionLabel = tpl.ActionLabel,
            RemainingSeconds = tpl.DurationSeconds > 0f ? tpl.DurationSeconds : 220f,
        };
    }

    private static EgoIncidentKind ParseIncidentKind(string? raw) =>
        (raw ?? "").Trim().ToLowerInvariant() switch
        {
            "raid" or "raid_invader" => EgoIncidentKind.RaidRivalDuelist,
            "caravan" or "caravan_trader" => EgoIncidentKind.CaravanCardTraders,
            "league_bounty" or "bounty" or "league_champion" => EgoIncidentKind.QuestLeagueBounty,
            "mediation" or "mediation_challenger" => EgoIncidentKind.QuestDuelMediation,
            "resonance" => EgoIncidentKind.ConditionDuelResonance,
            _ => EgoIncidentKind.DropPodEgoCache,
        };

    private static string MapDefaultActorKind(EgoIncidentKind kind) => kind switch
    {
        EgoIncidentKind.RaidRivalDuelist => "raid_invader",
        EgoIncidentKind.DropPodEgoCache => "drop_pod",
        EgoIncidentKind.CaravanCardTraders => "caravan_trader",
        EgoIncidentKind.QuestLeagueBounty => "league_champion",
        EgoIncidentKind.QuestDuelMediation => "mediation_challenger",
        _ => "none",
    };

    private static string MapDefaultPoiKind(EgoIncidentKind kind, bool requiresDuel) => kind switch
    {
        EgoIncidentKind.RaidRivalDuelist => "RaidEntry",
        EgoIncidentKind.DropPodEgoCache => "DropPodSpot",
        EgoIncidentKind.CaravanCardTraders => "CaravanPlaza",
        EgoIncidentKind.QuestLeagueBounty => "ArenaCourt",
        EgoIncidentKind.QuestDuelMediation => "CaravanPlaza",
        EgoIncidentKind.ConditionDuelResonance => "none",
        _ => requiresDuel ? "ArenaCourt" : "DropPodSpot",
    };

    private static Content.EraIncidentTemplateDef BuildMinimalFallbackTemplate(EgoIncidentKind kind) =>
        new(
            Id: $"fallback_{kind}",
            Kind: kind.ToString(),
            Title: kind.ToString(),
            ShortLabel: "都市事件",
            Body: "星辉城突发事件（+{coins} DP）。",
            Urgency: "positive_cyan",
            AccentHex: "#38E1FF",
            Actors: ["星轨访客"],
            RewardDp: 120,
            RewardReputation: 6,
            RequiresDuel: kind is EgoIncidentKind.RaidRivalDuelist or EgoIncidentKind.CaravanCardTraders or EgoIncidentKind.QuestLeagueBounty or EgoIncidentKind.QuestDuelMediation,
            BotDeckId: "builtin:ego_resonance",
            ActionLabel: "前往处理",
            RewardCardMin: kind == EgoIncidentKind.QuestLeagueBounty ? OriginalEgoArchetypePack.EgoAceDragonCode : (kind == EgoIncidentKind.ConditionDuelResonance ? 0 : 90000201),
            RewardCardMax: kind == EgoIncidentKind.QuestLeagueBounty ? OriginalEgoArchetypePack.EgoAceDragonCode : (kind == EgoIncidentKind.ConditionDuelResonance ? 0 : 90000215));

    private (int Code, string Name) PickEgoCardRange(int minId, int maxId)
    {
        var candidates = OriginalEgoArchetypePack.Entries
            .Where(e => e.Id >= minId && e.Id <= maxId)
            .ToArray();
        if (candidates.Length == 0)
            return (OriginalEgoArchetypePack.EgoAceDragonCode, "Ego·终焉箱庭龙");
        var picked = candidates[_rng.Next(candidates.Length)];
        return (picked.Id, picked.Name);
    }

    private EgoIncidentKind PickWeightedIncidentKind(EgoStorytellerProfile p)
    {
        (EgoIncidentKind Kind, int Weight)[] pool =
        [
            (EgoIncidentKind.RaidRivalDuelist, p.WeightRaid),
            (EgoIncidentKind.DropPodEgoCache, p.WeightDropPod),
            (EgoIncidentKind.CaravanCardTraders, p.WeightCaravan),
            (EgoIncidentKind.QuestLeagueBounty, p.WeightLeagueBounty),
            (EgoIncidentKind.QuestDuelMediation, p.WeightMediation),
            (EgoIncidentKind.ConditionDuelResonance, p.WeightResonance),
        ];

        // Avoid repeating the exact same incident twice in a row unless forced
        int total = 0;
        for (int i = 0; i < pool.Length; i++)
        {
            int w = pool[i].Kind == _lastKind ? Math.Max(1, pool[i].Weight / 4) : pool[i].Weight;
            total += w;
        }

        int roll = _rng.Next(Math.Max(1, total));
        int acc = 0;
        for (int i = 0; i < pool.Length; i++)
        {
            int w = pool[i].Kind == _lastKind ? Math.Max(1, pool[i].Weight / 4) : pool[i].Weight;
            acc += w;
            if (roll < acc)
                return pool[i].Kind;
        }
        return EgoIncidentKind.DropPodEgoCache;
    }

    private float RollNextIntervalSeconds(EgoStorytellerProfile p)
    {
        float delta = ((float)_rng.NextDouble() * 2f - 1f) * p.IntervalVarianceSeconds;
        return MathF.Max(16f, p.BaseIntervalSeconds + delta);
    }

    private void AppendLog(string entry)
    {
        _historyLog.Add(entry);
        if (_historyLog.Count > 24)
            _historyLog.RemoveAt(0);
    }

    private Dictionary<string, object?> BuildResult(bool success, string message) => new()
    {
        ["success"] = success,
        ["message"] = message,
        ["snapshot"] = BuildSnapshotInternal(),
    };

    private Dictionary<string, object?> BuildSnapshotInternal()
    {
        (int coins, int rep, _) = _cardShop.GetEconomySummary();
        int threatPoints = (int)MathF.Round(100f + coins / 15f + rep * 4f);

        return new Dictionary<string, object?>
        {
            ["storyteller_id"] = _currentProfile.Id,
            ["storyteller_name"] = _currentProfile.Name,
            ["storyteller_short"] = _currentProfile.ShortLabel,
            ["storyteller_subtitle"] = _currentProfile.Subtitle,
            ["storyteller_accent"] = _currentProfile.AccentHex,
            ["next_event_seconds"] = (int)MathF.Ceiling(MathF.Max(0f, _nextIncidentTimerSeconds)),
            ["resonance_buff_seconds"] = (int)MathF.Ceiling(MathF.Max(0f, _resonanceBuffRemainingSeconds)),
            ["threat_points"] = threatPoints,
            ["resolved_count"] = _totalResolvedCount,
            ["has_active_raid"] = _activeIncidents.Any(static i => i.Kind == EgoIncidentKind.RaidRivalDuelist),
            ["has_active_caravan"] = _activeIncidents.Any(static i => i.Kind == EgoIncidentKind.CaravanCardTraders),
            ["profiles"] = _profiles.Select(static p => (object?)new Dictionary<string, object?>
            {
                ["id"] = p.Id,
                ["name"] = p.Name,
                ["short_label"] = p.ShortLabel,
                ["subtitle"] = p.Subtitle,
                ["accent_hex"] = p.AccentHex,
            }).ToList(),
            ["incidents"] = _activeIncidents.Select(SerializeIncident).Cast<object?>().ToList(),
            ["recent_logs"] = _historyLog.TakeLast(6).Cast<object?>().ToList(),
        };
    }

    private static Dictionary<string, object?> SerializeIncident(EgoStorytellerIncident inc) => new()
    {
        ["incident_id"] = inc.IncidentId,
        ["kind"] = inc.Kind.ToString(),
        ["title"] = inc.Title,
        ["short_label"] = inc.ShortLabel,
        ["body"] = inc.Body,
        ["urgency"] = inc.Urgency,
        ["accent_hex"] = inc.AccentHex,
        ["zone_id"] = inc.ZoneId,
        ["actor_kind"] = inc.ActorKind,
        ["poi_kind"] = inc.PoiKind,
        ["requires_duel"] = inc.RequiresDuel,
        ["opponent_name"] = inc.OpponentName,
        ["bot_deck_id"] = inc.BotDeckId,
        ["reward_coins"] = inc.RewardCoins,
        ["reward_reputation"] = inc.RewardReputation,
        ["reward_card_code"] = inc.RewardCardCode,
        ["reward_card_rarity"] = inc.RewardCardRarity.ToString(),
        ["reward_card_name"] = inc.RewardCardName,
        ["action_label"] = inc.ActionLabel,
        ["remaining_seconds"] = (int)MathF.Ceiling(MathF.Max(0f, inc.RemainingSeconds)),
    };
}
