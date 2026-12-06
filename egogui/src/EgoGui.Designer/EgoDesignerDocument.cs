using EgoGui.Codegen;
using EgoGui.Core;
using EgoGui.Markup;

namespace EgoGui.Designer;

public readonly record struct EgoViewportPreset(string Label, float Width, float Height);

/// <summary>
/// Interactive visual UI designer document backed by canonical <see cref="EgoUiBlueprint"/>.
/// Provides lossless Undo/Redo, palette assembly, hierarchy reordering, live CSS editing,
/// and cached multi-language code generation (C# / ImGui / EraScript / Lua / Luau / .egox).
/// </summary>
public sealed class EgoDesignerDocument
{
    public static readonly EgoViewportPreset[] ViewportPresets =
    [
        new("HD 1280x720", 1280f, 720f),
        new("Panel 640x400", 640f, 400f),
        new("HUD 480x160", 480f, 160f),
        new("Mobile 390x844", 390f, 844f),
    ];

    private readonly Stack<string> _undoStack = new(32);
    private readonly Stack<string> _redoStack = new(32);

    private int _nextIdSeq = 1;
    private int _version = 1;
    private int _cachedCodeVersion = -1;
    private EgoCodegenTarget _cachedCodeTarget;
    private string _cachedCode = string.Empty;
    private string[] _cachedCodeLines = Array.Empty<string>();

    public EgoUiBlueprint Blueprint { get; private set; }
    public EgoBlueprintNode SelectedNode { get; private set; }
    public EgoCodegenTarget PreviewTarget { get; set; } = EgoCodegenTarget.CSharpPartial;
    public int ActivePresetIndex { get; set; } = 1;
    public Dictionary<string, object?> MockBindings { get; } = new(StringComparer.OrdinalIgnoreCase);

    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;
    public int Version => _version;
    public EgoViewportPreset ActivePreset => ViewportPresets[Math.Clamp(ActivePresetIndex, 0, ViewportPresets.Length - 1)];

    public EgoDesignerDocument(EgoUiBlueprint? initial = null)
    {
        Blueprint = initial ?? CreateStarterBlueprint();
        SelectedNode = Blueprint.Root;
        MockBindings["title"] = "星光共鸣面板";
        MockBindings["playerName"] = "星夜";
        MockBindings["lpRatio"] = 0.78f;
    }

    public static EgoUiBlueprint CreateStarterBlueprint(string name = "CustomHud")
    {
        var bp = new EgoUiBlueprint { Name = name, Namespace = "GameUi" };
        bp.Props.Add(new EgoBlueprintProp { TypeName = "string", Name = "title" });
        bp.Props.Add(new EgoBlueprintProp { TypeName = "float", Name = "lpRatio" });

        bp.Root = new EgoBlueprintNode
        {
            Tag = "div",
            Id = "root_panel",
        };
        bp.Root.InlineStyles["display"] = "flex";
        bp.Root.InlineStyles["flex-direction"] = "column";
        bp.Root.InlineStyles["gap"] = "10px";
        bp.Root.InlineStyles["padding"] = "14px";
        bp.Root.InlineStyles["background"] = "#182030";
        bp.Root.InlineStyles["border-radius"] = "10px";
        return bp;
    }

    public void LoadFromEgox(string egoxSource)
    {
        PushUndo();
        Blueprint = EgoMarkupParser.ParseEgox(egoxSource, Blueprint.Name);
        SelectedNode = Blueprint.Root;
        MarkChanged();
    }

    public void SelectNode(EgoBlueprintNode node) => SelectedNode = node;

