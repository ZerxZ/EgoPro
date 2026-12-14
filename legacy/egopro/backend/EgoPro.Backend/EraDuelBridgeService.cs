using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

/// <summary>
/// Pre-duel wager / stakes options selectable before launching an exploration 1v1 or 2v2 duel.
/// </summary>
public enum DuelWagerKind
{
	Friendly = 0,
	BoosterPack = 1,
	DpHighStakes = 2,
	SpiritResonance = 3,
	ShadowTrial = 4,
	ReputationClash = 5,
}

public sealed record DuelWagerDefinition(
	DuelWagerKind Kind,
	string Key,
	string Label,
	string ShortBadge,
	string AccentHex,
	string RewardSummary,
	string RiskSummary,
	int WinDpBonus,
	int WinRepBonus,
	int WinFavorBonus,
	int LoseDpPenalty,
	int LoseStaminaPenalty,
	int LoseSpiritPenalty,
	bool GrantsBonusCardOnWin,
	CardShopRarity WinCardRarity,
	bool BoostsSpiritUnlock);

public sealed record CardSpiritProfile(
	int CardCode,
	string SpiritId,
	string DisplayName,
	string PersonalityArchetype,
	string AccentHex,
	string LinkedNpcId = "");

public sealed record SpecificMaterialComboRule(
	string RuleId,
	int TargetCardCode,
	int[] RequiredMaterialCodes,
	string ComboTitle,
	string AccentHex,
	string SpeakerName,
	string KojoLine);

public sealed record DuelSpiritCallout(
	string EventKind,
	string SpiritId,
	string SpeakerName,
	string BadgeText,
	string AccentHex,
	int CardCode,
	string Text,
	bool IsMaterialCombo,
	float DurationSeconds);

/// <summary>
/// Pure C# 14 / .NET 10 Era ↔ Duel Live Event Bridge (zero Godot dependencies, 100% driven by <c>data/duel/*.erc</c>):
/// <list type="bullet">
///   <item>Card-Code ↔ Card Spirit profile registry (respects AGENTS.md §3.5: monsters default to <see cref="EraGender.Genderless"/>);</item>
///   <item>Rolling per-side material tracker for Specific-Material Summon Combos;</item>
///   <item>3-tier Kojo dialogue fallback: External EraScript hook → Personality Archetype template → Neutral narration;</item>
///   <item>Pre-duel Wager catalog &amp; settlement metadata for Exploration duels.</item>
/// </list>
/// </summary>
public sealed partial class EraDuelBridgeService : IEraDuelBridgeScriptHost
{
	private static readonly DuelWagerDefinition s_minimalFallbackWager = new(
		DuelWagerKind.Friendly, "friendly", "切磋对局", "无赌注", "#38E1FF",
		"正常赏金与好感提升", "无额外风险",
		0, 0, 0, 0, 0, 0, false, CardShopRarity.R, false);

	private static readonly object s_wagerCacheLock = new();
	private static EraGameContentSnapshot? s_lastWagerSnap;
	private static IReadOnlyList<DuelWagerDefinition> s_cachedWagers = [];
	private static Dictionary<string, DuelWagerDefinition> s_wagerByKeyOrAlias = new(StringComparer.OrdinalIgnoreCase);

	private readonly object _sync = new();
	private readonly EraMonsterGenderRegistry _monsterGenders;
	private readonly EraGameplayRulesEngine _rulesEngine;
	private readonly Dictionary<int, CardSpiritProfile> _spiritsByCard = new();
	private readonly List<SpecificMaterialComboRule> _comboRules = [];
	private readonly Dictionary<string, List<(int CardCode, int Turn)>> _recentMaterials = new(StringComparer.OrdinalIgnoreCase);
	private readonly HashSet<string> _firedComboIdsThisDuel = new(StringComparer.OrdinalIgnoreCase);
	private long _lastCalloutTickMs;
	private int _calloutLineSeed;

