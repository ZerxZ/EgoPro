using EgoPro.Backend.Duel.Modern;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;
using YGOProSharp.Server;
using YGOProSharp.Server.Addons;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	private ServerOptions CreateRoomOptions(string sessionId, StartDuelRequest request,
		bool isTag, bool isMatch, bool isSolitaire, int startLp, int startHand)
	{
		var originalScripts = OriginalStarlightPack.CreateScriptProvider(_eraContent, _workspace);
		// 直接复用内存已加载的 _baseAndOriginalCards，禁止 YGOProSharpServer.CreateHost 再次重复扫描 cards.cdb
		return new ServerOptions
		{
			RootPath = _mount.MountedRoot ?? _mount.TempWorkingRoot,
			DatabaseFile = "__egopro_preloaded_in_memory__.cdb",
			BanlistFile = _mount.BanlistPaths.FirstOrDefault() ?? "lflist.conf",
			EnableNetworkListener = false,
			AutoLoadExpansions = false,
			ExtraDatabases = [],
			ExtraScriptDirectories = _mount.ScriptDirectories,
			ExtraScriptArchives = _mount.ScriptArchives,
			ExtraBanlistFiles = _mount.BanlistPaths,
			AdditionalCardRepositories = [_baseAndOriginalCards],
			AdditionalScriptProviders = [originalScripts],
			AddonFactories = [
				game => new PublicDuelStepAddon(game, e => HandleServerPublicDuelEvent(sessionId, e, isTag)),
				game => new ModernRoomEvents(game)
			],
			ClientVersion = ProtocolClientVersion,
			Game = new GameOptions
			{
				Mode = isTag ? 2 : (isMatch ? 1 : 0),
				Region = 3, // OCG + TCG + Custom/DIY
				MasterRule = 5,
				StartLp = startLp,
				StartHand = startHand,
				DrawCount = 1,
				NoShuffleDeck = request.NoShuffleDeck,
				GameTimer = isSolitaire ? 0 : Math.Clamp(request.TurnTimerSeconds >= 0 ? request.TurnTimerSeconds : _turnTimerSeconds, 0, 3600),
				NoCheckDeck = true, // 允许自由体验所有外部/DIY/预组卡组而不因禁限表拒入
			},
		};
	}
}
