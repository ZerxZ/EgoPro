using EgoPro.Backend;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>按画布保存卡面纹理。优先使用指定的外部包，随后才使用项目随附的资源。</summary>
internal sealed class CardSkinAssets : IDisposable
{
	private readonly EgoGuiCanvasHost _host;
	private readonly BackendBridge? _bridge;
	private readonly HashSet<string> _missing = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, Task<Image?>> _pending = new(StringComparer.OrdinalIgnoreCase);
	internal CardSkinFonts Fonts { get; }

	private readonly CardSkinCatalog? _catalog;
	private const string BuiltInRoot = "res://assets/card_skins/dataeditory/yugioh/";
	private readonly bool _builtIn;
	internal bool Available => _catalog is not null || _builtIn;
	internal string Locale => _bridge?.UserSettings.Locale ?? "zh-CN";

	internal CardSkinAssets(EgoGuiCanvasHost host)
	{
		_host = host;
		Fonts = new CardSkinFonts(this);
		_bridge = host.GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		string? selected = System.Environment.GetEnvironmentVariable("EGOPRO_CARD_SKIN_DIR");
		if (string.Equals(selected, "off", StringComparison.OrdinalIgnoreCase)) return;
		bool builtInOnly = string.Equals(selected, "builtin", StringComparison.OrdinalIgnoreCase);
		if (!builtInOnly)
			_catalog = string.IsNullOrWhiteSpace(selected)
				? CardSkinCatalog.Discover(Sources(), requireFrames: true)
				: CardSkinCatalog.Discover([selected]);
		_builtIn = _catalog is null && (builtInOnly || string.IsNullOrWhiteSpace(selected))
			&& Godot.FileAccess.FileExists("res://assets/card_skins/index.json");
	}

	private IEnumerable<string> Sources()
	{
		if (_bridge is not null)
		{
			foreach (var entry in _bridge.UserSettings.GetNormalizedExternalSources())
				if (entry.Enabled && entry.Kind == "folder")
					yield return entry.Path;
			if (_bridge.Workspace is { } workspace)
				yield return Path.Combine(workspace.GameRoot, "external_data", "card_skin");
		}
	}

	internal string? Find(string name)
	{
		if (!_builtIn) return _catalog?.Find(name);
		if (name.Contains("..") || name.Contains('\\') || name.Contains(':') || name.StartsWith('/')) return null;
		string path = BuiltInRoot + name;
		return Godot.FileAccess.FileExists(path) ? path : null;
	}

	internal ulong Texture(string relativeName)
	{
		if (!Available || _missing.Contains(relativeName)) return 0;
		string key = "card_skin:" + relativeName;
		ulong texture = _host.TouchTextureLru(key);
		if (texture != 0 || _pending.ContainsKey(relativeName)) return texture;
		if (Find(relativeName) is not { } path || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
		{
			_missing.Add(relativeName);
			return 0;
		}
		// 限制快速翻页时排队解码的大尺寸底图数量。
		if (_pending.Count < 8) _pending.Add(relativeName, Task.Run(() => CardSkinImage.Load(path)));
		return 0;
	}

	// 只在主线程注册纹理，每帧至多两张。MarkDirty 唤醒减少动效或按需重绘的宿主。
	internal void Pump()
	{
		if (Fonts.Pump()) _host.MarkDirty();
		if (_pending.Count == 0) return;
		int uploaded = 0;
		foreach (var (name, task) in _pending)
		{
			if (!task.IsCompleted) continue;
			_pending.Remove(name);
			using var image = task.IsCompletedSuccessfully ? task.Result : null;
			if (image is null) _missing.Add(name);
			else _host.RegisterTextureLru("card_skin:" + name, ImageTexture.CreateFromImage(image));
			if (++uploaded >= 2) break;
		}
		if (uploaded != 0) _host.MarkDirty();
	}

	public void Dispose()
	{
		foreach (var task in _pending.Values)
			_ = task.ContinueWith(done => done.Result?.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
		_pending.Clear();
		Fonts.Dispose();
	}
}