    public EgoBlueprintNode AddFromPalette(string tag, string? text = null, string? onClick = null)
    {
        PushUndo();
        var normTag = EgoBlueprintNode.NormalizeTag(tag);
        var container = CanHaveChildren(SelectedNode)
            ? SelectedNode
            : FindParent(Blueprint.Root, SelectedNode) ?? Blueprint.Root;

        var id = $"{normTag}_{_nextIdSeq++}";
        var child = new EgoBlueprintNode
        {
            Tag = normTag,
            Id = id,
            Text = text ?? normTag switch
            {
                "span" => "文本标签",
                "button" => "确认按钮",
                _ => null,
            },
            OnClick = onClick ?? (normTag == "button" ? $"click_{id}" : null),
        };

        switch (normTag)
        {
            case "row":
                child.InlineStyles["flex-direction"] = "row";
                child.InlineStyles["gap"] = "8px";
                child.InlineStyles["padding"] = "8px";
                child.InlineStyles["background"] = "#1F2A3F";
                child.InlineStyles["border-radius"] = "8px";
                break;
            case "column" or "div":
                child.InlineStyles["flex-direction"] = "column";
                child.InlineStyles["gap"] = "8px";
                child.InlineStyles["padding"] = "10px";
                child.InlineStyles["background"] = "#1F2A3F";
                child.InlineStyles["border-radius"] = "8px";
                break;
            case "grid":
                child.InlineStyles["display"] = "grid";
                child.InlineStyles["grid-template-columns"] = "repeat(2, 1fr)";
                child.InlineStyles["gap"] = "8px";
                child.InlineStyles["padding"] = "8px";
                break;
            case "progress":
                child.ValueBinding = "lpRatio";
                child.InlineStyles["height"] = "12px";
                break;
            case "img":
                child.InlineStyles["width"] = "64px";
                child.InlineStyles["height"] = "64px";
                child.InlineStyles["border-radius"] = "8px";
                break;
        }

        container.Children.Add(child);
        SelectedNode = child;
        MarkChanged();
        return child;
    }

    public bool DeleteSelected()
    {
        if (ReferenceEquals(SelectedNode, Blueprint.Root))
            return false;

        var parent = FindParent(Blueprint.Root, SelectedNode);
        if (parent is null) return false;

        PushUndo();
        parent.Children.Remove(SelectedNode);
        SelectedNode = parent;
        MarkChanged();
        return true;
    }

    public EgoBlueprintNode? DuplicateSelected()
    {
        if (ReferenceEquals(SelectedNode, Blueprint.Root))
            return null;

        var parent = FindParent(Blueprint.Root, SelectedNode);
        if (parent is null) return null;

        PushUndo();
        var clone = CloneSubtree(SelectedNode);
        var idx = parent.Children.IndexOf(SelectedNode);
        parent.Children.Insert(Math.Min(idx + 1, parent.Children.Count), clone);
        SelectedNode = clone;
        MarkChanged();
        return clone;
    }

    public bool MoveSelected(int delta)
    {
        var parent = FindParent(Blueprint.Root, SelectedNode);
        if (parent is null) return false;

        var idx = parent.Children.IndexOf(SelectedNode);
        var target = idx + delta;
        if (idx < 0 || target < 0 || target >= parent.Children.Count)
            return false;

        PushUndo();
        (parent.Children[idx], parent.Children[target]) = (parent.Children[target], parent.Children[idx]);
        MarkChanged();
        return true;
    }

    public void SetSelectedStyle(string property, string value)
    {
        PushUndo();
        if (string.IsNullOrWhiteSpace(value))
            SelectedNode.InlineStyles.Remove(property);
        else
            SelectedNode.InlineStyles[property] = value.Trim();
        MarkChanged();
    }

    public void SetSelectedId(string newId)
    {
        if (string.IsNullOrWhiteSpace(newId)) return;
        PushUndo();
        SelectedNode.Id = newId.Trim();
        MarkChanged();
    }

    public void SetSelectedText(string text)
    {
        PushUndo();
        SelectedNode.TextBinding = null;
        SelectedNode.Text = text;
        MarkChanged();
    }

    public void SetSelectedTextBinding(string propName)
    {
        PushUndo();
        SelectedNode.Text = null;
        SelectedNode.TextBinding = propName.Trim();
        EnsurePropExists("string", SelectedNode.TextBinding);
        MarkChanged();
    }

    public void SetSelectedOnClick(string handlerName)
    {
        PushUndo();
        SelectedNode.OnClick = string.IsNullOrWhiteSpace(handlerName) ? null : handlerName.Trim();
        MarkChanged();
    }

