using EgoPro.Domain;
using EraScript.Ast;

namespace EgoPro.Content;

/// <summary>文本键只在所属场景内有效。绑定完成后，快照只保留已解析的字符串。</summary>
internal sealed class CompiledScene(string path, string id, StoryLine[] lines, IEnumerable<KojoTextDecl> texts)
{
    private readonly Dictionary<string, KojoTextDecl> _unbound = texts.ToDictionary(t => t.Key, StringComparer.Ordinal);
    public string Path => path;
    public string Id => id;
    public StoryLine[] Lines => lines;

    public string? TakeText(string key) => _unbound.Remove(key, out var text) ? text.Text : null;

    public string RequireText(string key) => TakeText(key)
        ?? throw new InvalidDataException($"{path} 场景 {id} 缺少 @TEXT {key}");

    public void CheckBindings()
    {
        foreach (var text in _unbound.Values)
            throw new InvalidDataException($"{path}({text.Span.Line}) 场景 {id} 未使用 @TEXT {text.Key}");
    }
}
