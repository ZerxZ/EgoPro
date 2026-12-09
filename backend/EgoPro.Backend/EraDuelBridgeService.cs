using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

/// <summary>
/// Pre-duel wager / stakes options selectable before launching an exploration 1v1 or 2v2 duel.
/// Inspired by eraOCG2's COMFS480 wager system, adapted to 100% original Starlight City rules.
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
/// Pure C# 14 / .NET 10 Era ↔ Duel Live Event Bridge (zero Godot dependencies):
/// <list type="bullet">
///   <item>Card-Code ↔ Card Spirit profile registry (respects AGENTS.md §3.5: monsters default to <see cref="EraGender.Genderless"/>);</item>
///   <item>Rolling per-side material tracker for Specific-Material Summon Combos (inspired by <c>指定素材イベント.ERB</c>);</item>
///   <item>3-tier Kojo dialogue fallback: External EraScript hook → Personality Archetype template → Neutral narration;</item>
///   <item>Pre-duel Wager catalog &amp; settlement metadata for Exploration duels.</item>
/// </list>
/// </summary>
public sealed class EraDuelBridgeService
{
	private static readonly IReadOnlyList<DuelWagerDefinition> s_wagers =
	[
		new(
			DuelWagerKind.Friendly, "friendly", "切磋对局", "无赌注", "#38E1FF",
			"正常赏金与好感提升", "无额外风险",
			WinDpBonus: 0, WinRepBonus: 0, WinFavorBonus: 0,
			LoseDpPenalty: 0, LoseStaminaPenalty: 0, LoseSpiritPenalty: 0,
			GrantsBonusCardOnWin: false, CardShopRarity.R, BoostsSpiritUnlock: false),
		new(
			DuelWagerKind.BoosterPack, "booster_pack", "卡包赌约", "赌卡包", "#4ADEB8",
			"+80 DP · 赠精罕(SR)补充单卡×1", "落败损失 60 DP",
			WinDpBonus: 80, WinRepBonus: 4, WinFavorBonus: 8,
			LoseDpPenalty: 60, LoseStaminaPenalty: 0, LoseSpiritPenalty: 0,
			GrantsBonusCardOnWin: true, CardShopRarity.SR, BoostsSpiritUnlock: false),
		new(
			DuelWagerKind.DpHighStakes, "dp_high_stakes", "高额星币赌注", "高额DP", "#E6C682",
			"+260 DP · 口碑 +15", "落败损失 140 DP",
			WinDpBonus: 260, WinRepBonus: 15, WinFavorBonus: 12,
			LoseDpPenalty: 140, LoseStaminaPenalty: 0, LoseSpiritPenalty: 0,
			GrantsBonusCardOnWin: false, CardShopRarity.R, BoostsSpiritUnlock: false),
		new(
			DuelWagerKind.ReputationClash, "reputation_clash", "荣耀口碑赌斗", "争口碑", "#FB7185",
			"+180 DP · 口碑 +32 · 好感 +24", "落败消耗 15 精气 · 10 体力",
			WinDpBonus: 180, WinRepBonus: 32, WinFavorBonus: 24,
			LoseDpPenalty: 0, LoseStaminaPenalty: 10, LoseSpiritPenalty: 15,
			GrantsBonusCardOnWin: false, CardShopRarity.SR, BoostsSpiritUnlock: false),
		new(
			DuelWagerKind.SpiritResonance, "spirit_resonance", "卡灵共鸣赌约", "唤卡灵", "#E68BB8",
			"好感 +48 · 高概率唤醒对应卡灵", "落败消耗 15 精气",
			WinDpBonus: 60, WinRepBonus: 6, WinFavorBonus: 48,
			LoseDpPenalty: 0, LoseStaminaPenalty: 0, LoseSpiritPenalty: 15,
			GrantsBonusCardOnWin: false, CardShopRarity.SR, BoostsSpiritUnlock: true),
		new(
			DuelWagerKind.ShadowTrial, "shadow_trial", "星轨巅峰试炼", "极罕UR", "#C4B5FD",
			"+350 DP · 口碑 +24 · 极罕(UR)闪卡×1", "落败损失 180 DP · 20 体力",
			WinDpBonus: 350, WinRepBonus: 24, WinFavorBonus: 22,
			LoseDpPenalty: 180, LoseStaminaPenalty: 20, LoseSpiritPenalty: 0,
			GrantsBonusCardOnWin: true, CardShopRarity.UR, BoostsSpiritUnlock: true),
	];