	private string _ctxPlayerName = EraGenderRules.DefaultPlayerName;
	private string _ctxCardName = "";
	private int _ctxCardCode;
	private int _ctxCardAtk;
	private int _ctxCalloutPick;
	private int _ctxDamageAmount;
	private int _ctxRemainingLp = 8000;
	private bool _ctxIsSelfSide = true;
	private string _ctxArchetype = "energetic";
	private AlterSphereDuelModifierBundle? _activeAlterSphereModifiers;

	public EraGameplayRulesEngine RulesEngine => _rulesEngine;

	/// <summary>当前生效的 EgoAlterSphere 场地/共鸣/跨场地反应决斗修正包（未从星域发起时为 null）。</summary>
	public AlterSphereDuelModifierBundle? ActiveAlterSphereModifiers
	{
		get { lock (_sync) return _activeAlterSphereModifiers; }
	}

	public void SetActiveAlterSphereModifiers(AlterSphereDuelModifierBundle? bundle)
	{
		lock (_sync)
			_activeAlterSphereModifiers = bundle;
	}

	public EraDuelBridgeService(
		EraMonsterGenderRegistry monsterGenders,
		EraGameContentSnapshot? initialContent = null,
		IReadOnlyList<string>? initialScripts = null)
	{
		_monsterGenders = monsterGenders;
		_rulesEngine = new EraGameplayRulesEngine(duelBridgeHost: this, initialScriptPaths: initialScripts);
		ReloadFromContent(initialContent ?? EraGameContentRegistry.GetOrLoadDefault());
	}

	public (bool Success, int LoadedCount, string Error) ReloadScripts(IReadOnlyList<string> scriptPaths) =>
		_rulesEngine.ReloadScripts(scriptPaths);

	string IEraDuelBridgeScriptHost.PlayerName => _ctxPlayerName;
	string IEraDuelBridgeScriptHost.CardName => _ctxCardName;
	int IEraDuelBridgeScriptHost.CardCode => _ctxCardCode;
	int IEraDuelBridgeScriptHost.CardAtk => _ctxCardAtk;
	int IEraDuelBridgeScriptHost.CalloutPick => _ctxCalloutPick;
	int IEraDuelBridgeScriptHost.DamageAmount => _ctxDamageAmount;
	int IEraDuelBridgeScriptHost.RemainingLp => _ctxRemainingLp;
	bool IEraDuelBridgeScriptHost.IsSelfSide => _ctxIsSelfSide;
	string IEraDuelBridgeScriptHost.Archetype => _ctxArchetype;

	public static IReadOnlyList<DuelWagerDefinition> WagerCatalog
	{
		get
		{
			EnsureWagerCacheFresh();
			return s_cachedWagers;
		}
	}

	private static void EnsureWagerCacheFresh()
	{
		EraGameContentSnapshot snap = EraGameContentRegistry.GetOrLoadDefault();
		lock (s_wagerCacheLock)
		{
			if (s_cachedWagers.Count > 0 && ReferenceEquals(s_lastWagerSnap, snap))
				return;

			var list = new List<DuelWagerDefinition>(Math.Max(1, snap.DuelWagers.Count));
			var map = new Dictionary<string, DuelWagerDefinition>(StringComparer.OrdinalIgnoreCase);

			foreach (EraDuelWagerDef w in snap.DuelWagers)
			{
				DuelWagerKind kind = ParseCanonicalKind(w.KindKey);
				CardShopRarity rarity = Enum.TryParse<CardShopRarity>(w.WinCardRarity, ignoreCase: true, out var r) ? r : CardShopRarity.R;
				var def = new DuelWagerDefinition(
					Kind: kind,
					Key: w.Id,
					Label: w.Label,
					ShortBadge: w.ShortBadge,
					AccentHex: w.AccentHex,
					RewardSummary: w.RewardSummary,
					RiskSummary: w.RiskSummary,
					WinDpBonus: w.WinDpBonus,
					WinRepBonus: w.WinRepBonus,
					WinFavorBonus: w.WinFavorBonus,
					LoseDpPenalty: w.LoseDpPenalty,
					LoseStaminaPenalty: w.LoseStaminaPenalty,
					LoseSpiritPenalty: w.LoseSpiritPenalty,
					GrantsBonusCardOnWin: w.GrantsBonusCardOnWin,
					WinCardRarity: rarity,
					BoostsSpiritUnlock: w.BoostsSpiritUnlock);
				list.Add(def);
				map[w.Id] = def;
				map[w.KindKey] = def;
				foreach (string alias in w.ResolvedAliases)
				{
					if (!string.IsNullOrWhiteSpace(alias))
						map[alias.Trim()] = def;
				}
			}

			if (list.Count == 0)
			{
				list.Add(s_minimalFallbackWager);
				map["friendly"] = s_minimalFallbackWager;
			}

			s_lastWagerSnap = snap;
			s_cachedWagers = list;
			s_wagerByKeyOrAlias = map;
		}
	}

