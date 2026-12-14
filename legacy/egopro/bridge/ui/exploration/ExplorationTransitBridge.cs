using EgoPro.Backend;
using Godot;
using EgoPro.Backend.AlterSphere;
using GDict = Godot.Collections.Dictionary;
using GArray = Godot.Collections.Array<Godot.Collections.Dictionary>;

namespace EgoPro.GodotBridge.UI;

public partial class ExplorationEgoUiHost
{
	[Signal] public delegate void TransitViewChangedEventHandler(GDict view);

	private ExplorationUiSnapshot? _mapSnapshot;
	private int _mapThemeRevision;
	private int _siteRevision;
	private string _mapNotice = "";
	private Vector4 _mapSafe;
	private float _mapScale;
	private string _mapPreview = "";
	private bool _mapAtlas;

	private Variant MapArt(string id, string fallback)
	{
		string key = MainLobbyViews.Entry("map_" + id)?.Art ?? fallback;
		if (string.IsNullOrEmpty(key)) return default;
		var (texture, _) = ResolveSceneBackgroundTextureId(key, id);
		return TryGetRegisteredTexture(texture, out var image) && image is not null ? Variant.From(image) : default;
	}

	private Variant MapFace(TargetNpcSnapshot? npc) =>
		npc is not null && TryGetRegisteredTexture(ResolvePortraitTextureId(npc), out var face) && face is not null
			? Variant.From(face) : default;

	public Variant housing_preview(string key) => MapArt("interior_" + key, key);

	public GDict circuit_context() => new()
	{
		["safe"] = SafeAreaInsets, ["scale"] = UiFontScale, ["colors"] = StageColors(),
		["icons"] = new GDict { ["back"] = StageIcon(CyberIcon.ArrowLeft), ["log"] = StageIcon(CyberIcon.BookOpen) }
	};

	public GDict market_context()
	{
		var people = new GArray();
		if (_bridge?.Service?.RpgWorld.GetExplorationSnapshot() is { } snap)
			foreach (var npc in snap.AllRosterNpcs ?? snap.PresentNpcs)
				if (npc.IsUnlocked)
					people.Add(new GDict
					{
						["id"] = npc.Id, ["name"] = npc.ShortName, ["deck"] = npc.PreferredDeckName,
						["staff"] = npc.AssignedToShop, ["favor"] = npc.Favorability,
						["face"] = MapFace(npc), ["room"] = npc.RoomName
					});
		return new GDict
		{
			["people"] = people, ["safe"] = SafeAreaInsets, ["scale"] = UiFontScale,
			["colors"] = StageColors(), ["image"] = MapArt("home", "dist_home_shop"),
			["icons"] = new GDict
			{
				["counter"] = StageIcon(CyberIcon.Store), ["supply"] = StageIcon(CyberIcon.Tag),
				["stock"] = StageIcon(CyberIcon.Package), ["team"] = StageIcon(CyberIcon.Users),
				["card"] = StageIcon(CyberIcon.Copy), ["deck"] = StageIcon(CyberIcon.Layers),
				["pack"] = StageIcon(CyberIcon.Package), ["client"] = StageIcon(CyberIcon.UserRound),
				["back"] = StageIcon(CyberIcon.ArrowLeft)
			}
		};
	}

