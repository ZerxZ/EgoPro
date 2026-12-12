using EgoPro.Backend.Content;
using EgoPro.GodotBridge.UI;
using Godot;

public partial class BackendBridge
{
	private EraGameContentSnapshot? _uiContent;
	private string? _uiLocale;

	// 工作区切换、热重载和语言切换都在主线程刷新已打开的视图。
	private void SyncUiContent()
	{
		var service = _service;
		if (service is null) return;
		var content = service.EraContent;
		if (ReferenceEquals(content, _uiContent) && _uiLocale == service.ActiveLocale) return;
		_uiContent = content;
		_uiLocale = service.ActiveLocale;
		ViewText.Bind(content);
		MainLobbyViews.LoadCatalog(content);
		EgoProThemes.LoadCatalog(content, _userSettings.UiTheme);
	}

	public string ui_text(string key) => Service!.EraContent.UiText(key);

	public string format_ui_text(string key, Godot.Collections.Dictionary arguments)
	{
		var values = new (string, object?)[arguments.Count];
		int i = 0;
		foreach (var pair in arguments)
			values[i++] = (pair.Key.AsString(), pair.Value.ToString());
		return Service!.EraContent.FormatText(key, values);
	}
}
