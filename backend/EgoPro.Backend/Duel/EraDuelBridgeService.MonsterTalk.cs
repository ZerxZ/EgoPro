using Lua;

namespace EgoPro.Backend;

public sealed partial class EraDuelBridgeService
{
	private readonly Dictionary<(string Zone, int Code, string Action), int> _monsterTalkCounts = [];

	public string? MonsterReply(DuelMonsterTarget target, string action, string player, DuelEraContext ctx)
	{
		lock (_sync)
		{
			TryGetCardSpirit(target.Code, out var spirit);
			var key = (target.Zone, target.Code, action);
			int count = _monsterTalkCounts.GetValueOrDefault(key);
			_ctxPlayerName = player;
			_ctxCardName = target.Name;
			_ctxCardCode = target.Code;
			_ctxCardAtk = target.Attack;
			_ctxIsSelfSide = true;
			_ctxRemainingLp = ctx.SelfLp;
			_ctxDamageAmount = 0;
			_ctxCalloutPick = count;
			_ctxArchetype = spirit?.PersonalityArchetype ?? "";
			var prefix = $"duel_interact_{action}_";
			var events = new List<string> { $"{prefix}card_{target.Code}" };
			if (!string.IsNullOrWhiteSpace(_ctxArchetype)) events.Add(prefix + _ctxArchetype);
			events.Add(prefix + "default");

			string? line = _rulesEngine.TryInvokeKojoSayLine(events, rt =>
			{
				rt.SetGlobal("player_name", player);
				rt.SetGlobal("card_name", target.Name);
				rt.SetGlobal("card_code", target.Code);
				rt.SetGlobal("card_atk", target.Attack);
				rt.SetGlobal("remaining_lp", ctx.SelfLp);
				rt.SetGlobal("damage_amount", 0);
				rt.SetGlobal("callout_pick", count);
				rt.SetGlobal("is_self_side", true);
				rt.SetGlobal("spirit_arch", _ctxArchetype);
				rt.SetGlobal("duel", new LuaTable
				{
					["turn"] = ctx.Turn, ["phase"] = ctx.Phase, ["self_lp"] = ctx.SelfLp,
					["opp_lp"] = ctx.OppLp, ["defending"] = target.Defending, ["talk_count"] = count,
				});
			});
			if (string.IsNullOrWhiteSpace(line)) return null;
			_monsterTalkCounts[key] = count + 1;
			return line;
		}
	}
}
