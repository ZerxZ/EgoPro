namespace EgoPro.Backend.Scripting;

/// <summary>
/// Single evaluated <c>@CHOICE</c> branch emitted by an EraScript <c>.erk</c> visual novel theater script.
/// Pure C# 14 record with zero Godot or third-party dependencies.
/// </summary>
public sealed record EraVnChoiceOption(
    string Id,
    string Label,
    bool IsAllowed,
    string LockReason,
    string AccentHex = "",
    bool WasSelected = false)
{
    internal EraChoiceRequirements Requirements { get; init; }
}

/// <summary>
/// Simultaneous co-speaker line attached to an <see cref="EraVnLineState"/> via EraScript <c>@DO also_say(chara, "expr", "text")</c>.
/// </summary>
public sealed record EraVnConcurrentLine(
    string SpeakerKey,
    string SpeakerName,
    string Expression,
    string RawText,
    string AccentHex);

/// <summary>
/// Immutable visual novel beat currently suspended in <see cref="EraVnTheaterEngine"/>.
/// Directly feeds EgoGui's <c>EgoDialogueBalloon</c>, <c>EgoDialogueSpatialBubble</c>, and <c>EgoDialogueResponsesMenu</c>.
/// </summary>
public sealed record EraVnLineState(
    int Seq,
    string SpeakerKey,
    string SpeakerName,
    string Expression,
    string RawText,
    string AccentHex,
    string Timestamp,
    string ThoughtText,
    IReadOnlyList<EraVnChoiceOption> Choices,
    bool IsChoicePromptUpdate = false,
    IReadOnlyList<EraVnConcurrentLine>? ConcurrentLines = null);

/// <summary>
/// Stage audiovisual / toast cue emitted by EraScript <c>@TOAST</c>, <c>@BG</c>, <c>@BGM</c>,
/// <c>@SFX</c>, <c>@SE</c>, <c>@TRANS</c>, or <c>@CAMERA_ZOOM</c> directives during VN playback.
/// </summary>
public sealed record EraVnStageCue(
    string Kind,
    string Value,
    double NumericArg = 0);