	private static DuelWagerKind ParseCanonicalKind(string? key) => (key ?? "friendly").Trim().ToLowerInvariant() switch
	{
		"booster_pack" or "pack" => DuelWagerKind.BoosterPack,
		"dp_high_stakes" or "dp_double" or "dp" or "high_stakes" => DuelWagerKind.DpHighStakes,
		"reputation_clash" or "honor" or "reputation" => DuelWagerKind.ReputationClash,
		"spirit_resonance" or "spirit" => DuelWagerKind.SpiritResonance,
		"shadow_trial" or "card_ante" or "trial" or "ur" => DuelWagerKind.ShadowTrial,
		_ => DuelWagerKind.Friendly,
	};

	public static DuelWagerKind ParseWager(string? key)
	{
		EnsureWagerCacheFresh();
		string norm = (key ?? "friendly").Trim();
		lock (s_wagerCacheLock)
		{
			if (s_wagerByKeyOrAlias.TryGetValue(norm, out DuelWagerDefinition? found))
				return found.Kind;
		}
		return ParseCanonicalKind(norm);
	}

	public static DuelWagerDefinition GetWagerDefinition(DuelWagerKind kind)
	{
		IReadOnlyList<DuelWagerDefinition> wagers = WagerCatalog;
		for (int i = 0; i < wagers.Count; i++)
		{
			if (wagers[i].Kind == kind)
				return wagers[i];
		}
		return wagers[0];
	}

	public static DuelWagerDefinition GetWagerDefinition(string? key)
	{
		EnsureWagerCacheFresh();
		string norm = (key ?? "friendly").Trim();
		lock (s_wagerCacheLock)
		{
			if (s_wagerByKeyOrAlias.TryGetValue(norm, out DuelWagerDefinition? found))
				return found;
		}
		return GetWagerDefinition(ParseCanonicalKind(norm));
	}

	public void ReloadFromContent(EraGameContentSnapshot? content)
	{
		if (content is null) return;
		lock (_sync)
		{
			_spiritsByCard.Clear();
			foreach (EraCardSpiritDef sp in content.CardSpirits)
			{
				if (sp.CardCode > 0)
				{
					_spiritsByCard[sp.CardCode] = new CardSpiritProfile(
						CardCode: sp.CardCode,
						SpiritId: sp.Id,
						DisplayName: sp.DisplayName,
						PersonalityArchetype: sp.Archetype,
						AccentHex: sp.AccentHex,
						LinkedNpcId: sp.LinkedNpcId);
				}
			}

			// Also auto-register any character in data/characters/ that explicitly sets card_code > 0 and isn't already bound
			foreach (EraCharaDef ch in content.Characters)
			{
				if (ch.LinkedCardCode > 0 && !_spiritsByCard.ContainsKey(ch.LinkedCardCode))
				{
					_spiritsByCard[ch.LinkedCardCode] = new CardSpiritProfile(
						CardCode: ch.LinkedCardCode,
						SpiritId: ch.Id,
						DisplayName: ch.Name,
						PersonalityArchetype: "elegant",
						AccentHex: ch.AccentHex,
						LinkedNpcId: ch.Id);
				}
			}

			_comboRules.Clear();
			foreach (EraMaterialComboDef mc in content.MaterialCombos)
			{
				if (mc.TargetCardCode > 0 && mc.MaterialCodes.Count > 0)
				{
					_comboRules.Add(new SpecificMaterialComboRule(
						RuleId: mc.Id,
						TargetCardCode: mc.TargetCardCode,
						RequiredMaterialCodes: mc.MaterialCodes.ToArray(),
						ComboTitle: mc.ComboTitle,
						AccentHex: mc.AccentHex,
						SpeakerName: mc.SpeakerName,
						KojoLine: mc.KojoLine));
				}
			}
		}
	}

