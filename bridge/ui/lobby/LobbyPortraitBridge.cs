using Godot;
using GDict = Godot.Collections.Dictionary;
using GArray = Godot.Collections.Array<Godot.Collections.Dictionary>;

namespace EgoPro.GodotBridge.UI;

public partial class MainLobbyEgoUiHost
{
	[Signal] public delegate void PortraitPickerRequestedEventHandler(string target);
	private readonly Dictionary<string, string> _lobbyArtPaths = new(StringComparer.OrdinalIgnoreCase);

	private void RefreshLobbyCast()
	{
		if (_bridge?.Workspace is not { } workspace) return;
		var catalog = new Dictionary<string, List<ExplorationEgoUiHost.OutfitVariantEntry>>(StringComparer.OrdinalIgnoreCase);
		ExplorationEgoUiHost.IndexBuiltInResNpcPortraits(catalog);
		ExplorationEgoUiHost.IndexCustomPortraitFolders(catalog, System.IO.Path.Combine(workspace.GameRoot, "assets", "portraits", "npc"));
		foreach (string mod in workspace.EnumerateOrderedEnabledModDirectories())
			ExplorationEgoUiHost.IndexCustomPortraitFolders(catalog, System.IO.Path.Combine(mod, "portraits"));
		ExplorationEgoUiHost.IndexCustomPortraitFolders(catalog, System.IO.Path.Combine(workspace.GameRoot, "portraits"));
		foreach (string key in _lobbyArtPaths.Keys) _staticArtCache.Remove(key);
		_lobbyArtPaths.Clear();
		foreach (var pair in catalog.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
			if (pair.Value.FirstOrDefault(v => v.IsSafeEveryday) is { } art)
				_lobbyArtPaths["npc:" + pair.Key] = art.FilePath;
		_state.LobbyPortraits = (_bridge.UserSettings.LobbyPortraits ?? []).Where(id => id is not null && _lobbyArtPaths.ContainsKey(id))
			.Distinct(StringComparer.OrdinalIgnoreCase).Take(3).ToArray();
		if (_state.LobbyPortraits.Length == 0)
			_state.LobbyPortraits = OrderedLobbyKeys().Take(1).ToArray();
		_state.CanChoosePortraits = _lobbyArtPaths.Count > 0;
	}

	private IEnumerable<string> OrderedLobbyKeys() => MainLobbyViews.Portraits.Where(_lobbyArtPaths.ContainsKey)
		.Concat(_lobbyArtPaths.Keys).Distinct(StringComparer.OrdinalIgnoreCase);

	public GDict portrait_options(string target)
	{
		var list = new GArray();
		var names = _bridge?.Service?.RpgWorld.OpenWorld.GetCharacters();
		foreach (var key in OrderedLobbyKeys())
		{
			string id = key[4..];
			string? name = names?.FirstOrDefault(n => n.Id.Equals(id, StringComparison.OrdinalIgnoreCase))?.Name;
			if (string.IsNullOrWhiteSpace(name)) name = MainLobbyViews.PortraitLabel(key);
			list.Add(new GDict { ["id"] = key, ["label"] = string.IsNullOrWhiteSpace(name) ? id : name });
		}
		return new GDict { ["safe"] = SafeAreaInsets, ["scale"] = UiFontScale, ["colors"] = ExplorationEgoUiHost.StageColors(),
			["options"] = list, ["chosen"] = _state.LobbyPortraits, ["limit"] = 3, ["title"] = ViewText.Get("ui.lobby.lobby_portrait_bridge.portrait_options") };
	}

	public Texture2D? portrait_preview(string target, string key, int maxSize) =>
		_lobbyArtPaths.TryGetValue(key, out string? path) ? ExplorationEgoUiHost.ReadPortraitPreview(path, maxSize) : null;

	public bool portrait_apply(string target, string[] ids)
	{
		if (_bridge is null || ids.Length is < 1 or > 3 || ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() != ids.Length ||
			ids.Any(id => !_lobbyArtPaths.ContainsKey(id) || ResolveLobbyStaticArt(id).TextureId == 0)) return false;
		_state.LobbyPortraits = ids;
		_bridge.SaveLobbyPortraits(ids);
		return true;
	}

	public void end_portrait_picker()
	{
		ClearPendingPointerInput();
		QueueRedraw();
	}
}
