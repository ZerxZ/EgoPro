using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class RoguelikeDungeonService
{
	// =========================================================================
	// IEraDungeonScriptHost Implementation (Zero-Reflection EraScript Dungeon.*)
	// =========================================================================

	int IEraDungeonScriptHost.CurrentLp { get { lock (_sync) return _save.ActiveRun?.CurrentLp ?? 8000; } }
	int IEraDungeonScriptHost.MaxLp { get { lock (_sync) return _save.ActiveRun?.MaxLp ?? 8000; } }
	int IEraDungeonScriptHost.CurrentFloor { get { lock (_sync) return _save.ActiveRun?.CurrentFloor ?? 0; } }
	int IEraDungeonScriptHost.BattlesWon { get { lock (_sync) return _save.ActiveRun?.BattlesWon ?? 0; } }
	int IEraDungeonScriptHost.PurgesUsed { get { lock (_sync) return _save.ActiveRun?.PurgesUsed ?? 0; } }
	double IEraDungeonScriptHost.TotalDpMultiplier
	{
		get { lock (_sync) return _save.ActiveRun is { } r ? ComputeTotalDpMultiplier(r) : 1.0; }
	}

	int IEraDungeonScriptHost.HealLp(int amount)
	{
		lock (_sync)
		{
			if (_save.ActiveRun is not { } run) return 8000;
			run.CurrentLp = (int)Math.Clamp((long)run.CurrentLp + Math.Max(0, amount), 0, run.MaxLp);
			return run.CurrentLp;
		}
	}

	int IEraDungeonScriptHost.DamageLp(int amount, int minFloorLp)
	{
		lock (_sync)
		{
			if (_save.ActiveRun is not { } run) return 500;
			run.CurrentLp = Math.Max(Math.Clamp(minFloorLp, 1, Math.Max(1, run.CurrentLp)), run.CurrentLp - Math.Max(0, amount));
			return run.CurrentLp;
		}
	}

	int IEraDungeonScriptHost.AddMaxLp(int delta, int healNow)
	{
		lock (_sync)
		{
			if (_save.ActiveRun is not { } run) return 8000;
			run.MaxLp = (int)Math.Clamp((long)run.MaxLp + delta, 1000, 32000);
			if (healNow != 0)
				run.CurrentLp = (int)Math.Clamp((long)run.CurrentLp + healNow, 1, run.MaxLp);
			else
				run.CurrentLp = Math.Min(run.CurrentLp, run.MaxLp);
			return run.MaxLp;
		}
	}

	int IEraDungeonScriptHost.GrantDp(int baseDp, int rep, string rarity, string reason)
	{
		lock (_sync)
		{
			float mult = _save.ActiveRun is { } r ? ComputeTotalDpMultiplier(r) : 1.0f;
			int dp = AwardDp(baseDp, mult);
			if (_save.ActiveRun is not null)
				_save.ActiveRun.EarnedDp += dp;
			CardShopRarity cr = Enum.TryParse<CardShopRarity>(rarity, ignoreCase: true, out var parsed) ? parsed : CardShopRarity.R;
			_cardShop.GrantStorytellerReward(dp, Math.Max(0, rep), 0, cr, reason);
			return dp;
		}
	}

	string IEraDungeonScriptHost.GrantRandomCard(int salt, int baseDp, int rep, string rarity, string reason)
	{
		lock (_sync)
		{
			if (_save.ActiveRun is not { } run) return "";
			int seed = salt == 0 ? (run.Seed ^ run.CurrentFloor) : (run.Seed + salt);
			int cardCode = PickRewardCardCode(seed);
			if (cardCode > 0)
				AddCardToRunDeckInternal(run, cardCode);
			if (baseDp > 0 || rep > 0)
			{
				int dp = AwardDp(baseDp, ComputeTotalDpMultiplier(run));
				run.EarnedDp += dp;
				CardShopRarity cr = Enum.TryParse<CardShopRarity>(rarity, ignoreCase: true, out var parsed) ? parsed : CardShopRarity.SR;
				_cardShop.GrantStorytellerReward(dp, Math.Max(0, rep), cardCode, cr, reason);
			}
			return cardCode > 0 ? ResolveCardName(cardCode) : "";
		}
	}

	string IEraDungeonScriptHost.PurgeRandomCard()
	{
		lock (_sync)
		{
			if (_save.ActiveRun is not { } run || run.RunMainDeck.Count <= MinRunMainDeckSize)
				return "";
			var rng = new Random(run.Seed ^ (run.CurrentFloor * 313));
			int rmIdx = rng.Next(run.RunMainDeck.Count);
			int rmCode = run.RunMainDeck[rmIdx];
			run.RunMainDeck.RemoveAt(rmIdx);
			return ResolveCardName(rmCode);
		}
	}

	string IEraDungeonScriptHost.TryGrantRandomRelic()
	{
		lock (_sync)
		{
			if (_save.ActiveRun is not { } run) return "";
			List<string> avail = RollRelicChoicesInternal(run, 1);
			if (avail.Count > 0 && FindRelicById(avail[0]) is { } rel)
			{
				ApplyRelicInternal(run, rel);
				return rel.Name;
			}
			return "";
		}
	}

	void IEraDungeonScriptHost.SetOutcomeMessage(string message)
	{
		lock (_sync)
		{
			_scriptOutcomeKey = "";
			_scriptOutcomeMessage = message ?? "";
		}
	}

	void IEraDungeonScriptHost.SetOutcomeText(string key, string item)
	{
		lock (_sync)
		{
			_scriptOutcomeMessage = "";
			_scriptOutcomeKey = key ?? "";
			_scriptOutcomeItem = item ?? "";
		}
	}
}
