using Godot;
using GDict = Godot.Collections.Dictionary;

namespace EgoPro.GodotBridge.UI;

public partial class ExplorationEgoUiHost
{
	[Signal] public delegate void PlayStageBgmRequestedEventHandler(string key);

	public GDict get_vn_stage_state() => new()
	{
		["active"] = _state.VnTheaterActive,
		["background"] = _state.VnBackground,
		["bgm"] = _state.VnMusic,
		["zoom"] = _state.VnZoom,
		["zoom_target"] = _state.VnZoomTarget,
	};

	private void SetStageBackground(string raw)
	{
		// 只接受场景资源键，沿用探索背景解析器和纹理缓存。缺图时继续显示当前房间。
		string key = raw.Trim();
		_state.VnBackground = "";
		_state.VnBackgroundDistrict = "";
		if (key is "" or "default" or "none" || key.Length > 128 ||
			key.Any(c => !char.IsLetterOrDigit(c) && c is not '_' and not '-')) return;

		var catalog = _bridge?.Service?.RpgWorld.OpenWorld;
		string? district = catalog?.FindRoom(key)?.DistrictId;
		if (district is null && catalog?.FindDistrict(key) is null && MainLobbyViews.Entry("map_" + key)?.Art is not { Length: > 0 }
			&& !HasStageBackgroundFile(key)) return;
		_state.VnBackground = key;
		_state.VnBackgroundDistrict = district ?? key;
	}

	private bool HasStageBackgroundFile(string key)
	{
		string? root = _bridge?.Workspace?.GameRoot;
		foreach (string ext in new[] { ".jpg", ".jpeg", ".png", ".webp" })
		{
			if (!string.IsNullOrEmpty(root) && System.IO.File.Exists(System.IO.Path.Combine(root, "backgrounds", key + ext)))
				return true;
			if (ext is ".jpg" or ".png")
			{
				string file = $"res://assets/backgrounds/{key}{ext}";
				if (ResourceLoader.Exists(file) || Godot.FileAccess.FileExists(file)) return true;
			}
		}
		return false;
	}

	private void SetStageMusic(string raw)
	{
		string key = raw.Trim();
		if (key == "default") key = "";
		if (key == _state.VnMusic) return;
		_state.VnMusic = key;
		EmitSignal(SignalName.PlayStageBgmRequested, key);
	}

	private void ResetStagePresentation()
	{
		_state.VnBackground = "";
		_state.VnBackgroundDistrict = "";
		_state.VnZoomTarget = _state.VnZoom = 1f;
		SetStageMusic("");
	}
}