	private void SyncTransitView()
	{
		if (!_state.TransitOverlayOpen || _state.Snapshot is not { } snap)
		{
			if (_mapSnapshot is null) return;
			_mapSnapshot = null;
			_mapNotice = "";
			EmitSignal(SignalName.TransitViewChanged, new GDict());
			return;
		}
		if (_mapSnapshot is null && _bridge is not null) _state.AlterSphereSnapshot = _bridge.GetAlterSphereSnapshot();
		var sphere = _state.AlterSphereSnapshot;
		if (_siteRevision == (sphere?.Revision ?? -1) && _mapSnapshot?.Revision == snap.Revision && _mapThemeRevision == EgoProThemes.Revision
			&& _mapPreview == _state.ViewedOverworldCityId && _mapAtlas == _state.OverworldWorldAtlasMode
			&& _mapSafe == SafeAreaInsets && _mapScale == UiFontScale) return;

		if (_mapSnapshot is null) ClearPendingPointerInput();
		_mapSnapshot = snap;
		_siteRevision = sphere?.Revision ?? -1;
		_mapThemeRevision = EgoProThemes.Revision;
		_mapSafe = SafeAreaInsets;
		_mapScale = UiFontScale;
		_mapPreview = _state.ViewedOverworldCityId;
		_mapAtlas = _state.OverworldWorldAtlasMode;

		var cities = new GArray();
		foreach (var city in snap.Cities ?? [])
			cities.Add(new GDict
			{
				["id"] = city.CityId, ["name"] = city.Name, ["detail"] = city.Subtitle, ["color"] = city.AccentHex,
				["x"] = city.GridX, ["y"] = city.GridY, ["links"] = city.ConnectedCityIds?.ToArray() ?? [],
				["minutes"] = city.TravelMinutes, ["events"] = city.IncidentCount, ["people"] = city.NpcCount
			});
		var districts = new GArray();
		foreach (var d in snap.AllCityTransitDistricts is { Count: > 0 } all ? all : snap.TransitDistricts)
			districts.Add(new GDict
			{
				["image"] = MapArt(d.DistrictId, d.DistrictId), ["city"] = d.CityId, ["id"] = d.DistrictId, ["name"] = d.Name, ["detail"] = d.Subtitle, ["color"] = d.AccentHex,
				["x"] = d.GridX, ["y"] = d.GridY, ["links"] = d.ConnectedDistrictIds.ToArray(),
				["minutes"] = d.TransitMinutes, ["events"] = d.IncidentCount, ["people"] = d.NpcCount,
				["hops"] = d.AStarHops, ["visited"] = d.VisitedRooms, ["total"] = d.TotalRooms, ["biome"] = d.BiomeTag
			});
		var roster = new GArray();
		foreach (var npc in snap.AllRosterNpcs is { Count: > 0 } npcs ? npcs : snap.PresentNpcs)
			if (npc.IsUnlocked && !string.IsNullOrEmpty(npc.RoomId))
				roster.Add(new GDict { ["id"] = npc.Id, ["name"] = npc.ShortName, ["district"] = npc.DistrictId, ["room"] = npc.RoomName, ["room_id"] = npc.RoomId, ["district_name"] = npc.DistrictName, ["city"] = npc.CityId, ["face"] = MapFace(npc) });

		var rooms = new GArray();
		foreach (var cell in snap.MinimapCells.Where(c => c.Exists))
			rooms.Add(new GDict
			{
				["image"] = cell.IsRevealed || cell.IsCurrent ? MapArt(cell.RoomId, snap.DistrictId) : default,
				["id"] = cell.RoomId, ["name"] = cell.IsRevealed || cell.IsCurrent ? cell.RoomName : ViewText.Get("ui.exploration.exploration_transit_bridge.sync_transit_view"),
				["detail"] = cell.IsCurrent ? snap.RoomDescription : cell.IsVisited ? ViewText.Get("ui.exploration.exploration_transit_bridge.sync_transit_view.2") : ViewText.Get("ui.exploration.exploration_transit_bridge.sync_transit_view.3"),
				["x"] = cell.GridX, ["y"] = cell.GridY, ["links"] = cell.ConnectedRoomIds?.ToArray() ?? [],
				["caption"] = cell.IsCurrent ? ViewText.Get("ui.exploration.exploration_transit_bridge.sync_transit_view.4") : cell.IsVisited ? ViewText.Get("ui.exploration.exploration_transit_bridge.sync_transit_view.2") : ViewText.Get("ui.exploration.exploration_transit_bridge.sync_transit_view.5"),
				["events"] = cell.HasIncident ? 1 : 0, ["people"] = cell.NpcCount
			});
		var sites = new GArray();
		var hand = new GArray();
		var world = _bridge?.Service?.RpgWorld;
		var prices = _bridge?.Service?.AlterSphere.GetMapPrices() ?? default;
		string residence = world?.ResidenceRoomId ?? "";
		var loadedRooms = world?.GetLoadedRooms();
		RpgRoomDef? home = loadedRooms?.FirstOrDefault(r => r.Id == residence) ?? loadedRooms?.FirstOrDefault(r => r.CanSleepHere);
		if (sphere is not null)
		{
			foreach (var tile in sphere.HandCards)
				hand.Add(new GDict { ["id"] = tile.InstanceId, ["name"] = tile.Name, ["dp"] = tile.BaseDpYield, ["detail"] = tile.Description, ["pin"] = tile.IsPinned });
			foreach (var n in Neighborhood.Build(sphere))
			{
				var cell = n.Site;
				var guests = new GArray();
				if (cell is not null)
					foreach (var p in cell.AttractedCharacters)
						guests.Add(new GDict { ["id"] = p.CharacterId, ["name"] = p.DisplayName,
							["face"] = MapFace((snap.AllRosterNpcs ?? snap.PresentNpcs).FirstOrDefault(npc => npc.Id == p.CharacterId)) });
				sites.Add(new GDict
				{
					["image"] = cell is null ? MapArt(home?.Id ?? "home", home?.DistrictId ?? snap.DistrictId)
						: cell.HasTile ? MapArt(cell.TileDefId, MainLobbyViews.Entry("map_" + cell.FacilityKind)?.Art ?? snap.DistrictId) : default,
					["id"] = n.Id, ["x"] = n.X, ["y"] = n.Y, ["links"] = n.Links,
					["name"] = cell is null ? ViewText.Get("ui.exploration.exploration_transit_bridge.sync_transit_view.6") : cell.HasTile ? cell.TileName : ViewText.Get("ui.exploration.exploration_transit_bridge.sync_transit_view.7"),
					["caption"] = cell is null ? ViewText.Get("ui.exploration.exploration_transit_bridge.sync_transit_view.8") : !cell.HasTile ? ViewText.Get("ui.exploration.exploration_transit_bridge.sync_transit_view.9") : $"Lv.{cell.Level} · {cell.ProjectedDpYield} DP",
					["detail"] = cell is null ? ViewText.Format("ui.exploration.exploration_transit_bridge.sync_transit_view.10", ("total_prosperity", sphere.TotalProsperity), ("total_projected_dp_yield", sphere.TotalProjectedDpYield)) :
						cell.HasTile ? ViewText.Format("ui.exploration.exploration_transit_bridge.sync_transit_view.11", ("tile_subtitle", cell.TileSubtitle), ("effective_hazard_level", cell.EffectiveHazardLevel), ("pending_yield_dp", cell.PendingYieldDp)) : ViewText.Get("ui.exploration.exploration_transit_bridge.sync_transit_view.12"),
					["built"] = cell?.HasTile == true, ["locked"] = cell?.IsLocked == true, ["reachable"] = n.Reachable,
					["tx"] = cell?.X ?? -1, ["ty"] = cell?.Y ?? -1, ["visitors"] = guests, ["events"] = 0
				});
			}
		}
		EmitSignal(SignalName.TransitViewChanged, new GDict
		{
			["housing"] = residence.Length > 0, ["sites"] = sites, ["hand"] = hand, ["rooms"] = rooms, ["room"] = snap.RoomId, ["home"] = home?.Id ?? "",
			["notice"] = _mapNotice, ["pending"] = sphere?.TotalPendingDpYield ?? 0, ["mode"] = sphere?.ManagementModeLabel ?? "",
			["reforge_cost"] = prices.ReforgeCost, ["gift_cost"] = prices.GiftCost, ["repay_amount"] = prices.Repayment,
			["debt"] = sphere?.DebtLedger?.RemainingDebtDp ?? 0L,
			["cities"] = cities, ["districts"] = districts, ["roster"] = roster,
			["city"] = snap.CurrentCityId, ["district"] = snap.DistrictId, ["location"] = snap.RoomName,
			["preview"] = _state.ViewedOverworldCityId, ["atlas"] = _state.OverworldWorldAtlasMode,
			["safe"] = _mapSafe, ["scale"] = _mapScale, ["colors"] = StageColors()
		});
	}

