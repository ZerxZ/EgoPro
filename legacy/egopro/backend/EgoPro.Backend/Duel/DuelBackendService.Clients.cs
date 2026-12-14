using WindBot;
using YGOProSharp.AgentBridge;
using YGOProSharp.Protocol;
using YGOProSharp.Server;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	// 连接阶段可能只建好部分客户端。先保存句柄，入座或提交卡组失败时也能清理订阅。
	private sealed class JoiningClients(DuelStartPlan plan) : IDisposable
	{
		public readonly DuelProgressTracker Progress = new(plan.SessionId, plan.Engine, plan.IsTag,
			plan.Request.AiVsAiSpectate, plan.Request.SolitaireHandTest);
		public AgentDuelSession? Session;
		public AgentDuelSession? DummySession;
		public InMemoryNetworkTransport? Transport;
		public LocalPlayerDuelTransport? Player;
		public Action<byte[]>? Sniffer;
		public readonly RpsStateBox Rps = new();
		public readonly ChainTimingStateBox ChainTiming = new();
		public readonly DuelClientPacketTracker Packets = new();

		public void Dispose()
		{
			if (Transport is not null && Sniffer is not null) Transport.DataReceived -= Sniffer;
			try { DummySession?.Dispose(); } catch { }
			try { Session?.Dispose(); } catch { }
		}
	}

	private async Task ConnectClientsAsync(DuelStartPlan plan, YGOProSharpServerHost host,
		WindBotService windBotService, string playerName, JoiningClients clients, CancellationToken ct)
	{
		var request = plan.Request;
		var seats = new LocalDuelSeats(host, windBotService, _mount.Locale, _eraContent, clients.Progress);
		if (request.AiVsAiSpectate)
		{
			string file = _mount.MaterializeTempYdk(plan.PlayerDeck, "SpectateP1Deck");
			var option = _mount.PlayerDecks.FirstOrDefault(deck =>
				string.Equals(deck.Id, request.PlayerDeckId, StringComparison.OrdinalIgnoreCase));
			string executor = DuelBotStrategy.Resolve(option, request.PlayerDeckId, plan.PlayerDeck.Name);
			await seats.JoinBotAsync(0, playerName, executor, file, ct).ConfigureAwait(false);
		}
		else
		{
			await ConnectLocalClientAsync(plan, host, clients, playerName, ct).ConfigureAwait(false);
			clients.Session!.SubmitDeck(plan.PlayerDeck);
		}

		// 每次只加入一个席位，最后一人确认后才连接观众。
		if (plan.IsTag) await Join(1, plan.Lineup.Partner).ConfigureAwait(false);
		if (request.SolitaireHandTest)
			await JoinPracticeTargetAsync(plan.Lineup.Opponent, host, clients, ct).ConfigureAwait(false);
		else
			await Join(plan.IsTag ? 2 : 1, plan.Lineup.Opponent).ConfigureAwait(false);
		if (plan.IsTag) await Join(3, plan.Lineup.Opponent2).ConfigureAwait(false);

		if (request.AiVsAiSpectate)
			await ConnectLocalClientAsync(plan, host, clients, "Spectator", ct).ConfigureAwait(false);
		else
			await seats.StartAsHostAsync(clients.Session!, plan.IsTag, ct).ConfigureAwait(false);

		Task Join(int slot, BotSeat seat) => seats.JoinBotAsync(slot, seat.Name, seat.Executor, seat.File, ct);
	}

	private async Task ConnectLocalClientAsync(DuelStartPlan plan, YGOProSharpServerHost host,
		JoiningClients clients, string name, CancellationToken ct)
	{
		bool observer = plan.Request.AiVsAiSpectate;
		clients.Transport = observer ? host.CreateLocalTransport() : DuelSeatTransport.Connect(host, clients.Progress, 0);
		clients.Sniffer = packet => HandleClientTransportPacket(plan.SessionId, packet,
			clients.Rps, clients.ChainTiming, clients.Packets);
		clients.Transport.DataReceived += clients.Sniffer;
		if (!observer) clients.Player = new LocalPlayerDuelTransport(clients.Transport);
		clients.Session = new AgentDuelSession(plan.SessionId, Guid.Empty, name, "local", "",
			observer ? clients.Transport : clients.Player!, () => _namedCards, ProtocolClientVersion, joinAsObserver: observer);
		if (!observer) ApplyChainModeToSession(clients.Session, plan.Request.ChainMode);
		var message = _eraContent.UiText(observer ? "duel.launch.observer_failed" : "duel.launch.join_failed");
		await RequireJoinedAsync(clients.Session, message, ct).ConfigureAwait(false);
	}

	private async Task JoinPracticeTargetAsync(BotSeat target, YGOProSharpServerHost host,
		JoiningClients clients, CancellationToken ct)
	{
		var dummy = new AgentDuelSession(Guid.NewGuid().ToString("N"), Guid.Empty, target.Name,
			"local", "", DuelSeatTransport.Connect(host, clients.Progress, 1), () => _namedCards, ProtocolClientVersion);
		clients.DummySession = dummy;
		await RequireJoinedAsync(dummy, _eraContent.UiText("duel.launch.practice_failed"), ct).ConfigureAwait(false);
		dummy.SubmitDeck(target.Deck);
		await dummy.SetReadyAsync(ready: true, startIfHost: false, AgentObservationDetail.Minimal, ct)
			.ConfigureAwait(false);
	}

	private static async Task RequireJoinedAsync(AgentDuelSession session, string failure, CancellationToken ct)
	{
		// 上游在等待循环条件处发现取消时返回当前入座状态，只有在 Delay 内取消才会抛异常。
		ct.ThrowIfCancellationRequested();
		bool joined = await session.WaitUntilJoinedAsync(TimeSpan.FromSeconds(3), ct).ConfigureAwait(false);
		ct.ThrowIfCancellationRequested();
		if (!joined) throw new InvalidOperationException(failure);
	}
}
