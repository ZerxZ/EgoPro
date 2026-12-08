namespace EgoGui.Core;

/// <summary>
/// Marks a <c>readonly partial ref struct</c> UI handle (wrapping <c>EgoUi _ui</c> and <c>int NodeIndex</c>)
/// so <c>EgoGui.Generator</c> automatically emits all shared fluent style, transform, transition, flag, and query methods.
/// Eliminates duplicate hand-written fluent setters across container and leaf handles.
/// </summary>
[AttributeUsage(AttributeTargets.Struct, Inherited = false, AllowMultiple = false)]
public sealed class EgoFluentStyleAttribute : Attribute
{
}

/// <summary>
/// Marks an unmanaged <c>partial struct</c> (containing <c>float</c>, <c>EgoVec2</c>, <c>EgoColor</c>, or <c>EgoRect</c> fields)
/// so <c>EgoGui.Generator</c> emits zero-GC <c>Lerp</c>, <c>ApproximatelyEquals</c>, and <c>ui.UseTween(in T)</c> /
/// <c>ui.UseMountTween(in T, in T)</c> extension methods at compile time.
/// </summary>
[AttributeUsage(AttributeTargets.Struct, Inherited = false, AllowMultiple = false)]
public sealed class EgoTweenTargetAttribute : Attribute
{
}

public enum EgoFieldWidget : byte
{
    Auto = 0,
    Text,
    TextArea,
    Password,
    Switch,
    Checkbox,
    Slider,
    NumberField,
    Stepper,
    Knob,
    Rating,
    Color,
    Tags,
    Code,
    Segmented,
    Select,
}

/// <summary>
/// Marks a <c>partial class</c> or <c>partial struct</c> so <c>EgoGui.Generator</c> emits a zero-reflection,
/// AOT-safe <c>RenderEgoForm(EgoUi ui, ReadOnlySpan&lt;char&gt; id = default, float width = 0f)</c> method.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false, AllowMultiple = false)]
public sealed class EgoAutoFormAttribute : Attribute
{
    public string? Title { get; set; }
    public float Gap { get; set; } = 10f;
}

/// <summary>
/// Customizes how a field or property is rendered by <see cref="EgoAutoFormAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, Inherited = false, AllowMultiple = false)]
public sealed class EgoFieldAttribute : Attribute
{
    public string? Label { get; set; }
    public string? Group { get; set; }
    public string? Placeholder { get; set; }
    public string? Suffix { get; set; }
    public string? Language { get; set; }
    public float Min { get; set; } = float.NaN;
    public float Max { get; set; } = float.NaN;
    public float Step { get; set; } = 1f;
    public int Order { get; set; }
    public EgoFieldWidget Widget { get; set; } = EgoFieldWidget.Auto;
}

/// <summary>
/// Excludes a public field or property from <see cref="EgoAutoFormAttribute"/> generation.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, Inherited = false, AllowMultiple = false)]
public sealed class EgoIgnoreFieldAttribute : Attribute
{
}
