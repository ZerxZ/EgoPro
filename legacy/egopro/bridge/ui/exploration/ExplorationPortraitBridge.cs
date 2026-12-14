using Godot;
using GDict = Godot.Collections.Dictionary;
using GArray = Godot.Collections.Array<Godot.Collections.Dictionary>;

namespace EgoPro.GodotBridge.UI;

public partial class ExplorationEgoUiHost
{
	[Signal] public delegate void PortraitPickerRequestedEventHandler(string target);

	public GDict portrait_options(string target)
	{
		var snap = _state.Snapshot;
		var npc = snap?.PresentNpcs.FirstOrDefault(n => n.Id == target)
			?? snap?.AllRosterNpcs?.FirstOrDefault(n => n.Id == target);
		if (npc is null) return new GDict();
		var variants = GetFilteredOutfitsForNpc(target);
		if (variants.Count == 0) return new GDict();
		var list = new GArray();
		foreach (var entry in variants)
			list.Add(new GDict { ["id"] = entry.Tag, ["label"] = entry.DisplayLabel });
		string tag = variants.FirstOrDefault(v => v.Tag == npc.OutfitTag)?.Tag ?? variants[0].Tag;
		return new GDict { ["safe"] = SafeAreaInsets, ["scale"] = UiFontScale, ["colors"] = StageColors(),
			["options"] = list, ["chosen"] = new[] { tag }, ["limit"] = 1, ["title"] = npc.ShortName + ViewText.Get("ui.exploration.exploration_portrait_bridge.portrait_options") };
	}

	// 预览图仅由当前窗口持有，永不注册到剧场的长期纹理表。
	internal static Texture2D? ReadPortraitPreview(string path, int maxSize)
	{
		if (path.StartsWith("res://", StringComparison.Ordinal))
			return ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
		if (!System.IO.File.Exists(path)) return null;
		using var image = new Image();
		if (image.Load(path) != Error.Ok || image.IsEmpty()) return null;
		int w = image.GetWidth(), h = image.GetHeight();
		float factor = Math.Clamp(maxSize, 96, 1024) / (float)Math.Max(w, h);
		if (factor < 1f) image.Resize(Math.Max(1, (int)(w * factor)), Math.Max(1, (int)(h * factor)));
		return ImageTexture.CreateFromImage(image);
	}

	public Texture2D? portrait_preview(string target, string key, int maxSize) =>
		GetFilteredOutfitsForNpc(target).FirstOrDefault(v => v.Tag == key) is { } entry
			? ReadPortraitPreview(entry.FilePath, maxSize) : null;

	public bool portrait_apply(string target, string[] ids)
	{
		if (_bridge is null || ids.Length != 1 || !GetFilteredOutfitsForNpc(target).Any(v => v.Tag == ids[0])) return false;
		var outcome = _bridge.ExplorationSetNpcOutfit(target, ids[0]);
		if (!outcome.Success) return false;
		_state.ApplySnapshot(outcome.Snapshot);
		_state.ShowToast(outcome.Message, 2f);
		return true;
	}

	public void end_portrait_picker()
	{
		ClearPendingPointerInput();
		QueueRedraw();
	}
}
