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
	/// 决斗中随时由前端触发一次交互式 Gal 剧情/对话（支持 EraScript <c>@CHOICE</c> 分支选项与好感实时写回）。
	/// </summary>
	public Task<bool> TriggerInteractiveVnAsync(string eventName = "duel_talk", CancellationToken ct = default)
	{
		if (string.Equals(eventName, "duel_talk", StringComparison.Ordinal))
			Interlocked.Increment(ref _talkCount);

		DuelEraContext ctx = CaptureDuelEraContext();
		return _cutinEngine.RunInteractiveVnEventAsync(eventName, ctx, ct);
	}

	/// <summary>
	/// 供「游戏与 Mod 创作工作台」脱离决斗直接进行实机剧情模式试玩，支持自定义模拟 LP / 回合上下文。
	/// </summary>
	public Task<bool> TriggerInteractiveVnWithContextAsync(
		string eventName,
		DuelEraContext contextOverride,
		CancellationToken ct = default)
	{
		return _cutinEngine.RunInteractiveVnEventAsync(eventName, contextOverride, ct);
	}

	/// <summary>
	/// 触发非阻塞 EraScript 侧边事件演出（并返回生成的台词列表，方便 UI 与自动化测试直接校验热重载效果）。
	/// </summary>
	public Task<IReadOnlyList<EraCutinMessage>> TriggerEraCutinAsync(string eventName, CancellationToken ct = default)
	{
		DuelEraContext ctx = CaptureDuelEraContext();
		return _cutinEngine.TriggerEventAsync(eventName, ctx, ct);
	}

	public void AdvanceEraVn() => _cutinEngine.AdvanceVn();
	public void SubmitEraVnChoice(string choiceId) => _cutinEngine.SubmitVnChoice(choiceId);
	public void SkipEraVn() => _cutinEngine.SkipVn();

	private DuelEraContext CaptureDuelEraContext(AgentObservation? obs = null)
	{
		obs ??= _activeDuel?.Session.GetObservation(AgentObservationDetail.Minimal);
		if (obs is null)
			return new DuelEraContext(TalkCount: Volatile.Read(ref _talkCount));

		return new DuelEraContext(
			Turn: Math.Max(1, obs.TurnCount),
			SelfLp: obs.SelfSide.LifePoints,
			OppLp: obs.OpponentSide.LifePoints,
			Phase: string.IsNullOrWhiteSpace(obs.CurrentPhase) ? "Main1" : obs.CurrentPhase,
			HandCount: obs.SelfSide.HandCount,
			TalkCount: Volatile.Read(ref _talkCount));
	}
}
