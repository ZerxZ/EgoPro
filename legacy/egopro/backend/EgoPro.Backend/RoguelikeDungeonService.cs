using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

/// <summary>
/// Pure C# 14 / .NET 10 Roguelike Branching Dungeon Duel Tower (15-floor × 6-column planar non-crossing DAG,
/// EraScript <c>data/dungeon/</c> data-driven relics/mysteries/opponents, synchronized Treasure &amp; Pre-Boss Rest floors,
/// and mid-run Dungeon Card Merchant; zero Godot dependencies, zero copyrighted content).
/// </summary>
public sealed partial class RoguelikeDungeonService : IEraDungeonScriptHost
{
	public const int TotalFloors = 15;
	public const int ColumnsPerFloor = 6;
	public const int TreasureFloorIndex = 7; // 8th floor: synchronized treasure chest row
	public const int PreBossRestFloorIndex = 13; // 14th floor: pre-Boss campfire row
	public const int MinRunMainDeckSize = 15;

	private static readonly JsonSerializerOptions s_jsonOptions = new()
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		Converters = { new JsonStringEnumConverter() },
	};

	private readonly object _sync = new();
	private readonly string _saveFilePath;
	private readonly INamedCardRepository _namedCards;
	private readonly PlayerCardShopService _cardShop;
	private readonly EraGameplayRulesEngine _rulesEngine;
	private List<DungeonRelicDef> _relics = [];
	private List<DungeonMysteryDef> _mysteries = [];
	private List<EraDungeonEnemyDef> _enemies = [];
	private RoguelikeDungeonSaveData _save = new();
	private EraGameContentSnapshot _content;
	private string _lastStatusMessage = "";
	private string _scriptOutcomeMessage = "";
	private string _scriptOutcomeKey = "";
	private string _scriptOutcomeItem = "";

	public RoguelikeDungeonService(
		string saveFilePath,
		INamedCardRepository namedCards,
		PlayerCardShopService cardShop,
		EraGameContentSnapshot? initialContent = null,
		IReadOnlyList<string>? initialScripts = null)
	{
		_saveFilePath = saveFilePath;
		_namedCards = namedCards;
		_cardShop = cardShop;
		_rulesEngine = new EraGameplayRulesEngine(dungeonHost: this, initialScriptPaths: initialScripts);
		_content = initialContent ?? EraGameContentRegistry.GetOrLoadDefault();
		ReloadFromContent(_content);
		_lastStatusMessage = _content.UiText("dungeon.run.welcome");
		LoadStateSafe();
	}

	public EraGameplayRulesEngine RulesEngine => _rulesEngine;

	public (bool Success, int LoadedCount, string Error) ReloadScripts(IReadOnlyList<string> scriptPaths) =>
		_rulesEngine.ReloadScripts(scriptPaths);

	public RoguelikeDungeonSaveData ExportSaveDataCopy()
	{
		lock (_sync)
		{
			string json = JsonSerializer.Serialize(_save, s_jsonOptions);
			return JsonSerializer.Deserialize<RoguelikeDungeonSaveData>(json, s_jsonOptions) ?? new RoguelikeDungeonSaveData();
		}
	}

	public void ImportSaveData(RoguelikeDungeonSaveData data)
	{
		ArgumentNullException.ThrowIfNull(data);
		lock (_sync)
		{
			string json = JsonSerializer.Serialize(data, s_jsonOptions);
			_save = JsonSerializer.Deserialize<RoguelikeDungeonSaveData>(json, s_jsonOptions) ?? new RoguelikeDungeonSaveData();
			EnsureNodeCoordinatesHydrated(_save.ActiveRun);
			_lastStatusMessage = _save.ActiveRun is { IsActive: true }
				? _content.FormatText("dungeon.run.restore", ("floor", Math.Max(1, _save.ActiveRun.CurrentFloor + 1)), ("lp", _save.ActiveRun.CurrentLp))
				: _content.UiText("dungeon.run.synced");
			ReconcilePendingEvent();
			SaveStateSafe();
		}
	}

	public void ResetForNewGame()
	{
		lock (_sync)
		{
			_save = new RoguelikeDungeonSaveData();
			_lastStatusMessage = _content.UiText("dungeon.run.welcome");
			SaveStateSafe();
		}
	}

	public DungeonRunSnapshot GetSnapshot()
	{
		lock (_sync)
		{
			return BuildSnapshotInternal();
		}
	}

	public DungeonActionOutcome StartNewRun(string sourceDeckId, YdkDeckData sourceDeck, int? explicitSeed = null)
	{
		ArgumentNullException.ThrowIfNull(sourceDeck);
		lock (_sync)
		{
			int seed = explicitSeed ?? Random.Shared.Next(100000, 9999999);
			var rng = new Random(seed);
			List<DungeonNodeState> nodes = GenerateBranchingMap(rng);

			List<int> mainCopy = sourceDeck.Main.Count > 0 ? [.. sourceDeck.Main] : BuildFallbackRunDeck();
			if (mainCopy.Count == 0)
				return new DungeonActionOutcome(false, _content.UiText("dungeon.deck.empty"), BuildSnapshotInternal());
			string deckName = string.IsNullOrWhiteSpace(sourceDeck.Name) ? _content.UiText("dungeon.run.deck") : sourceDeck.Name;
			int initialLp = DungeonValue("dungeon_initial_lp", 8000, 1000, 32000);
			List<int> extraCopy = [.. sourceDeck.Extra];
			List<int> sideCopy = [.. sourceDeck.Side];
			long nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

			var run = new RoguelikeDungeonRun
			{
				RunId = $"tower_{seed}_{nowUnix}",
				Seed = seed,
				StartedAtUnixSeconds = nowUnix,
				IsActive = true,
				IsCompleted = false,
				IsFailed = false,
				CurrentFloor = -1,
				CurrentNodeId = "",
				ActiveDuelNodeId = "",
				CurrentLp = initialLp,
				MaxLp = initialLp,
				StartHandBonus = 0,
				EarnedDp = 0,
				BattlesWon = 0,
				PurgesUsed = 0,
				SourceDeckId = string.IsNullOrWhiteSpace(sourceDeckId) ? "builtin:ego_resonance" : sourceDeckId,
				SourceDeckName = deckName,
				RunMainDeck = mainCopy,
				RunExtraDeck = extraCopy,
				RunSideDeck = sideCopy,
				RelicIds = [],
				Nodes = nodes,
				RunLog = [_content.FormatText("dungeon.run.begin", ("count", _save.TotalRunsStarted + 1), ("seed", FormatSeedCode(seed)), ("deck", deckName), ("size", mainCopy.Count))],
			};

			_save.TotalRunsStarted++;
			_save.ActiveRun = run;
			_lastStatusMessage = _content.UiText("dungeon.run.ready");
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	public DungeonActionOutcome AbandonActiveRun()
	{
		lock (_sync)
		{
			if (_save.ActiveRun is not { IsActive: true, IsFailed: false, IsCompleted: false } run)
				return new DungeonActionOutcome(false, _content.UiText("dungeon.duel.absent"), BuildSnapshotInternal());

			run.IsActive = false;
			run.IsFailed = true;
			run.ActiveDuelNodeId = "";
			ClearPendingEvent(run);
			_lastStatusMessage = _content.UiText("dungeon.run.abandoned");
			SaveStateSafe();
			return new DungeonActionOutcome(true, _lastStatusMessage, BuildSnapshotInternal());
		}
	}

	private static void AppendRunLog(RoguelikeDungeonRun run, string entry)
	{
		run.RunLog.Insert(0, entry);
		if (run.RunLog.Count > 20)
			run.RunLog.RemoveAt(run.RunLog.Count - 1);
	}

	private void LoadStateSafe()
	{
		try
		{
			if (!File.Exists(_saveFilePath))
				return;
			string json = File.ReadAllText(_saveFilePath);
			RoguelikeDungeonSaveData? loaded = JsonSerializer.Deserialize<RoguelikeDungeonSaveData>(json, s_jsonOptions);
			if (loaded is not null)
			{
				_save = loaded;
				EnsureNodeCoordinatesHydrated(_save.ActiveRun);
				if (ReconcilePendingEvent())
					SaveStateSafe();
			}
		}
		catch
		{
			_save = new RoguelikeDungeonSaveData();
		}
	}

	private void SaveStateSafe()
	{
		try
		{
			string? dir = Path.GetDirectoryName(_saveFilePath);
			if (!string.IsNullOrEmpty(dir))
				Directory.CreateDirectory(dir);
			File.WriteAllText(_saveFilePath, JsonSerializer.Serialize(_save, s_jsonOptions));
		}
		catch
		{
		}
	}
}