	private readonly object _sync = new();
	private readonly EraMonsterGenderRegistry _monsterGenders;
	private readonly Dictionary<int, CardSpiritProfile> _spiritsByCard = new();
	private readonly List<SpecificMaterialComboRule> _comboRules = [];
	private readonly Dictionary<string, List<(int CardCode, int Turn)>> _recentMaterials = new(StringComparer.OrdinalIgnoreCase);
	private readonly HashSet<string> _firedComboIdsThisDuel = new(StringComparer.OrdinalIgnoreCase);
	private long _lastCalloutTickMs;
	private int _calloutLineSeed;

	public EraDuelBridgeService(EraMonsterGenderRegistry monsterGenders)
	{
		_monsterGenders = monsterGenders;
		SeedDefaultOriginalMappings();
	}

	public static IReadOnlyList<DuelWagerDefinition> WagerCatalog => s_wagers;

	public static DuelWagerKind ParseWager(string? key) => (key ?? "friendly").Trim().ToLowerInvariant() switch
	{
		"booster_pack" or "pack" => DuelWagerKind.BoosterPack,
		"dp_high_stakes" or "dp_double" or "dp" or "high_stakes" => DuelWagerKind.DpHighStakes,
		"reputation_clash" or "honor" or "reputation" => DuelWagerKind.ReputationClash,
		"spirit_resonance" or "spirit" => DuelWagerKind.SpiritResonance,
		"shadow_trial" or "card_ante" or "trial" or "ur" => DuelWagerKind.ShadowTrial,
		_ => DuelWagerKind.Friendly,
	};

	public static DuelWagerDefinition GetWagerDefinition(DuelWagerKind kind)
	{
		for (int i = 0; i < s_wagers.Count; i++)
		{
			if (s_wagers[i].Kind == kind)
				return s_wagers[i];
		}
		return s_wagers[0];
	}

