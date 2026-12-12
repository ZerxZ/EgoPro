using EgoGui.Core;
using EgoPro.Backend.Content;
using EgoPro.Backend.World;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Isolated state container for EgoPro Studio's <b>Unbounded Roguelike Orthogonal Grid-Tile Map Editor</b>
/// (<c>StudioTopModule.WorldMapEditor</c>). Zero 3×3 cap: click any empty grid cell to place a tile,
/// toggle orthogonal doorway corridors, snap-move tiles, roll organic roguelike clusters, and save the project map modules.
/// </summary>
public sealed class StudioWorldMapEditorState
{
	public string SelectedCityId = "city_starlight";
	public string SelectedDistrictId = "dist_starlight_city";
	public string SelectedRoomId = "city_hall";

	/// <summary>0 = 都市正交格子图, 1 = 片区肉鸽格子图 (default), 2 = 房间肉鸽格子图</summary>
	public int GraphLayer = 1;

	/// <summary>0 = 城市属性, 1 = 片区属性, 2 = 房间属性</summary>
	public int InspectorTab = 1;

	/// <summary>0 = 选格/点击空位新建, 1 = 通道连线模式, 2 = 移动地块模式</summary>
	public int EditTool;

	public string LinkSourceNodeId = "";
	public int GridExpandBonus;
	public int RoguelikeSeedCounter = 202611;
	public bool IsDirty;

	// City Inspector Draft
	public string CityName = "";
	public string CitySubtitle = "";
	public string CityRegion = "";
	public string CityAccent = "#38E1FF";
	public int CityTravelMinutes = 30;
	public string CityDesc = "";
	public int CityGridX = 1;
	public int CityGridY = 1;

	// District Inspector Draft
	public string DistName = "";
	public string DistSubtitle = "";
	public string DistAccent = "#38BDF8";
	public string DistBgKey = "dist_starlight_city";
	public int DistGridX = 2;
	public int DistGridY = 1;

	// Room Inspector Draft
	public string RoomName = "";
	public string RoomDesc = "";
	public string RoomMarker = "D";
	public bool RoomCanSleep;
	public bool RoomHasShop;
	public bool RoomIsTransit;
	public int RoomGridX = 1;
	public int RoomGridY = 1;

	// Exact ui.GetLastRect(...) Native LineEdit slots (cleared every frame)
	public EgoRect CityNameRect;
	public EgoRect CitySubtitleRect;
	public EgoRect CityRegionRect;
	public EgoRect CityDescRect;
	public EgoRect DistNameRect;
	public EgoRect DistSubtitleRect;
	public EgoRect RoomNameRect;
	public EgoRect RoomDescRect;

	public readonly EgoClampedScrollState LeftListScroll = new();

	public void ClearInputRects()
	{
		CityNameRect = CitySubtitleRect = CityRegionRect = CityDescRect = default;
		DistNameRect = DistSubtitleRect = RoomNameRect = RoomDescRect = default;
	}

	public void SyncDraftsFromCatalog(OpenWorldCatalog catalog)
	{
		IReadOnlyList<EraCityDef> cities = catalog.GetCities();
		EraCityDef? city = catalog.FindCity(SelectedCityId) ?? cities.FirstOrDefault();
		if (city is not null)
		{
			SelectedCityId = city.CityId;
			CityName = city.Name;
			CitySubtitle = city.Subtitle;
			CityRegion = city.RegionTag;
			CityAccent = city.AccentHex;
			CityTravelMinutes = city.TravelMinutes;
			CityDesc = city.Description;
			CityGridX = city.GridX;
			CityGridY = city.GridY;
		}

		IReadOnlyList<EraDistrictDef> dists = catalog.GetDistrictsInCity(SelectedCityId);
		EraDistrictDef? dist = catalog.FindDistrict(SelectedDistrictId);
		if (dist is null || !string.Equals(dist.CityId, SelectedCityId, StringComparison.OrdinalIgnoreCase))
			dist = dists.FirstOrDefault();

		if (dist is not null)
		{
			SelectedDistrictId = dist.DistrictId;
			DistName = dist.Name;
			DistSubtitle = dist.Subtitle;
			DistAccent = dist.AccentHex;
			DistBgKey = string.IsNullOrWhiteSpace(dist.BackgroundKey) ? "dist_starlight_city" : dist.BackgroundKey;
			DistGridX = dist.GridX;
			DistGridY = dist.GridY;
		}
		else
		{
			SelectedDistrictId = "";
		}

		IReadOnlyList<EraRoomDef> rooms = string.IsNullOrEmpty(SelectedDistrictId)
			? []
			: catalog.GetRoomsInDistrict(SelectedDistrictId);
		EraRoomDef? room = catalog.FindRoom(SelectedRoomId);
		if (room is null || !string.Equals(room.DistrictId, SelectedDistrictId, StringComparison.OrdinalIgnoreCase))
			room = rooms.FirstOrDefault();

		if (room is not null)
		{
			SelectedRoomId = room.RoomId;
			RoomName = room.Name;
			RoomDesc = room.Description;
			RoomMarker = string.IsNullOrWhiteSpace(room.MarkerGlyph) ? "." : room.MarkerGlyph;
			RoomCanSleep = room.CanSleep;
			RoomHasShop = room.HasShop;
			RoomIsTransit = room.IsTransitHub;
			RoomGridX = room.GridX;
			RoomGridY = room.GridY;
		}
		else
		{
			SelectedRoomId = "";
		}
	}
}
