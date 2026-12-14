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
	private sealed class RpsStateBox
	{
		public int Round;
		public int LastSelfHand;
		public int LastOppHand;
		public volatile string LastOutcome = "";
		public volatile string LastReason = "";
		public volatile string LastSelfLabel = "";
		public volatile string LastOppLabel = "";
	}

	private sealed class ChainTimingStateBox
	{
		public int LastCount;
		public int LastSpeCount;
		public int LastWinReason = -1;
		public int RetryCount;
	}

	private static async Task RunSolitaireDummyLoopAsync(AgentDuelSession dummy, CancellationToken ct)
	{
		long lastHandledPromptId = -1;
		try
		{
			while (!ct.IsCancellationRequested)
			{
				AgentPendingPrompt? prompt = dummy.GetPendingPrompt();
				if (prompt is not null && prompt.PromptId != lastHandledPromptId && prompt.Choices.Count > 0)
				{
					lastHandledPromptId = prompt.PromptId;
					string ptype = (prompt.PromptType ?? "").Trim().ToLowerInvariant();

					if (ptype is "rock_paper_scissors" or "duel_rps")
					{
						// 始终出布 (2)，保证玩家出剪刀 (0) 首轮必胜不平局
						int pick = prompt.Choices.Count > 2 ? 2 : 0;
						await dummy.SubmitActionAsync(actionIndex: pick, indices: null, expectedPromptId: prompt.PromptId, detail: AgentObservationDetail.Minimal, waitSettleMs: 15, cancellationToken: ct).ConfigureAwait(false);
					}
					else if (ptype == "select_turn_order")
					{
						// 若意外获得先后攻权，让玩家先攻 (1 = 后攻)
						int pick = prompt.Choices.Count > 1 ? 1 : 0;
						await dummy.SubmitActionAsync(actionIndex: pick, indices: null, expectedPromptId: prompt.PromptId, detail: AgentObservationDetail.Minimal, waitSettleMs: 15, cancellationToken: ct).ConfigureAwait(false);
					}
					else if (prompt.SupportsMultiSelect)
					{
						if (prompt.CanCancel)
						{
							AgentLegalActionChoice? cancel = prompt.Choices.FirstOrDefault(static c => c.Kind is "cancel" or "finish" or "pass_chain");
							if (cancel is not null)
							{
								await dummy.SubmitActionAsync(actionIndex: cancel.ActionIndex, indices: null, expectedPromptId: prompt.PromptId, detail: AgentObservationDetail.Minimal, waitSettleMs: 15, cancellationToken: ct).ConfigureAwait(false);
								continue;
							}
						}
						List<AgentLegalActionChoice> realCards = prompt.Choices
							.Where(static c => c.Kind is not ("cancel" or "finish" or "pass_chain"))
							.ToList();
						int takeCount = Math.Clamp(prompt.MinSelect > 0 ? prompt.MinSelect : 1, 1, Math.Max(1, realCards.Count));
						List<int> picks = realCards.Take(takeCount).Select(static c => c.ActionIndex).ToList();
						await dummy.SubmitActionAsync(actionIndex: null, indices: picks, expectedPromptId: prompt.PromptId, detail: AgentObservationDetail.Minimal, waitSettleMs: 15, cancellationToken: ct).ConfigureAwait(false);
					}
					else
					{
						// 零干扰木桩策略：跳过所有连锁、直接结束回合、拒绝所有可选发动
						AgentLegalActionChoice chosen = prompt.Choices
							.OrderBy(static c => c.Kind switch
							{
								"pass_chain" => 0,
								"to_end_phase" => 1,
								"no" => 2,
								"cancel" => 3,
								"finish" => 4,
								"to_m2" => 5,
								_ => 10,
							})
							.First();
						await dummy.SubmitActionAsync(actionIndex: chosen.ActionIndex, indices: null, expectedPromptId: prompt.PromptId, detail: AgentObservationDetail.Minimal, waitSettleMs: 15, cancellationToken: ct).ConfigureAwait(false);
					}
				}
				await Task.Delay(25, ct).ConfigureAwait(false);
			}
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
		}
		catch
		{
		}
	}

	private sealed class ActiveDuelInstance(
		IOcgRuntime ocgRuntime,
		YGOProSharpServerHost host,
		WindBotService windBotService,
		AgentDuelSession session,
		AgentDuelSession? dummySession,
		bool isSolitaire,
		bool solitaireGoFirst,
		bool isMatch,
		YdkDeckData initialPlayerDeck,
		string chainMode,
		int[] playerMainDeckCodes,
		int[] playerExtraDeckCodes,
		InMemoryNetworkTransport? observedClientTransport,
		LocalPlayerDuelTransport? localPlayer,
		Action<byte[]>? rpsSniffer,
		RpsStateBox rpsState,
		ChainTimingStateBox chainTimingState,
		DuelClientPacketTracker packetTracker,
		bool isTag,
		int startLp,
		string partnerName,
		string opponentName,
		string opponent2Name) : IAsyncDisposable
	{
		private readonly SemaphoreSlim _wakeSignal = new(0, 1);

		public IOcgRuntime OcgRuntime { get; } = ocgRuntime;
		public YGOProSharpServerHost Host { get; } = host;
		public WindBotService WindBotService { get; } = windBotService;
		public AgentDuelSession Session { get; } = session;
		public required DuelProgressTracker Progress { get; init; }
		public LocalPlayerDuelTransport? LocalPlayer { get; } = localPlayer;
		public AgentDuelSession? DummySession { get; } = dummySession;
		public required string SeatZeroName { get; init; }
		public required EraGender SeatZeroGender { get; init; }
		public bool IsSpectator { get; init; }
		public bool IsSolitaire { get; } = isSolitaire;
		public bool SolitaireGoFirst { get; } = solitaireGoFirst;
		public bool IsMatch { get; } = isMatch;
		public YdkDeckData CurrentPlayerDeck { get; set; } = initialPlayerDeck;
		public int MatchDuelNumber { get; set; } = 1;
		public bool SideDeckingEmitted { get; set; }
		public IReadOnlyList<int> PlayerMainDeckCodes { get; set; } = playerMainDeckCodes;
		public IReadOnlyList<int> PlayerExtraDeckCodes { get; set; } = playerExtraDeckCodes;
		public RpsStateBox RpsState { get; } = rpsState;
		public ChainTimingStateBox ChainTimingState { get; } = chainTimingState;
		public DuelClientPacketTracker PacketTracker { get; } = packetTracker;
		public bool IsTag { get; } = isTag;
		public int StartLp { get; } = startLp;
		public string PartnerName { get; } = partnerName;
		public string OpponentName { get; } = opponentName;
		public string Opponent2Name { get; } = opponent2Name;
		public CancellationTokenSource Cts { get; } = new();
		public Task? PumpTask { get; set; }
		public Task? DummyPumpTask { get; set; }
		public volatile string ChainMode = chainMode;
		public long RetryPromptId = -1;
		public long ManualPromptId { get; set; } = -1;
		public long LastEmittedPromptId { get; set; } = -1;
		public int TotalSummons;
		public int ActiveChainCounter;
		public volatile AgentObservation? LatestObservation;

		public void WakeMonitor()
		{
			if (_wakeSignal.CurrentCount == 0)
			{
				try { _wakeSignal.Release(); } catch (SemaphoreFullException) { } catch (ObjectDisposedException) { }
			}
		}

		public async Task WaitTickOrWakeAsync(int delayMs, CancellationToken ct)
		{
			try
			{
				await _wakeSignal.WaitAsync(delayMs, ct).ConfigureAwait(false);
			}
			catch (ObjectDisposedException)
			{
			}
		}

		public async ValueTask DisposeAsync()
		{
			if (observedClientTransport is not null && rpsSniffer is not null)
				observedClientTransport.DataReceived -= rpsSniffer;
			try { Cts.Cancel(); } catch { }
			if (DummyPumpTask is not null)
			{
				try { await DummyPumpTask.ConfigureAwait(false); } catch { }
			}
			if (PumpTask is not null)
			{
				try { await PumpTask.ConfigureAwait(false); } catch { }
			}

			try { DummySession?.Dispose(); } catch { }
			try { Session.Dispose(); } catch { }
			try { await WindBotService.DisposeAsync().ConfigureAwait(false); } catch { }
			try { await Host.DisposeAsync().ConfigureAwait(false); } catch { }
			try { OcgRuntime.Dispose(); } catch { }
			Cts.Dispose();
			_wakeSignal.Dispose();
		}
	}

	private sealed class PublicDuelStepAddon : AddonBase
	{
		private readonly Action<DuelPublicActionEventArgs> _callback;

		public PublicDuelStepAddon(Game game, Action<DuelPublicActionEventArgs> callback)
			: base(game)
		{
			_callback = callback;
			game.OnPublicDuelEvent += HandlePublicEvent;
		}

		private void HandlePublicEvent(object sender, DuelPublicActionEventArgs e)
		{
			_callback(e);
		}

		public override void Dispose()
		{
			Game.OnPublicDuelEvent -= HandlePublicEvent;
			base.Dispose();
		}
	}

	private sealed class NamedCardToCardRepositoryAdapter(INamedCardRepository inner) : ICardRepository
	{
		private readonly Lazy<Card[]> _all = new(() => inner.GetAllCards().Cast<Card>().ToArray());

		public bool TryGetCard(int id, out Card card)
		{
			if (inner.TryGetCard(id, out NamedCard named))
			{
				card = named;
				return true;
			}
			card = null!;
			return false;
		}

		public IReadOnlyCollection<Card> GetAllCards() => _all.Value;
	}
}
