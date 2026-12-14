using System.Collections.Concurrent;
using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using WindBot;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.AgentBridge;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Scripting;
using YGOProSharp.NativeApi;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;
using YGOProSharp.Server;
using YGOProSharp.Server.Addons;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	/// <summary>
	/// Match 局间换副卡组阶段：基于当前活跃对局卡组构建权威 <see cref="SideDeckChangeSession"/>。
	/// </summary>
	public SideDeckChangeSession? CreateActiveSideDeckSession(int timeoutSeconds = 120)
	{
		ActiveDuelInstance? duel = _activeDuel;
		if (duel is null)
			return null;
		return new SideDeckChangeSession(duel.CurrentPlayerDeck, _namedCards, duel.MatchDuelNumber, timeoutSeconds);
	}

	/// <summary>
	/// 获取上一局对手暴露过的所有卡片情报（供换备右侧 <c>sideReference</c> 情报窗参考）。
	/// </summary>
	public IReadOnlyList<(int Code, string SourceNote)> GetOpponentExposedForSide()
	{
		ActiveDuelInstance? duel = _activeDuel;
		if (duel is null)
			return [];
		return duel.PacketTracker.GetOpponentExposedSnapshot()
			.Select(static e => (e.Code, e.SourceNote))
			.ToArray();
	}

	/// <summary>
	/// 提交 Match 局间换备后的卡组并进入下一局（内置与服务端 <c>Deck.Check</c> 等价的前置校验）。
	/// </summary>
	public (bool Success, string Message) SubmitSideDeckChange(YdkDeckData updatedDeck)
	{
		ArgumentNullException.ThrowIfNull(updatedDeck);
		ActiveDuelInstance? duel = _activeDuel;
		if (duel is null)
			return (false, "当前没有正在进行的 Match 对局。");

		var verifier = new SideDeckChangeSession(duel.CurrentPlayerDeck, _namedCards, duel.MatchDuelNumber);
		verifier.Main.Clear(); verifier.Main.AddRange(updatedDeck.Main);
		verifier.Extra.Clear(); verifier.Extra.AddRange(updatedDeck.Extra);
		verifier.Side.Clear(); verifier.Side.AddRange(updatedDeck.Side);
		SideChangeValidation check = verifier.Validate();
		if (!check.IsValid)
			return (false, check.Message);

		(bool ok, string msg) = duel.Session.SubmitDeck(updatedDeck);
		if (!ok)
			return (false, msg);

		duel.CurrentPlayerDeck = updatedDeck;
		duel.PlayerMainDeckCodes = updatedDeck.Main.ToArray();
		duel.PlayerExtraDeckCodes = updatedDeck.Extra.ToArray();
		duel.SideDeckingEmitted = false;
		duel.WakeMonitor();
		EnqueueSystem("side_decking_submitted", new Dictionary<string, object?>
		{
			["duel_number"] = duel.MatchDuelNumber,
			["main_count"] = updatedDeck.Main.Count,
			["extra_count"] = updatedDeck.Extra.Count,
			["side_count"] = updatedDeck.Side.Count,
		});
		return (true, $"已提交第 {duel.MatchDuelNumber} 局换备卡组，正在进入下一局！");
	}
}
