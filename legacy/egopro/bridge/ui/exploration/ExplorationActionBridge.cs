using EgoGui.Core;
using EgoPro.Backend;
using Godot;
using GDict = Godot.Collections.Dictionary;
using GArray = Godot.Collections.Array<Godot.Collections.Dictionary>;

namespace EgoPro.GodotBridge.UI;

public partial class ExplorationEgoUiHost
{
	[Signal] public delegate void ActionViewChangedEventHandler(GDict view);
	[Signal] public delegate void ActivityPanelRequestedEventHandler(string key, int code);
	private ExplorationUiSnapshot? _actionSnapshot;
	private int _actionTheme;
	private bool _picking;
	private Vector4 _actionSafe;
	private float _actionScale;

	// 原生 Control 与 EgoGui 使用同一份已解析配色，切换主题时连同视图快照一起刷新。
	internal static GDict StageColors()
	{
		static Color Paint(EgoColor c) => new(c.Rf, c.Gf, c.Bf, c.Af);
		var t = EgoProThemes.Current;
		return new GDict
		{
			["ink"] = Paint(MainLobbyViews.Ink), ["muted"] = Paint(t.TextMuted),
			["paper"] = Paint(t.BgSubmenuRow), ["canvas"] = Paint(t.BgCyberBot),
			["surface"] = Paint(t.BgModalTop), ["line"] = Paint(t.SilverBorderDim),
			["wash"] = Paint(t.AccentSelectedTint), ["shade"] = Paint(MainLobbyViews.Shade),
			["primary"] = Paint(MainLobbyViews.Ocean), ["on_primary"] = Paint(t.TextOnAccent),
			["primary_hover"] = Paint(t.AccentHover),
			["accent"] = Paint(t.CyanBright), ["navy"] = Paint(MainLobbyViews.Navy),
			["sky"] = Paint(MainLobbyViews.Sky), ["ice"] = Paint(MainLobbyViews.HoverIce),
			["highlight"] = Paint(MainLobbyViews.Highlight), ["scrim"] = Paint(t.BackdropDim),
		};
	}

	private static Variant StageIcon(CyberIcon icon) =>
		CyberIcons.GetOrLoadTexture(icon) is { } texture ? Variant.From(texture) : default;

	private void SyncActionView()
	{
		if (!_state.ActionDockExpanded || _state.Snapshot is not { } snap)
		{
			if (_actionSnapshot is null) return;
			_actionSnapshot = null;
			EmitSignal(SignalName.ActionViewChanged, new GDict());
			return;
		}
		if (_actionSnapshot?.Revision == snap.Revision && _actionTheme == EgoProThemes.Revision
			&& _picking == _state.PickingParticipants && _actionSafe == SafeAreaInsets && _actionScale == UiFontScale) return;

		if (_actionSnapshot is null) ClearPendingPointerInput();
		_actionSnapshot = snap;
		_picking = _state.PickingParticipants;
		_actionTheme = EgoProThemes.Revision;
		_actionSafe = SafeAreaInsets;
		_actionScale = UiFontScale;
		var tabs = new GArray();
		static GArray Rows(IReadOnlyList<CommandButtonSnapshot> list)
		{
			var result = new GArray();
			foreach (var c in list)
				result.Add(new GDict {
					["code"] = c.Code, ["label"] = c.Label, ["detail"] = c.SubLabel,
					["icon"] = StageIcon(CyberIcons.ResolveByKey(c.IconKey)),
					["duel"] = c.IsDuelPrimary, ["enabled"] = c.Enabled
				});
			return result;
		}
		foreach (var cat in snap.CommandCategories ?? [])
			tabs.Add(new GDict { ["title"] = cat.Label, ["icon"] = StageIcon(CyberIcons.ResolveByKey(cat.IconKey)), ["rows"] = Rows(cat.Commands) });
		if (tabs.Count == 0) tabs.Add(new GDict { ["title"] = ViewText.Get("ui.exploration.exploration_action_bridge.sync_action_view"), ["icon"] = StageIcon(CyberIcon.Star), ["rows"] = Rows(snap.Commands) });

		var people = new GArray();
		if (_picking)
			foreach (var npc in snap.PresentNpcs)
			{
				TryGetRegisteredTexture(ResolvePortraitTextureId(npc), out Texture2D? face);
				people.Add(new GDict { ["id"] = npc.Id, ["label"] = npc.ShortName, ["detail"] = npc.Title,
					["icon"] = face is null ? StageIcon(CyberIcon.UserRound) : Variant.From(face), ["portrait"] = face != null });
			}
		EmitSignal(SignalName.ActionViewChanged, new GDict {
			["picking"] = _picking, ["people"] = people,
			["members"] = snap.InteractionMemberIds?.ToArray() ?? [],
			["focus"] = snap.FocusedTarget?.Id ?? "",
			["tabs"] = tabs, ["selected"] = _state.ActiveCommandCategoryIdx, ["scale"] = UiFontScale, ["safe"] = _actionSafe,
			["title"] = MainLobbyViews.Entry("stage_actions")?.Label ?? ViewText.Get("ui.exploration.exploration_action_bridge.sync_action_view.2"),
			["target"] = snap.IsGroupInteractionMode ? ViewText.Format("ui.exploration.exploration_action_bridge.sync_action_view.3", ("value", snap.InteractionMemberIds?.Count)) : snap.FocusedTarget?.Name ?? snap.RoomName,
			["colors"] = StageColors(), ["symbols"] = new GDict
			{
				["header"] = StageIcon(_picking ? CyberIcon.Users : CyberIcon.LayoutGrid),
				["target"] = StageIcon(snap.IsGroupInteractionMode ? CyberIcon.Users : CyberIcon.UserRound),
				["lock"] = StageIcon(CyberIcon.Lock),
				["close"] = StageIcon(CyberIcon.X), ["prev"] = StageIcon(CyberIcon.ChevronLeft),
				["next"] = StageIcon(CyberIcon.ChevronRight)
			}
		});
	}

	public void stage_participants(string[] ids)
	{
		if (!_state.ActionDockExpanded || !_state.PickingParticipants || _bridge is null) return;
		var result = ids.Length == 1 ? _bridge.ExplorationSelectTarget(ids[0]) : _bridge.ExplorationSetGroup(ids);
		_state.PickingParticipants = _state.ActionDockExpanded = false;
		_state.ApplySnapshot(result.Snapshot);
		if (result.Success)
		{
			_state.SoloPortrait = ids.Length == 1;
			_state.CastOffset = 0;
		}
		if (!result.Success) _state.ShowToast(result.Message, 2f);
		ClearPendingPointerInput();
		MarkDirty();
	}

	public void stage_action(int tab, int code)
	{
		if (!_state.ActionDockExpanded || _state.Snapshot is not { } snap) return;
		var cats = snap.CommandCategories;
		if (tab < 0 || tab >= Math.Max(1, cats?.Count ?? 0)) return;
		var rows = cats is { Count: > 0 } ? cats[tab].Commands : snap.Commands;
		if (code != -1 && (_actionSnapshot?.Revision != snap.Revision || !rows.Any(c => c.Enabled && c.Code == code)))
			return;
		_state.ActiveCommandCategoryIdx = tab;
		_state.PickingParticipants = false;
		_state.ActionDockExpanded = false;
		ClearPendingPointerInput();
		MarkDirty();
		if (code != -1) OnExecuteCommand(code);
		else EmitSfx("cancel");
		SyncActionView();
	}
}
