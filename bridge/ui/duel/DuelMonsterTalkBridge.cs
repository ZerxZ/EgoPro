using GDict = Godot.Collections.Dictionary;
using GArray = Godot.Collections.Array<Godot.Collections.Dictionary>;

namespace EgoPro.GodotBridge.UI;

public partial class DuelHudEgoUiHost
{
	public GDict monster_talk_view(string sessionId, long promptId)
	{
		var menu = _bridge?.Service?.GetMonsterMenu(sessionId, promptId);
		if (menu is null || menu.Actions.Count == 0) return new GDict();
		var targets = new GArray();
		foreach (var target in menu.Targets)
			targets.Add(new GDict { ["zone"] = target.Zone, ["code"] = target.Code, ["name"] = target.Name });
		var actions = new GArray();
		foreach (var action in menu.Actions)
			actions.Add(new GDict { ["id"] = action.Id, ["label"] = action.Label });
		return new GDict
		{
			["targets"] = targets, ["actions"] = actions, ["colors"] = ExplorationEgoUiHost.StageColors(),
			["scale"] = UiFontScale, ["safe"] = SafeAreaInsets,
		};
	}

	public string monster_talk_response(string sessionId, long promptId, string zone, int code, string action) =>
		_bridge?.Service?.TalkToMonster(sessionId, promptId, zone, code, action) ?? "";

	public void set_monster_panel_open(bool open)
	{
		ClearPendingPointerInput();
		SetProcessInput(!open);
	}
}