	public static DuelWagerDefinition GetWagerDefinition(string? key) => GetWagerDefinition(ParseWager(key));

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
			_lastCalloutTickMs = 0;
		}
	}

	/// <summary>
	/// Records a card leaving the field/hand/overlay to GY or Banished during the active turn so specific-material
	/// summon combos (Tribute / Synchro / Fusion / Xyz / Link / Resurrection) can trigger cleanly on the subsequent summon.
	/// </summary>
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
			// Keep only recent current-turn and previous-turn candidates
			list.RemoveAll(x => turn - x.Turn > 1);
			list.Add((cardCode, turn));
			if (list.Count > 24)
				list.RemoveAt(0);
		}
	}

	/// <summary>
	/// Evaluates a live monster summon and returns an optional non-blocking <see cref="DuelSpiritCallout"/>.
	/// Checks Specific-Material Combos first, then Card Spirit Profiles, then high-ATK Ace callouts.
	/// </summary>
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
			// 1. Highest priority: Specific-Material Summon Combo (never throttled, fires once per rule per duel)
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

			// Throttle ordinary spirit callouts slightly so combo chains stay crisp & readable
			long nowMs = Environment.TickCount64;
			if (_lastCalloutTickMs > 0 && (nowMs - _lastCalloutTickMs) < 2200)
				return null;

			// 2. Card Spirit Registry Match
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
					tier1ExternalKojo);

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

			// 3. Generic high-impact Ace Monster fallback (even for BYOD external decks!)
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
					tier1ExternalKojo);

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

	/// <summary>
	/// Evaluates a heavy LP damage swing (>= 1500) to trigger a crisp 3-tier combat reaction callout.
	/// </summary>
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
			string line = !string.IsNullOrWhiteSpace(extLine)
				? extLine!
				: selfHit
					? (remainingLp <= 2000
						? $"承受了 {damageAmount} 点重击……{safePlayer}，冷静下来，下一张抽卡一定能逆转局势！"
						: $"遭受 {damageAmount} 点战斗伤害！别急着交出底牌，稳住节奏寻找反击窗口！")
					: $"漂亮的一击！直接削减对手 {damageAmount} 点基本分，胜机已经牢牢握在手中！";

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

	/// <summary>
	/// 3-Tier Kojo Resolution Engine:
	/// Tier 1: External EraScript (<c>.erk/.ers</c>) hook → Tier 2: Personality Archetype template → Tier 3: Default narration.
	/// </summary>
	public string ResolveThreeTierKojo(
		string eventKey,
		string personalityArchetype,
		string cardName,
		string playerName,
		int atk,
		bool isSelfSide,
		Func<string, string?>? tier1ExternalKojo = null)
	{
		// Tier 1: External project EraScript kojo
		if (tier1ExternalKojo is not null)
		{
			string? external = tier1ExternalKojo(eventKey);
			if (!string.IsNullOrWhiteSpace(external))
				return external.Trim();
		}

		// Tier 2: Built-in Personality Archetype Kojo Templates (100% original neutral text)
		int pick = Math.Abs(Interlocked.Increment(ref _calloutLineSeed)) % 2;
		string arch = (personalityArchetype ?? "").Trim().ToLowerInvariant();
		if (isSelfSide)
		{
			return arch switch
			{
				"energetic" => pick == 0
					? $"交给我吧，{playerName}！「{cardName}」全速登场，一口气把牌桌气氛点燃！"
					: $"呼呼，等这一刻好久啦！{playerName}，让我们用最爽快的连锁拿下这一局！",
				"scholar" => pick == 0
					? $"星轨回路校验完毕——「{cardName}」已展开，接下来的一切都在计算之中，{playerName}。"
					: $"翻开命运的下一页吧。{playerName}，这张牌会为你铺平通往胜利的路线。",
				"knight" => pick == 0
					? $"以星辉之刃起誓！「{cardName}」（ATK {atk}）在此列阵，绝不让对手越雷池一步！"
					: $"正面迎击才是决斗者的美学！{playerName}，下达进军指令吧！",
				"cool" => pick == 0
					? $"……切入战场。「{cardName}」准备就绪，对手的破绽我已经看穿了。"
					: $"多余的寒暄就免了，{playerName}。用这一回合直接奠定胜局吧。",
				"sovereign" => pick == 0
					? $"聆听自我共鸣的终焉回响——「{cardName}」（ATK {atk}）君临决斗舞台！"
					: $"箱庭与星轨在此交汇！{playerName}，见证王牌压制全场的绝对力量！",
				"elegant" => pick == 0
					? $"伴随着清澈的星光旋律，「{cardName}」轻盈现身。愿这一手为你带来好运，{playerName}。"
					: $"节奏正按照最优雅的轨迹流动着呢，{playerName}，请继续你的华丽展开吧。",
				_ => $"「{cardName}」响应了 {playerName} 的召唤，星辉能量在场地上奔涌！", // Tier 3 fallback
			};
		}

		// Opponent-side callout
		return arch switch
		{
			"sovereign" => $"强烈的压迫感笼罩了场地——对手召唤了「{cardName}」（ATK {atk}）！",
			"knight" => $"对手的「{cardName}」举起战刃逼近防线，必须立刻制定对策！",
			_ => $"对手场地上显现了「{cardName}」，小心对方的后续连锁展开！",
		};
	}

	private void SeedDefaultOriginalMappings()
	{
		// 100% Original Starlight Pack (90000101–90000108) & Ego Archetype Pack (90000201–90000208)
		// Obeys AGENTS.md §3 & §3.5: Zero Konami assets; monster gender stays Genderless unless overridden in EraMonsterGenderRegistry.
		RegisterCardSpirit(new(OriginalStarlightPack.AriaAceCode, "aria", "星光魔导士 · 艾莉娅", "elegant", "#38E1FF", "aria"));
		RegisterCardSpirit(new(OriginalStarlightPack.LeonAceCode, "challenger_leo", "苍雷战骑 · 雷欧", "knight", "#E68BB8", "challenger_leo"));
		RegisterCardSpirit(new(90000103, "spirit_amber", "星光见习生 · 琥珀", "energetic", "#FBBF24", "spirit_amber"));
		RegisterCardSpirit(new(90000104, "spirit_iris", "星光司书 · 鸢尾", "scholar", "#A78BFA", "spirit_iris"));
		RegisterCardSpirit(new(90000105, "spirit_noah", "棱镜剑士 · 诺亚", "knight", "#60A5FA"));
		RegisterCardSpirit(new(90000106, "spirit_falcon", "疾风侦察机 · 隼影", "cool", "#34D399"));
		RegisterCardSpirit(new(90000107, "spirit_talos", "方晶重盾卫 · 塔罗斯", "knight", "#94A3B8"));
		RegisterCardSpirit(new(90000108, "spirit_selena", "夜幕占星师 · 塞蕾娜", "scholar", "#C084FC"));

		RegisterCardSpirit(new(90000201, "spirit_ego_observer", "Ego·初醒观测者", "scholar", "#38BDF8", "spirit_ego_observer"));
		RegisterCardSpirit(new(90000202, "spirit_ego_builder", "Ego·方晶构筑师", "cool", "#4ADEB8"));
		RegisterCardSpirit(new(90000203, "spirit_ego_watcher", "Ego·箱庭守望者", "elegant", "#68D3E8"));
		RegisterCardSpirit(new(90000204, "spirit_ego_vanguard", "Ego·星轨先锋", "energetic", "#F97316"));
		RegisterCardSpirit(new(90000205, "spirit_ego_tuner", "Ego·共鸣调律者", "elegant", "#D89CE6"));
		RegisterCardSpirit(new(90000206, "spirit_ego_arbiter", "Ego·次元仲裁官", "cool", "#818CF8"));
		RegisterCardSpirit(new(90000207, "spirit_ego_sovereign", "Ego·王座主宰者", "sovereign", "#F59E0B"));
		RegisterCardSpirit(new(OriginalEgoArchetypePack.EgoAceDragonCode, "spirit_ego_dragon", "Ego·终焉箱庭龙", "sovereign", "#E6C682", "spirit_ego_dragon"));

		// Built-in Specific-Material Summon Combo rules (100% original Starlight/Ego cards!)
		RegisterMaterialCombo(new(
			RuleId: "combo_ego_dragon_resonance",
			TargetCardCode: OriginalEgoArchetypePack.EgoAceDragonCode,
			RequiredMaterialCodes: [90000201, 90000205, 90000206, 90000207],
			ComboTitle: "自我共鸣升华",
			AccentHex: "#E6C682",
			SpeakerName: "Ego·终焉箱庭龙",
			KojoLine: "承接自我回路的星辉残响——{player}，箱庭的终焉与新生在此刻合而为一！"));

		RegisterMaterialCombo(new(
			RuleId: "combo_aria_starlight_lineage",
			TargetCardCode: OriginalStarlightPack.AriaAceCode,
			RequiredMaterialCodes: [90000103, 90000104, 90000108],
			ComboTitle: "星光魔导传承",
			AccentHex: "#38E1FF",
			SpeakerName: "星光魔导士 · 艾莉娅",
			KojoLine: "琥珀与鸢尾点亮的星芒由我来接续！{player}，看清这条必胜的星轨吧！"));

		RegisterMaterialCombo(new(
			RuleId: "combo_leon_thunder_charge",
			TargetCardCode: OriginalStarlightPack.LeonAceCode,
			RequiredMaterialCodes: [90000105, 90000106, 90000107],
			ComboTitle: "先锋雷霆突进",
			AccentHex: "#E68BB8",
			SpeakerName: "苍雷战骑 · 雷欧",
			KojoLine: "前锋撕开的突破口绝不会浪费！{player}，全功率雷霆装甲正面突破！"));
	}
}
