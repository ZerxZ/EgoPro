using WindBot;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Server;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	// 连接完成后将资源一次性交给 ActiveDuelInstance。任一步骤失败都按相反顺序释放。
	private async Task<ActiveDuelInstance> OpenDuelAsync(DuelStartPlan plan, CancellationToken runCt)
	{
		var request = plan.Request;
		var lineup = plan.Lineup;
		var playerYdk = plan.PlayerDeck;
		var clients = new JoiningClients(plan);
		IOcgRuntime? ocgRuntime = null;
		YGOProSharpServerHost? host = null;
		WindBotService? windBotService = null;
		try
		{
			ocgRuntime = CreateOcgRuntime(plan.Engine, request.NoShuffleDeck, _baseAndOriginalCards);
			host = YGOProSharpServer.CreateHost(plan.Options, ocgRuntime);
			runCt.ThrowIfCancellationRequested();
			host.StartBackgroundLoop(tickDelayMilliseconds: 2, embedded: true);

			windBotService = new WindBotService(new WindBotRuntimeOptions
			{
				CardRepository = _namedCards,
				Locale = _mount.Locale,
				ChatIntervalMilliseconds = 600,
				DuelStartChatDelayMilliseconds = 400,
			});

			// 席位名只属于本局。观战时首个席位是 AI，不能将其身份写入玩家或角色档案。
			string resolvedPlayerName = string.IsNullOrWhiteSpace(request.PlayerName)
				? (request.AiVsAiSpectate ? $"{EraGenderRules.DefaultPlayerName} (AI托管)" : _playerProfile.Name)
				: request.PlayerName.Trim();
			if (request.AiVsAiSpectate)
				_cutinEngine.SetPlayerProfile(_playerProfile.Name, _playerProfile.Gender);
			else
				_cutinEngine.SetPlayerProfile(resolvedPlayerName, request.PlayerGender);

			await ConnectClientsAsync(plan, host, windBotService, resolvedPlayerName, clients, runCt)
				.ConfigureAwait(false);
			runCt.ThrowIfCancellationRequested();
			_interactiveVnEnabled = request.EnableInteractiveVn && !request.AiVsAiSpectate;
			_talkCount = 0;
			_duelBridge.ResetDuelContext();
			return new ActiveDuelInstance(
				ocgRuntime,
				host,
				windBotService,
				clients.Session!,
				clients.DummySession,
				request.SolitaireHandTest,
				request.SolitaireGoFirst,
				plan.IsMatch,
				playerYdk,
				request.ChainMode,
				request.AiVsAiSpectate ? [] : playerYdk.Main.ToArray(),
				request.AiVsAiSpectate ? [] : playerYdk.Extra.ToArray(),
				clients.Transport,
				clients.Player,
				clients.Sniffer,
				clients.Rps,
				clients.ChainTiming,
				clients.Packets,
				plan.IsTag,
				plan.StartLp,
				lineup.Partner.Name,
				lineup.Opponent.Name,
				lineup.Opponent2.Name)
			{
				Progress = clients.Progress,
				IsSpectator = request.AiVsAiSpectate,
				SeatZeroName = resolvedPlayerName,
				SeatZeroGender = request.PlayerGender,
			};
		}
		catch
		{
			clients.Dispose();
			if (windBotService is not null)
			{
				try { await windBotService.DisposeAsync().ConfigureAwait(false); } catch { }
			}
			if (host is not null)
			{
				try { await host.DisposeAsync().ConfigureAwait(false); } catch { }
			}
			try { ocgRuntime?.Dispose(); } catch { }
			throw;
		}
	}
}