	public void RegisterCardSpirit(CardSpiritProfile profile)
	{
		if (profile.CardCode <= 0)
			return;
		lock (_sync)
		{
			_spiritsByCard[profile.CardCode] = profile;
		}
	}

	public void RegisterMaterialCombo(SpecificMaterialComboRule rule)
	{
		if (string.IsNullOrWhiteSpace(rule.RuleId) || rule.TargetCardCode <= 0 || rule.RequiredMaterialCodes.Length == 0)
			return;
		lock (_sync)
		{
			_comboRules.RemoveAll(r => string.Equals(r.RuleId, rule.RuleId, StringComparison.OrdinalIgnoreCase));
			_comboRules.Add(rule);
		}
	}

	public bool TryGetCardSpirit(int cardCode, out CardSpiritProfile? profile)
	{
		lock (_sync)
		{
			return _spiritsByCard.TryGetValue(cardCode, out profile);
		}
	}

	public EraGender ResolveCardMonsterGender(int cardCode) => _monsterGenders.GetMonsterGender(cardCode);

	public void ResetDuelContext()
	{
		lock (_sync)
		{
			_recentMaterials.Clear();
			_firedComboIdsThisDuel.Clear();
			_monsterTalkCounts.Clear();
			_lastCalloutTickMs = 0;
		}
	}

	public void RecordMaterialCandidate(string side, int cardCode, int turn)
	{
		if (cardCode <= 0)
			return;
		string normSide = string.Equals(side, "oppo", StringComparison.OrdinalIgnoreCase) ? "oppo" : "self";
		lock (_sync)
		{
			if (!_recentMaterials.TryGetValue(normSide, out List<(int CardCode, int Turn)>? list))
			{
				list = new List<(int, int)>(16);
				_recentMaterials[normSide] = list;
			}
			list.RemoveAll(x => turn - x.Turn > 1);
			list.Add((cardCode, turn));
			if (list.Count > 24)
				list.RemoveAt(0);
		}
	}