	public void site_action(string action, int x, int y, string key = "", int fromX = -1, int fromY = -1)
	{
		if (!_state.TransitOverlayOpen || _bridge is null) return;
		var sky = _bridge.GetAlterSphereSnapshot();
		var node = Neighborhood.Build(sky).FirstOrDefault(n => n.Site is { } tile && tile.X == x && tile.Y == y);
		if (action is "place" or "explore" or "duel" && node?.Reachable != true)
		{
			_mapNotice = ViewText.Get("ui.exploration.exploration_transit_bridge.site_action");
			_mapThemeRevision = -1;
			return;
		}
		if (action is "duel" or "bill")
		{
			_state.TransitOverlayOpen = false;
			var callbacks = BuildAlterSphereCallbacks();
			if (action == "duel") callbacks.LaunchTileDuel(x, y, "");
			else callbacks.OpenMonthlyCollectionEvent?.Invoke();
			return;
		}
		AlterSphereActionOutcome? result = action switch
		{
			"place" => _bridge.AlterSpherePlaceFromHand(key, x, y),
			"move" => _bridge.AlterSphereMoveOrSwap(fromX, fromY, x, y),
			"explore" => _bridge.AlterSphereExploreTileNode(x, y, ""),
			"collect" => _bridge.AlterSphereCollectAllPendingYields(),
			"retrieve" => _bridge.AlterSphereRetrieveToStash(x, y, key == "confirm"),
			"lock" => _bridge.AlterSphereSetTileLock(x, y, key == "lock"),
			"merge" => _bridge.AlterSphereTryDimensionalMerge(x, y),
			"cycle" => _bridge.AlterSphereAdvanceCycle(),
			"swap" => _bridge.AlterSphereHandDestructionMulligan(),
			"pin" or "unpin" => _bridge.AlterSphereSetHandCardPinned(key, action == "pin"),
			"reforge" => _bridge.AlterSphereLowCostReforgeTile(key),
			"rescue" => _bridge.AlterSphereClaimEmergencySupplyRescue(),
			"repay" => _bridge.AlterSphereRepayDebtFromWallet(_bridge.Service!.AlterSphere.GetMapPrices().Repayment),
			"mode" => _bridge.AlterSphereSetManagementMode((AlterSphereManagementMode)(((int)sky.ManagementMode + 1) % 3)),
			"visit" => _bridge.AlterSphereInteractWithCharacter(x, y, key, AlterSphereGalActionKind.Talk),
			"work" => _bridge.AlterSphereCompleteBondCommission(x, y, key),
			"duty" => _bridge.AlterSphereInteractWithCharacter(x, y, key, AlterSphereGalActionKind.JointDuty),
			"team" => _bridge.AlterSphereInteractWithCharacter(x, y, key, AlterSphereGalActionKind.TeamUp),
			"present" => _bridge.AlterSphereInteractWithCharacter(x, y, key, AlterSphereGalActionKind.Gift),
			_ => null
		};
		if (result is null) return;
		_state.AlterSphereSnapshot = result.Snapshot;
		_mapNotice = result.RequiresConfirmation ? result.ConfirmationPrompt : result.Message;
		_mapThemeRevision = -1;
		EmitSfx(result.Success ? "button" : "cancel");
		MarkDirty();
	}

	public void transit_action(string action, string id = "")
	{
		if (!_state.TransitOverlayOpen || _state.Snapshot is not { } snap) return;
		if (action == "reroll")
		{
			OnRerollOverworld();
			_mapThemeRevision = -1;
			return;
		}
		_state.TransitOverlayOpen = false;
		ClearPendingPointerInput();
		MarkDirty();
		switch (action)
		{
			case "district": OnTravelToDistrict(id); break;
			case "city": OnTravelToCity(id); break;
			case "room": OnMoveToRoom(id); break;
			case "dungeon": OnOpenDungeonTower(); break;
			case "person":
				var npc = (snap.AllRosterNpcs ?? snap.PresentNpcs).FirstOrDefault(n => n.IsUnlocked && n.Id == id);
				if (npc is not null) OnMoveToRoomAndFocus(npc.RoomId, id);
				break;
		}
	}
}
