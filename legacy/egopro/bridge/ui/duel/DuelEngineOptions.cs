using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>大厅、试手和对局设置共享的核心名称与选项。翻译在绘制时从当前项目读取。</summary>
internal static class DuelEngineOptions
{
	internal static string Label(string engine) => DuelBackendService.NormalizeOcgEngine(engine) switch
	{
		"edo" => ViewText.Get("duel.engine.edo"),
		"kcg" => ViewText.Get("duel.engine.kcg"),
		"ego_ocg" => ViewText.Get("duel.settings.experimental_core"),
		_ => ViewText.Get("duel.settings.native_core"),
	};

	internal static IReadOnlyList<CyberPrimitives.RadioOption> Choices(bool developerMode)
	{
		var options = new List<CyberPrimitives.RadioOption>(4)
		{
			new("native", Label("native"), ViewText.Get("duel.engine.native_hint")),
			new("edo", Label("edo"), ViewText.Get("duel.engine.edo_hint")),
			new("kcg", Label("kcg"), ViewText.Get("duel.engine.kcg_hint")),
		};
		if (developerMode)
			options.Add(new("ego_ocg", Label("ego_ocg"), ViewText.Get("duel.engine.experimental_hint")));
		return options;
	}

	internal static string SettingsHint(DuelHudState state) =>
		string.IsNullOrEmpty(state.ActiveOcgEngine)
			? ViewText.Get("duel.engine.next_hint")
			: ViewText.Format("duel.engine.active_hint", ("engine", Label(state.ActiveOcgEngine)));
}