    public bool Undo()
    {
        if (_undoStack.Count == 0) return false;
        _redoStack.Push(SerializeSnapshot());
        RestoreSnapshot(_undoStack.Pop());
        MarkChanged();
        return true;
    }

    public bool Redo()
    {
        if (_redoStack.Count == 0) return false;
        _undoStack.Push(SerializeSnapshot());
        RestoreSnapshot(_redoStack.Pop());
        MarkChanged();
        return true;
    }

    public string GetGeneratedCode(EgoCodegenTarget? target = null)
    {
        var effectiveTarget = target ?? PreviewTarget;
        if (_cachedCodeVersion != _version || _cachedCodeTarget != effectiveTarget)
        {
            _cachedCode = EgoCodeGenerator.Generate(Blueprint, new EgoCodegenOptions(effectiveTarget));
            _cachedCodeLines = _cachedCode.Replace("\r\n", "\n").Split('\n');
            _cachedCodeVersion = _version;
            _cachedCodeTarget = effectiveTarget;
        }
        return _cachedCode;
    }

    public string[] GetGeneratedCodeLines(EgoCodegenTarget? target = null)
    {
        GetGeneratedCode(target);
        return _cachedCodeLines;
    }

    public void ExportToFile(string filePath, EgoCodegenTarget? target = null)
    {
        var code = GetGeneratedCode(target);
        var dir = Path.GetDirectoryName(Path.GetFullPath(filePath));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(filePath, code);
    }

    private void EnsurePropExists(string typeName, string name)
    {
        if (!Blueprint.Props.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            Blueprint.Props.Add(new EgoBlueprintProp { TypeName = typeName, Name = name });
    }

    private void PushUndo()
    {
        _undoStack.Push(SerializeSnapshot());
        _redoStack.Clear();
    }

    private string SerializeSnapshot() =>
        EgoCodeGenerator.Generate(Blueprint, new EgoCodegenOptions(EgoCodegenTarget.Egox));

    private void RestoreSnapshot(string egox)
    {
        var selectedId = SelectedNode.Id;
        Blueprint = EgoMarkupParser.ParseEgox(egox, Blueprint.Name);
        SelectedNode = FindById(Blueprint.Root, selectedId) ?? Blueprint.Root;
    }

    private void MarkChanged() => _version++;

    private EgoBlueprintNode CloneSubtree(EgoBlueprintNode src)
    {
        var copy = new EgoBlueprintNode
        {
            Tag = src.Tag,
            Id = $"{src.Tag}_{_nextIdSeq++}",
            Text = src.Text,
            TextBinding = src.TextBinding,
            ValueBinding = src.ValueBinding,
            Source = src.Source,
            OnClick = src.OnClick,
        };
        copy.Classes.AddRange(src.Classes);
        foreach (var kv in src.InlineStyles) copy.InlineStyles[kv.Key] = kv.Value;
        foreach (var kv in src.Attributes) copy.Attributes[kv.Key] = kv.Value;
        foreach (var ch in src.Children) copy.Children.Add(CloneSubtree(ch));
        return copy;
    }

    private static bool CanHaveChildren(EgoBlueprintNode n) =>
        n.Tag is "div" or "row" or "column" or "grid" or "scroll";

    private static EgoBlueprintNode? FindParent(EgoBlueprintNode cur, EgoBlueprintNode target)
    {
        for (var i = 0; i < cur.Children.Count; i++)
        {
            if (ReferenceEquals(cur.Children[i], target))
                return cur;
            var found = FindParent(cur.Children[i], target);
            if (found is not null) return found;
        }
        return null;
    }

    private static EgoBlueprintNode? FindById(EgoBlueprintNode cur, string id)
    {
        if (string.Equals(cur.Id, id, StringComparison.Ordinal)) return cur;
        for (var i = 0; i < cur.Children.Count; i++)
        {
            var found = FindById(cur.Children[i], id);
            if (found is not null) return found;
        }
        return null;
    }
}
