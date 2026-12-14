#if DEBUG
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

public partial class MainLobbyEgoUiHost
{
	// 只读取此帧大厅使用的存档快照。测试不触发重新查询，才能发现切场后资料没有刷新的问题。
	public Godot.Collections.Dictionary get_lobby_profile_for_test()
	{
		var slot = _state.WorldSaveCatalog?.CurrentSlot;
		return new()
		{
			["screen"] = _state.CurrentScreen.ToString(),
			["story_challenges"] = _storyChallenges,
			["character"] = slot?.CharacterId ?? "",
			["player_name"] = slot?.PlayerName ?? "",
			["gender"] = slot?.PlayerGender.ToKey() ?? "",
			["portrait"] = slot?.PlayerPortraitId ?? "",
			["day"] = slot?.Day ?? 0,
			["coins"] = slot?.DpCoins ?? 0,
			["auto"] = slot?.IsAutoSlot ?? false,
			["selected_character"] = _state.SelectedSaveCharacterId,
			["selected_auto"] = _state.LoadSaveAreaTab == 1
		};
	}
}
#endif