	public DuelSpiritCallout? EvaluateSummon(
		string side,
		int cardCode,
		string cardName,
		int atk,
		int level,
		bool isAce,
		int turn,
		string playerName,
		Func<string, string?>? tier1ExternalKojo = null)
	{
		if (cardCode <= 0)
			return null;

		string normSide = string.Equals(side, "oppo", StringComparison.OrdinalIgnoreCase) ? "oppo" : "self";
		string safeCardName = string.IsNullOrWhiteSpace(cardName) ? $"卡片 #{cardCode}" : cardName.Trim();
		string safePlayer = string.IsNullOrWhiteSpace(playerName) ? EraGenderRules.DefaultPlayerName : playerName.Trim();

		lock (_sync)
		{
			if (_recentMaterials.TryGetValue(normSide, out List<(int CardCode, int Turn)>? matList) && matList.Count > 0)
			{
				for (int i = 0; i < _comboRules.Count; i++)
				{
					SpecificMaterialComboRule rule = _comboRules[i];
					if (rule.TargetCardCode != cardCode)
						continue;
					string duelKey = $"{normSide}:{rule.RuleId}";
					if (_firedComboIdsThisDuel.Contains(duelKey))
						continue;

					bool matched = false;
					for (int m = 0; m < rule.RequiredMaterialCodes.Length; m++)
					{
						int req = rule.RequiredMaterialCodes[m];
						if (matList.Any(x => x.CardCode == req && turn - x.Turn <= 1))
						{
							matched = true;
							break;
						}
					}
					if (!matched)
						continue;

					_firedComboIdsThisDuel.Add(duelKey);
					_lastCalloutTickMs = Environment.TickCount64;
					string? extCombo = tier1ExternalKojo?.Invoke("duel_material_combo");
					string finalLine = !string.IsNullOrWhiteSpace(extCombo)
						? extCombo!
						: rule.KojoLine.Replace("{player}", safePlayer, StringComparison.Ordinal);

					return new DuelSpiritCallout(
						EventKind: "material_combo",
						SpiritId: rule.RuleId,
						SpeakerName: rule.SpeakerName,
						BadgeText: $"✦ 共鸣素材连携 · {rule.ComboTitle}",
						AccentHex: rule.AccentHex,
						CardCode: cardCode,
						Text: finalLine,
						IsMaterialCombo: true,
						DurationSeconds: 4.2f);
				}
			}

			long nowMs = Environment.TickCount64;
			if (_lastCalloutTickMs > 0 && (nowMs - _lastCalloutTickMs) < 2200)
				return null;

			if (_spiritsByCard.TryGetValue(cardCode, out CardSpiritProfile? spirit))
			{
				_lastCalloutTickMs = nowMs;
				string eventKey = isAce ? "duel_ace_summon" : "duel_card_summon";
				string line = ResolveThreeTierKojo(
					eventKey,
					spirit.PersonalityArchetype,
					safeCardName,
					safePlayer,
					atk,
					normSide == "self",
					tier1ExternalKojo,
					cardCode);

				string badge = normSide == "self"
					? (isAce ? "★ 王牌卡灵降临" : "✦ 卡灵共鸣")
					: "⚡ 对手卡灵现身";

				return new DuelSpiritCallout(
					EventKind: eventKey,
					SpiritId: spirit.SpiritId,
					SpeakerName: spirit.DisplayName,
					BadgeText: badge,
					AccentHex: spirit.AccentHex,
					CardCode: cardCode,
					Text: line,
					IsMaterialCombo: false,
					DurationSeconds: isAce ? 3.8f : 3.1f);
			}

			if (isAce && (atk >= 2500 || level >= 7))
			{
				_lastCalloutTickMs = nowMs;
				string line = ResolveThreeTierKojo(
					"duel_ace_summon",
					"sovereign",
					safeCardName,
					safePlayer,
					atk,
					normSide == "self",
					tier1ExternalKojo,
					cardCode);

				return new DuelSpiritCallout(
					EventKind: "duel_ace_summon",
					SpiritId: $"card_{cardCode}",
					SpeakerName: safeCardName,
					BadgeText: normSide == "self" ? "★ 王牌降临" : "⚠ 强敌降临",
					AccentHex: normSide == "self" ? "#E6C682" : "#F26D7D",
					CardCode: cardCode,
					Text: line,
					IsMaterialCombo: false,
					DurationSeconds: 3.2f);
			}

			return null;
		}
	}

