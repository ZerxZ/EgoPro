namespace EgoGui.Widgets;

/// <summary>
/// Configuration options for the CodeMirror-inspired <see cref="EgoCodeEditor"/>.
/// </summary>
public sealed class EgoCodeEditorOptions
{
    public EgoSyntaxLanguage Language { get; set; } = EgoSyntaxLanguage.EraScript;
    public bool ReadOnly { get; set; }
    public float FontSize { get; set; } = 13f;
    public int TabSize { get; set; } = 4;
    public bool InsertSpaces { get; set; } = true;
    public bool ShowLineNumbers { get; set; } = true;
    public bool ShowFoldGutter { get; set; } = true;
    public bool ShowIndentGuides { get; set; } = true;
    public bool ShowMinimap { get; set; } = true;
    public bool ShowStatusBar { get; set; } = true;
    public bool HighlightActiveLine { get; set; } = true;
    public bool MatchBrackets { get; set; } = true;
    public bool AutoCloseBrackets { get; set; } = true;
    public bool WordHighlight { get; set; } = true;
    public EgoCodeColorTheme? ColorTheme { get; set; }
    public IEgoSyntaxHighlighter? Highlighter { get; set; }
    public IEgoCodeCompletionProvider? CompletionProvider { get; set; }
}
