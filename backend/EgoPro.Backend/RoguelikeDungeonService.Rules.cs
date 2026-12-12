using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class RoguelikeDungeonService
{
	private int DungeonValue(string key, int fallback, int minimum, int maximum, params object?[] args) =>
		_rulesEngine.TryInvokeInt(key, out int result, args) && result >= minimum && result <= maximum
			? result : fallback;

	private int ComputeRestHeal(RoguelikeDungeonRun run)
	{
		int heal = DungeonValue("calc_dungeon_rest_heal", 2400, 0, 32000, run.MaxLp);
		return Math.Clamp(heal, 0, Math.Max(0, run.MaxLp - run.CurrentLp));
	}

	private static int AwardDp(int amount, float multiplier) =>
		(int)Math.Clamp(Math.Round((double)Math.Max(0, amount) * multiplier), 0, 1_000_000);

	public static IReadOnlyList<DungeonRelicDef> AllRelics =>
		MapRelics(EraGameContentRegistry.GetOrLoadDefault());

	private static List<DungeonRelicDef> MapRelics(EraGameContentSnapshot content) =>
		content.DungeonRelics.Select(r => new DungeonRelicDef(
			Id: r.Id,
			Name: content.UiText($"dungeon.relic.{r.Id}.name", r.Name),
			ShortTag: content.UiText($"dungeon.relic.{r.Id}.short_tag",
				!string.IsNullOrWhiteSpace(r.ShortTag) ? r.ShortTag : BuildRelicShortTag(content, r)),
			Description: content.UiText($"dungeon.relic.{r.Id}.desc", r.Description),
			AccentHex: r.AccentHex,
			IconKey: r.IconKey,
			Price: Math.Max(60, r.Price),
			MaxLpBonus: r.MaxLpBonus,
			PostWinHeal: r.PostWinHeal,
			StartHandBonus: r.StartHandBonus,
			DpBonusMultiplier: r.DpBonusMultiplier)).ToList();

	public void ReloadFromContent(EraGameContentSnapshot? content)
	{
		EraGameContentSnapshot effective = content ?? EraGameContentRegistry.GetOrLoadDefault();
		lock (_sync)
		{
			_content = effective;
			_relics = MapRelics(effective);
			_mysteries = effective.DungeonMysteries
				.Where(static m => !string.IsNullOrWhiteSpace(m.OptionALabel) || !string.IsNullOrWhiteSpace(m.OptionBLabel))
				.Select(LocalizeMystery)
				.ToList();
			_enemies = effective.DungeonEnemies.Select(e => e with
			{
				Name = effective.UiText($"dungeon.enemy.{e.Id}.name", e.Name),
				NodeTitle = effective.UiText($"dungeon.enemy.{e.Id}.node_title", e.NodeTitle),
			}).ToList();
			if (ReconcilePendingEvent())
				SaveStateSafe();
		}
	}

	private DungeonMysteryDef LocalizeMystery(EraDungeonMysteryDef mystery)
	{
		string Text(string field, string original) => _content.UiText($"dungeon.mystery.{mystery.Id}.{field}", original);
		// 译文不能添加或删除分支。
		string Option(string field, string original)
		{
			if (string.IsNullOrWhiteSpace(original)) return "";
			string translated = Text(field, original);
			return string.IsNullOrWhiteSpace(translated) ? original : translated;
		}
		string Hint(string field, string original, string fallback) =>
			Text(field, string.IsNullOrWhiteSpace(original) ? _content.UiText($"dungeon.mystery.{fallback}") : original);
		return new DungeonMysteryDef(
			Id: mystery.Id,
			Title: Text("title", mystery.Title),
			Body: Text("body", mystery.Body),
			OptionALabel: Option("option_a", mystery.OptionALabel),
			OptionADesc: Hint("option_a_desc", mystery.OptionADesc, "risk"),
			OptionBLabel: Option("option_b", mystery.OptionBLabel),
			OptionBDesc: Hint("option_b_desc", mystery.OptionBDesc, "balance"),
			OptionCLabel: Option("option_c", mystery.OptionCLabel),
			OptionCDesc: Hint("option_c_desc", mystery.OptionCDesc, "safe"));
	}

	// 热载或读档只修复无法再操作的选择。保留仍有效的候选及玩家已经获得的遗物。
	private bool ReconcilePendingEvent()
	{
		if (_save.ActiveRun is not { IsActive: true, IsFailed: false, IsCompleted: false } run)
			return false;

		// 旧档缺少敌人 ID 时沿用存档名称。切换语言只改变显示，不更换已经抽定的敌人卡组。
		foreach (var node in run.Nodes)
		{
			if (node.EnemyId.Length == 0) continue;
			var enemy = _enemies.FirstOrDefault(e => e.Id == node.EnemyId);
			if (enemy is null) continue;
			node.OpponentName = enemy.Name;
			node.Title = enemy.NodeTitle;
		}

		switch (run.PendingEventKind)
		{
			case "mystery" when !_mysteries.Any(m => m.Id == run.PendingMysteryId):
				SkipMissingEvent(run);
				return true;
			case "treasure":
				int removed = run.PendingRelicOptions.RemoveAll(id => FindRelicById(id) is null || run.RelicIds.Contains(id));
				if (run.PendingRelicOptions.Count > 0)
					return removed > 0;
				run.PendingRelicOptions = RollRelicChoicesInternal(run, 3);
				if (run.PendingRelicOptions.Count == 0)
					SkipMissingEvent(run);
				return true;
			default:
				return false;
		}
	}

	private void SkipMissingEvent(RoguelikeDungeonRun run)
	{
		CompletePendingNodeInternal(run);
		_lastStatusMessage = _content.UiText("dungeon.event.removed");
		AppendRunLog(run, _lastStatusMessage);
	}

	private static bool IsMysteryChoiceAvailable(DungeonMysteryDef mystery, string choice) =>
		!string.IsNullOrWhiteSpace(choice switch
		{
			"option_a" => mystery.OptionALabel,
			"option_b" => mystery.OptionBLabel,
			"option_c" => mystery.OptionCLabel,
			_ => null,
		});

	private static string BuildRelicShortTag(EraGameContentSnapshot content, EraDungeonRelicDef r)
	{
		if (r.StartHandBonus > 0) return content.FormatText("dungeon.relic.hand", ("amount", r.StartHandBonus));
		if (r.MaxLpBonus > 0) return content.FormatText("dungeon.relic.lp", ("amount", r.MaxLpBonus));
		if (r.PostWinHeal > 0) return content.FormatText("dungeon.relic.heal", ("amount", r.PostWinHeal));
		if (r.DpBonusMultiplier > 0.01f) return content.FormatText("dungeon.relic.dp", ("amount", (int)MathF.Round(r.DpBonusMultiplier * 100f)));
		return content.UiText("dungeon.relic.default");
	}

	private DungeonRelicDef? FindRelicById(string id) =>
		_relics.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.Ordinal));

	private void ApplyRelicInternal(RoguelikeDungeonRun run, DungeonRelicDef relic)
	{
		if (!run.RelicIds.Contains(relic.Id, StringComparer.Ordinal))
			run.RelicIds.Add(relic.Id);

		if (relic.MaxLpBonus > 0)
		{
			int gain = Math.Min(Math.Max(0, 32000 - run.MaxLp), relic.MaxLpBonus);
			run.MaxLp += gain;
			run.CurrentLp = Math.Min(run.MaxLp, run.CurrentLp + gain);
		}
		if (relic.StartHandBonus > 0)
		{
			run.StartHandBonus = (int)Math.Clamp((long)run.StartHandBonus + relic.StartHandBonus, 0, 3);
		}
	}

	private int ComputeTotalPostWinHeal(RoguelikeDungeonRun run)
	{
		int total = 0;
		foreach (string id in run.RelicIds)
		{
			if (FindRelicById(id) is { PostWinHeal: > 0 } r)
				total += r.PostWinHeal;
		}
		return total;
	}

	private float ComputeTotalDpMultiplier(RoguelikeDungeonRun run)
	{
		float mult = 1.0f;
		foreach (string id in run.RelicIds)
		{
			if (FindRelicById(id) is { DpBonusMultiplier: > 0f } r)
				mult += r.DpBonusMultiplier;
		}
		return mult;
	}

	private int ComputeMerchantPurgeCost(RoguelikeDungeonRun run) =>
		_rulesEngine.TryInvokeInt("calc_dungeon_purge_cost", out int scriptedCost, run.PurgesUsed)
			? Math.Max(0, scriptedCost)
			: 75 + run.PurgesUsed * 25;
}
