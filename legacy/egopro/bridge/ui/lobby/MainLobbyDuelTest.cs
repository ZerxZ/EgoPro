#if DEBUG
using EgoGui.Core;
using Godot;

namespace EgoPro.GodotBridge.UI;

public partial class MainLobbyEgoUiHost
{
	// 从上一帧的布局树读取实际点击区域。测试不向大厅写入模拟的模式或卡组。
	public Godot.Collections.Dictionary get_duel_hub_for_test()
	{
		var root = EgoId.Root.Combine("duel_hub_root");
		var modes = root.Combine("dh_left").Combine("dh_modes");
		var board = root.Combine("dh_right").Combine("lineup");
		var result = new Godot.Collections.Dictionary
		{
			["mode"] = _state.SelectedDuelModeIdx,
			["picker"] = _state.ActiveDeckPickerSeat,
			["tag"] = _state.SpectateTag,
			["start"] = Rect(board.Combine("dh_start_duel")),
			["format"] = Rect(board.Combine("dh_format").Combine("tag")),
			["player"] = Rect(board.Combine("team_a").Combine("player")),
			["partner"] = Rect(board.Combine("team_a").Combine("partner")),
			["bot1"] = Rect(board.Combine("team_b").Combine("bot1")),
			["bot2"] = Rect(board.Combine("team_b").Combine("bot2")),
		};
		for (int i = 0; i < 4; i++) result[$"mode{i}"] = Rect(modes.Combine($"dhm_{i}"));
		return result;

		Rect2 Rect(EgoId id)
		{
			var r = Ui.GetLastRect(id);
			return new Rect2(r.X, r.Y, r.Width, r.Height);
		}
	}
}
#endif