	public DuelSpiritCallout? EvaluateHeavyDamage(
		string victimSide,
		int damageAmount,
		int remainingLp,
		string playerName,
		Func<string, string?>? tier1ExternalKojo = null)
	{
		if (damageAmount < 1500)
			return null;

		bool selfHit = string.Equals(victimSide, "self", StringComparison.OrdinalIgnoreCase);
		string safePlayer = string.IsNullOrWhiteSpace(playerName) ? EraGenderRules.DefaultPlayerName : playerName.Trim();

		lock (_sync)
		{
			long nowMs = Environment.TickCount64;
			if (_lastCalloutTickMs > 0 && (nowMs - _lastCalloutTickMs) < 2400)
				return null;
			_lastCalloutTickMs = nowMs;

			string eventKey = selfHit ? "duel_heavy_damage" : "duel_deal_heavy_damage";
			string? extLine = tier1ExternalKojo?.Invoke(eventKey);
			string line;
			if (!string.IsNullOrWhiteSpace(extLine))
			{
				line = extLine!;
			}
			else
			{
				_ctxPlayerName = safePlayer;
				_ctxDamageAmount = damageAmount;
				_ctxRemainingLp = remainingLp;
				_ctxIsSelfSide = selfHit;
				string erkEvent = selfHit
					? (remainingLp <= 2000 ? "duel_heavy_damage_critical" : "duel_heavy_damage_normal")
					: "duel_deal_heavy_damage";
				line = _rulesEngine.TryInvokeKojoSayLine(
					[erkEvent, eventKey],
					rt =>
					{
						rt.SetGlobal("player_name", safePlayer);
						rt.SetGlobal("damage_amount", damageAmount);
						rt.SetGlobal("remaining_lp", remainingLp);
						rt.SetGlobal("is_self_side", selfHit);
					}) ?? (selfHit ? $"承受 {damageAmount} 点战斗伤害！" : $"造成 {damageAmount} 点战斗伤害！");
			}

			return new DuelSpiritCallout(
				EventKind: eventKey,
				SpiritId: "duel_tactician",
				SpeakerName: selfHit ? "星轨战术共振" : "卡灵协奏",
				BadgeText: selfHit ? $"⚠ 重创 -{damageAmount} LP" : $"⚔ 强袭 -{damageAmount} LP",
				AccentHex: selfHit ? "#F26D7D" : "#4ADEB8",
				CardCode: 0,
				Text: line,
				IsMaterialCombo: false,
				DurationSeconds: 3.0f);
		}
	}

	public string ResolveThreeTierKojo(
		string eventKey,
		string personalityArchetype,
		string cardName,
		string playerName,
		int atk,
		bool isSelfSide,
		Func<string, string?>? tier1ExternalKojo = null,
		int cardCode = 0)
	{
		if (tier1ExternalKojo is not null)
		{
			string? external = tier1ExternalKojo(eventKey);
			if (!string.IsNullOrWhiteSpace(external))
				return external.Trim();
		}

		int pick = Math.Abs(Interlocked.Increment(ref _calloutLineSeed)) % 2;
		string arch = (personalityArchetype ?? "").Trim().ToLowerInvariant();
		string safePlayer = string.IsNullOrWhiteSpace(playerName) ? EraGenderRules.DefaultPlayerName : playerName.Trim();
		string sidePrefix = isSelfSide ? "self" : "opp";

		var candidates = new List<string>(4);
		if (cardCode > 0)
			candidates.Add($"duel_callout_{sidePrefix}_card_{cardCode}");
		if (!string.IsNullOrEmpty(arch))
			candidates.Add($"duel_callout_{sidePrefix}_{arch}");
		candidates.Add($"duel_callout_{sidePrefix}_default");

		lock (_sync)
		{
			_ctxPlayerName = safePlayer;
			_ctxCardName = cardName;
			_ctxCardCode = cardCode;
			_ctxCardAtk = atk;
			_ctxCalloutPick = pick;
			_ctxIsSelfSide = isSelfSide;
			_ctxArchetype = arch;

			string? scripted = _rulesEngine.TryInvokeKojoSayLine(
				candidates,
				rt =>
				{
					rt.SetGlobal("player_name", safePlayer);
					rt.SetGlobal("card_name", cardName);
					rt.SetGlobal("card_code", cardCode);
					rt.SetGlobal("card_atk", atk);
					rt.SetGlobal("callout_pick", pick);
					rt.SetGlobal("is_self_side", isSelfSide);
					rt.SetGlobal("spirit_arch", arch);
				});
			if (!string.IsNullOrWhiteSpace(scripted))
				return scripted;
		}

		return isSelfSide
			? $"「{cardName}」已召唤登场。"
			: $"对手召唤了「{cardName}」。";
	}
}
