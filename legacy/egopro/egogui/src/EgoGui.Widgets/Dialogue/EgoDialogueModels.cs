using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// Controls how host mutations (<c>@DO</c> / inline <c>[do ...]</c> / stage transitions) interact with dialogue playback
/// (design reference absorbed from Dialogue Manager, driven natively by EraScript <c>.erk</c>/<c>.ers</c>).
/// </summary>
public enum EgoDialogueMutationBehaviour : byte
{
    /// <summary>Await blocking host actions before advancing to the next beat.</summary>
    Wait = 0,
    /// <summary>Dispatch host actions without pausing typewriter or beat progression.</summary>
    DoNotWait = 1,
    /// <summary>Skip executing inline mutations (e.g. dry-run preview).</summary>
    Skip = 2,
}

/// <summary>
/// Payload emitted whenever an EraScript <c>@DO</c> action, stage cue, or inline <c>[do ...]</c> directive executes.
/// </summary>
public sealed record EgoDialogueMutationInfo(
    string LineId,
    string Kind,
    string Expression,
    bool IsInline = false,
    bool IsBlocking = true);

/// <summary>
/// Presentation layout modes for <see cref="EgoDialogueBalloon"/>, designed natively for EgoPro's
/// EraScript-driven Visual Novel / Galgame / Era adventure stage.
/// </summary>
public enum EgoDialogueBalloonStyle : byte
{
    /// <summary>Classic bottom translucent Galgame / ADV dialogue box with floating chamfered Speaker Nameplate and VN control bar.</summary>
    GalgameClassic = 0,
    /// <summary>Full-screen translucent Novel / NVL overlay accumulating styled paragraphs with live typewriter on the latest line.</summary>
    NvlFullscreen = 1,
    /// <summary>Compact floating speech card suitable for RPG / world-map cut-ins.</summary>
    CompactSpeechBalloon = 2,
}

public enum EgoDialogueLineType : byte
{
    Dialogue = 0,
    Mutation = 1,
    Response = 2,
}

public enum EgoDialogueTextEffect : byte
{
    None = 0,
    Shake = 1,
    Wave = 2,
}

/// <summary>
/// Inline pacing pause or stage cue scheduled at an exact visible-character index while typing
/// (supports EraScript <c>[-]</c>, <c>[&gt;]</c>, <c>[wait=0.5]</c>, and inline <c>[do expr]</c> / <c>[do! expr]</c>).
/// </summary>
public sealed record EgoDialogueInlineMutation(
    int CharIndex,
    string Kind,
    string Expression,
    float WaitSeconds = 0f,
    bool IsBlocking = true);

/// <summary>
/// A styled visible span extracted from EraScript / VN rich-text markup with exact visible-character boundaries
/// <c>[VisibleStart, VisibleStart + Text.Length)</c> so typewriter stepping never breaks markup tags mid-word.
/// </summary>
public sealed record EgoDialogueRichSpan(
    string Text,
    int VisibleStart,
    bool Bold = false,
    EgoColor? Color = null,
    EgoColor? BgColor = null,
    float FontSizeOverride = 0f,
    string? RubyAnnotation = null,
    EgoDialogueTextEffect Effect = EgoDialogueTextEffect.None);

/// <summary>
/// Branching player response choice attached to an <see cref="EgoDialogueLine"/>
/// (fed directly by EraScript <c>@CHOICE "id" label [WHEN: ..., LOCK: ..., REASON: "..."]</c>).
/// </summary>
public sealed class EgoDialogueResponse
{
    public string Id { get; init; } = "";
    public string NextId { get; init; } = "";
    public bool IsAllowed { get; init; } = true;
    public string ConditionAsText { get; init; } = "";
    public string Character { get; init; } = "";
    public string Text { get; init; } = "";
    public string StaticId { get; init; } = "";
    public IReadOnlyList<string> Tags { get; init; } = [];

