using EgoPro.Backend.Content;

namespace EgoPro.GodotBridge.UI;

/// <summary>无状态绘制函数的只读文本入口。随主线程上的 UI 内容快照更新。</summary>
internal static class ViewText
{
	private static EraGameContentSnapshot? _content;

	internal static void Bind(EraGameContentSnapshot content) => _content = content;

	internal static void Clear(EraGameContentSnapshot? content)
	{
		if (ReferenceEquals(content, _content)) _content = null;
	}

	private static EraGameContentSnapshot Content => _content ?? EraGameContentRegistry.GetOrLoadDefault();

	internal static string Get(string id) => Content.UiText(id);
	internal static string Format(string id, params (string Key, object? Value)[] values) =>
		Content.FormatText(id, values);
}
