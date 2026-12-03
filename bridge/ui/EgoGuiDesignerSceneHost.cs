using EgoGui.Codegen;
using EgoGui.Core;
using EgoGui.Designer;
using EgoGui.Widgets;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Godot 4.7 纯 <c>CanvasItem</c> 零 <c>Control</c> 可视化「手动拼 UI」设计器场景宿主：
/// 内置四栏 <see cref="EgoDesignerView"/> 与按 <c>F12</c> 唤出的 <see cref="EgoLiveDevTools"/> 实时审查器/性能火焰条，
/// 支持将拼好的界面一键导出为 C# / EraScript (.ers) / Lua / Luau / .egox 到 <c>content/ui/generated/</c>。
/// </summary>
[Tool]
[GlobalClass]
public partial class EgoGuiDesignerSceneHost : EgoGuiCanvasHost
{
	private readonly EgoDesignerDocument _document = new();
	private readonly EgoDesignerView _designer;
	private readonly EgoLiveDevTools _devTools = new() { IsOpen = false };

	public EgoGuiDesignerSceneHost()
	{
		_document.Blueprint.Name = "DuelHudDraft";
		var row = _document.AddFromPalette("row");
		_document.SetSelectedStyle("chamfer", "0 12 0 0");
		_document.AddFromPalette("span", "星芒决斗 HUD");
		_document.AddFromPalette("progress");
		_document.AddFromPalette("button", "发动效果", onClick: "triggerEffect");
		_document.SelectNode(row);

		_designer = new EgoDesignerView(_document);
		_designer.OnExportRequested = HandleExport;

		RenderCallback = ui =>
		{
			_devTools.Profiler.BeginSample();
			_designer.Render(ui);
			_devTools.RenderOverlay(ui, ui);
			_devTools.Profiler.EndSample(ui);
		};
	}

	public override void _Input(InputEvent @event)
	{
		if (Engine.IsEditorHint()) return;
		if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.F12)
		{
			_devTools.IsOpen = !_devTools.IsOpen;
			return;
		}
		base._Input(@event);
	}

	private void HandleExport(EgoCodegenTarget target, string code)
	{
		var ext = target switch
		{
			EgoCodegenTarget.EraScript => ".gen.ers",
			EgoCodegenTarget.Lua => ".gen.lua",
			EgoCodegenTarget.Luau => ".gen.luau",
			EgoCodegenTarget.Egox => ".egox",
			_ => ".g.cs",
		};

		var outDir = ProjectSettings.GlobalizePath("res://content/ui/generated");
		Directory.CreateDirectory(outDir);
		var outPath = Path.Combine(outDir, $"{_document.Blueprint.Name}{ext}");
		File.WriteAllText(outPath, code);
		GD.Print($"[EgoGuiDesignerSceneHost] Exported {target} -> {outPath}");
	}
}