    public bool HasTag(string tagName)
    {
        if (string.IsNullOrEmpty(tagName)) return false;
        string prefix = tagName + "=";
        for (int i = 0; i < Tags.Count; i++)
        {
            string t = Tags[i];
            if (string.Equals(t, tagName, StringComparison.OrdinalIgnoreCase) ||
                t.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public string GetTagValue(string tagName)
    {
        if (string.IsNullOrEmpty(tagName)) return "";
        string prefix = tagName + "=";
        for (int i = 0; i < Tags.Count; i++)
        {
            string t = Tags[i];
            if (t.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return t[prefix.Length..].Trim();
        }
        return "";
    }
}

/// <summary>
/// Canonical Visual Novel / Galgame dialogue line model inside EgoGui — zero third-party dependencies,
/// fed natively by EraScript (<c>.erk</c>/<c>.ers</c>) and <see cref="EgoDialogueParser"/>.
/// </summary>
public sealed class EgoDialogueLine
{
    public string Id { get; init; } = "";
    public EgoDialogueLineType Type { get; init; } = EgoDialogueLineType.Dialogue;
    public string NextId { get; init; } = "";
    public string SpeakerKey { get; init; } = "";
    public string Character { get; init; } = "";
    public string CharacterTitle { get; init; } = "";
    public string RawText { get; init; } = "";

    /// <summary>Plain visible text after stripping EraScript pacing tags, #tags, and BBCode wrappers.</summary>
    public string PlainText { get; init; } = "";

    /// <summary>Styled visible spans aligned 1:1 to <see cref="PlainText"/> character indices.</summary>
    public IReadOnlyList<EgoDialogueRichSpan> Spans { get; init; } = [];

    /// <summary>Optional Galgame/Era inner-thought subline displayed gently beneath the main speech.</summary>
    public string ThoughtText { get; init; } = "";

    public string Timestamp { get; init; } = "";
    public string StaticId { get; init; } = "";
    public string AccentHex { get; init; } = "#38E1FF";

    /// <summary>Map of visible-character index -&gt; typing speed multiplier (<c>[speed=0.5]</c> / <c>[/speed]</c>).</summary>
    public IReadOnlyDictionary<int, float> Speeds { get; init; } = new Dictionary<int, float>();

    /// <summary>Ordered inline mutations and <c>[wait=N]</c> pauses keyed by visible-character index.</summary>
    public IReadOnlyList<EgoDialogueInlineMutation> InlineMutations { get; init; } = [];

    /// <summary>Branching responses presented once typing finishes.</summary>
    public IReadOnlyList<EgoDialogueResponse> Responses { get; init; } = [];

    /// <summary>Simultaneous concurrent lines rendered alongside this beat (e.g. EraScript <c>also_say</c> multi-character chorus).</summary>
    public IReadOnlyList<EgoDialogueLine> ConcurrentLines { get; init; } = [];

    /// <summary>Auto-advance duration (<c>"auto"</c>, float seconds string, or empty for wait-for-input).</summary>
    public string Time { get; init; } = "";

    /// <summary>Metadata <c>[#tag]</c> / <c>[#key=value]</c> entries (e.g. <c>voice=...</c>, <c>mood=smile</c>, <c>pos=center</c>, <c>shake</c>).</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    public bool HasTag(string tagName)
    {
        if (string.IsNullOrEmpty(tagName)) return false;
        string prefix = tagName + "=";
        for (int i = 0; i < Tags.Count; i++)
        {
            string t = Tags[i];
            if (string.Equals(t, tagName, StringComparison.OrdinalIgnoreCase) ||
                t.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public string GetTagValue(string tagName)
    {
        if (string.IsNullOrEmpty(tagName)) return "";
        string prefix = tagName + "=";
        for (int i = 0; i < Tags.Count; i++)
        {
            string t = Tags[i];
            if (t.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return t[prefix.Length..].Trim();
        }
        return "";
    }

    public string VoicePath => GetTagValue("voice");
    public string ExpressionTag => GetTagValue("mood") is { Length: > 0 } m ? m : GetTagValue("expr");
    public string PortraitSlotTag => GetTagValue("pos");
    public string BackgroundTag => GetTagValue("bg");
    public bool IsThoughtLine => HasTag("thought");
}

/// <summary>
/// Immutable VN Backlog entry stored automatically as lines finish or advance.
/// </summary>
public sealed record EgoDialogueBacklogEntry(
    string LineId,
    string StaticId,
    string Character,
    string PlainText,
    string AccentHex,
    string Timestamp,
    string VoicePath,
    string ExpressionTag,
    string ThoughtText = "",
    string SpeakerKey = "");

/// <summary>
/// Typewriter, auto-pause, auto-advance, and Galgame playback settings for <see cref="EgoDialogueState"/>.
/// </summary>
public sealed class EgoDialogueConfig
{
    /// <summary>Base seconds per visible character (0 = instant display).</summary>
    public float SecondsPerStep { get; set; } = 0.024f;

    /// <summary>Characters that trigger an automatic dramatic micro-pause (Latin + CJK punctuation).</summary>
    public string PauseAtCharacters { get; set; } = ".?!。？！…—";

    /// <summary>Do not auto-pause if followed immediately by one of these closing characters.</summary>
    public string SkipPauseIfFollowedBy { get; set; } = ")\"'”」』》】";

    /// <summary>Abbreviations excluded from period auto-pause.</summary>
    public string[] SkipPauseAtAbbreviations { get; set; } = ["Mr", "Mrs", "Ms", "Dr", "etc", "eg", "ex"];

    /// <summary>Duration of automatic punctuation pauses in seconds.</summary>
    public float SecondsPerPauseStep { get; set; } = 0.24f;

    /// <summary>Base seconds per character used in VN Auto-Advance mode (plus <see cref="AutoMinWaitSeconds"/>).</summary>
    public float AutoSecondsPerChar { get; set; } = 0.045f;

    /// <summary>Minimum hold duration after typing completes before Auto-Advance fires.</summary>
    public float AutoMinWaitSeconds { get; set; } = 1.15f;

    /// <summary>Interval in seconds between lines while VN Skip mode / Ctrl-skip is active.</summary>
    public float SkipStepIntervalSeconds { get; set; } = 0.075f;

    /// <summary>When true, Skip mode only fast-forwards lines whose <c>StaticId</c> has already been seen.</summary>
    public bool SkipReadOnly { get; set; }

    /// <summary>Hide choices whose <c>IsAllowed == false</c> unless explicitly tagged with <c>#show_if=true</c>.</summary>
    public bool HideFailedResponses { get; set; }

    /// <summary>Cooldown before hiding the balloon during a blocking non-inline <c>@DO</c> / stage cutscene mutation.</summary>
    public float MutationHideCooldownSeconds { get; set; } = 0.10f;
}
