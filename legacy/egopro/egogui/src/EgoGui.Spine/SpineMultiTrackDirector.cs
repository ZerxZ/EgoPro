using EgoGui.Core;

namespace EgoGui.Spine;

/// <summary>
/// Semantic animation-name resolution helpers for VN expressions, lip-sync, and 3D duel monster actions.
/// Works cleanly across heterogeneous BYOD Spine assets (single-animation cards as well as full multi-track VN rigs).
/// </summary>
public static class SpineSemanticAnimations
{
    private static readonly (string Canonical, string[] Aliases)[] ExpressionGroups =
    [
        ("happy", ["happy", "smile", "joy", "laugh", "cheer", "delight", "glad", "grin", "wink"]),
        ("blush", ["blush", "shy", "embarrassed", "love", "heart", "flustered", "deredere"]),
        ("angry", ["angry", "mad", "rage", "furious", "annoyed", "glare", "scowl"]),
        ("sad", ["sad", "cry", "sorrow", "tears", "depressed", "gloomy", "down", "hurt"]),
        ("surprised", ["surprised", "surprise", "shock", "shocked", "wow", "amazed", "gasp", "panic"]),
        ("smug", ["smug", "proud", "confident", "tease", "smirk", "battle", "serious"]),
        ("thinking", ["thinking", "think", "hmm", "confused", "wonder", "curious"]),
    ];

    private static readonly (string Canonical, string[] Aliases)[] ActionGroups =
    [
        ("summon", ["summon", "enter", "appear", "spawn", "intro", "start", "animation_kde", "animation2"]),
        ("attack", ["attack", "atk", "strike", "slash", "shoot", "burst", "skill", "animation2", "animation_kde2"]),
        ("effect", ["effect", "activate", "cast", "magic", "spell", "skill", "ability", "animation3", "animation2"]),
        ("hit", ["hit", "damage", "hurt", "recoil", "flinch"]),
        ("talk", ["talk", "speak", "mouth", "lip", "lipsync", "voice", "chat"]),
    ];

    /// <summary>
    /// Resolves a VN expression key (e.g. <c>happy</c>, <c>blush</c>, <c>angry</c>) to an animation clip name
    /// in <paramref name="animationNames"/>. Returns <c>null</c> for <c>"normal"</c>/<c>"default"</c> or when
    /// no dedicated expression track exists (so callers cleanly fade the overlay track back to idle).
    /// </summary>
    public static string? ResolveExpression(IReadOnlyList<string> animationNames, string? expression)
    {
        if (animationNames.Count == 0 || string.IsNullOrWhiteSpace(expression))
            return null;

        var key = expression.Trim();
        if (key.Equals("normal", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("default", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("none", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("neutral", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        // 1. Direct exact or prefixed match
        var direct = FindExactOrPrefixed(animationNames, key, ["", "expr_", "face_", "em_", "exp_", "emotion_"]);
        if (direct is not null)
            return direct;

        // 2. Semantic alias group match
        for (var g = 0; g < ExpressionGroups.Length; g++)
        {
            var aliases = ExpressionGroups[g].Aliases;
            var belongsToGroup = false;
            for (var a = 0; a < aliases.Length; a++)
            {
                if (key.Equals(aliases[a], StringComparison.OrdinalIgnoreCase) ||
                    key.Contains(aliases[a], StringComparison.OrdinalIgnoreCase))
                {
                    belongsToGroup = true;
                    break;
                }
            }
            if (!belongsToGroup)
                continue;

            for (var a = 0; a < aliases.Length; a++)
            {
                var hit = FindExactOrPrefixed(animationNames, aliases[a], ["", "expr_", "face_", "em_", "exp_"]);
                if (hit is not null)
                    return hit;
            }
        }

        return null;
    }

    /// <summary>
    /// Resolves a semantic action intent (<c>summon</c>, <c>attack</c>, <c>effect</c>, <c>hit</c>, <c>talk</c>)
    /// to an animation clip name, avoiding returning the currently active base idle clip unless explicitly requested.
    /// </summary>
    public static string? ResolveAction(
        IReadOnlyList<string> animationNames,
        string? intent,
        string? excludeIdleName = null)
    {
        if (animationNames.Count == 0 || string.IsNullOrWhiteSpace(intent))
            return null;

        var key = intent.Trim();
        var direct = FindExactOrPrefixed(animationNames, key, ["", "act_", "action_", "anim_", "motion_"]);
        if (direct is not null && !string.Equals(direct, excludeIdleName, StringComparison.OrdinalIgnoreCase))
            return direct;

        for (var g = 0; g < ActionGroups.Length; g++)
        {
            var grp = ActionGroups[g];
            if (!key.Equals(grp.Canonical, StringComparison.OrdinalIgnoreCase))
                continue;

            for (var a = 0; a < grp.Aliases.Length; a++)
            {
                var hit = FindExactOrPrefixed(animationNames, grp.Aliases[a], ["", "act_", "action_", "motion_"]);
                if (hit is not null && !string.Equals(hit, excludeIdleName, StringComparison.OrdinalIgnoreCase))
                    return hit;
            }
        }

        return null;
    }

    private static string? FindExactOrPrefixed(
        IReadOnlyList<string> animationNames,
        string needle,
        ReadOnlySpan<string> prefixes)
    {
        for (var p = 0; p < prefixes.Length; p++)
        {
            var candidate = prefixes[p].Length == 0 ? needle : prefixes[p] + needle;
            for (var i = 0; i < animationNames.Count; i++)
            {
                if (string.Equals(animationNames[i], candidate, StringComparison.OrdinalIgnoreCase))
                    return animationNames[i];
            }
        }
        return null;
    }
}

/// <summary>
/// Engine-agnostic 4-track Spine VN / Kojo Portrait Director for EgoGui:
/// <list type="bullet">
///   <item><b>Track 0</b>: Base looping idle / breathing posture.</item>
///   <item><b>Track 1</b>: Facial expression overlay with smooth crossfade &amp; automatic <c>SetEmptyAnimation</c> return to neutral.</item>
///   <item><b>Track 2</b>: One-shot gesture / reaction animation that smoothly returns to empty track when finished.</item>
///   <item><b>Track 3</b>: Automatic lip-sync / mouth-flap track active only while VN typewriter is outputting text.</item>
/// </list>
/// Also smoothly interpolates entrance opacity and active-vs-dimmed speaker spotlight brightness.
/// </summary>
public sealed class SpineVnPortraitController
{
    public const int TrackIdle = 0;
    public const int TrackExpression = 1;
    public const int TrackGesture = 2;
    public const int TrackLipSync = 3;

    private ISpineSkeletonInstance? _instance;
    private string? _activeBaseAnim;
    private string? _activeExpressionAnim;
    private string? _activeGestureAnim;
    private string? _activeLipAnim;
    private string? _activeSkin;

    private float _opacity;
    private float _targetOpacity = 1.0f;
    private float _focusBrightness = 1.0f;
    private float _targetFocusBrightness = 1.0f;
    private bool _isSpeakingLipActive;

    public ISpineSkeletonInstance? Instance => _instance;
    public string? ActiveBaseAnimation => _activeBaseAnim;
    public string? ActiveExpressionAnimation => _activeExpressionAnim;
    public string? ActiveGestureAnimation => _activeGestureAnim;
    public bool IsLipSyncActive => _isSpeakingLipActive;
    public float Opacity => _opacity;
    public float FocusBrightness => _focusBrightness;

    public event Action<int, SpineEventData>? SpineEvent;

    public void Attach(
        ISpineSkeletonInstance? instance,
        string? initialBaseAnim = null,
        string? initialExpression = null,
        string? initialSkin = null,
        float fadeInFrom = 0.0f)
    {
        if (_instance is not null)
            _instance.SpineEvent -= HandleSpineEvent;

        _instance = instance;
        _activeBaseAnim = null;
        _activeExpressionAnim = null;
        _activeGestureAnim = null;
        _activeLipAnim = null;
        _activeSkin = null;
        _isSpeakingLipActive = false;
        _opacity = Math.Clamp(fadeInFrom, 0f, 1f);
        _targetOpacity = 1.0f;
        _focusBrightness = 1.0f;
        _targetFocusBrightness = 1.0f;

        if (_instance is null)
            return;

        _instance.SpineEvent += HandleSpineEvent;

        if (!string.IsNullOrWhiteSpace(initialSkin) && _instance.SetSkin(initialSkin))
            _activeSkin = initialSkin;

        ApplyCue(initialBaseAnim, initialExpression, gestureAnim: null, skinName: null, mixDuration: 0f);
    }

    public void Detach()
    {
        if (_instance is not null)
            _instance.SpineEvent -= HandleSpineEvent;
        _instance = null;
        _activeBaseAnim = null;
        _activeExpressionAnim = null;
        _activeGestureAnim = null;
        _activeLipAnim = null;
        _activeSkin = null;
        _isSpeakingLipActive = false;
    }

    /// <summary>
    /// Applies a multi-track VN line cue (base posture, facial expression, optional one-shot gesture, and optional skin).
    /// Gracefully no-ops missing tracks so single-animation skeletons stay smoothly breathing on Track 0.
    /// </summary>
    public void ApplyCue(
        string? baseAnim,
        string? expression,
        string? gestureAnim = null,
        string? skinName = null,
        float mixDuration = 0.22f)
    {
        if (_instance is null)
            return;

        var mix = MathF.Max(0f, mixDuration);

        if (!string.IsNullOrWhiteSpace(skinName) &&
            !string.Equals(skinName, _activeSkin, StringComparison.OrdinalIgnoreCase) &&
            _instance.SetSkin(skinName))
        {
            _activeSkin = skinName;
        }

        // Track 0: Base Idle / Breathing
        var resolvedBase = !string.IsNullOrWhiteSpace(baseAnim)
            ? _instance.ResolveDefaultAnimationName(baseAnim)
            : (_activeBaseAnim ?? _instance.ResolveDefaultAnimationName("idle"));
        if (resolvedBase is not null &&
            !string.Equals(resolvedBase, _activeBaseAnim, StringComparison.Ordinal))
        {
            if (_instance.SetAnimation(TrackIdle, resolvedBase, loop: true, mixDuration: _activeBaseAnim is null ? 0f : mix))
                _activeBaseAnim = resolvedBase;
        }

        // Track 1: Facial Expression Overlay
        var resolvedExpr = SpineSemanticAnimations.ResolveExpression(_instance.Asset.AnimationNames, expression);
        if (resolvedExpr is not null &&
            !string.Equals(resolvedExpr, _activeBaseAnim, StringComparison.OrdinalIgnoreCase))
        {
            if (!string.Equals(resolvedExpr, _activeExpressionAnim, StringComparison.Ordinal))
            {
                if (_instance.SetAnimation(TrackExpression, resolvedExpr, loop: true, mixDuration: mix))
                    _activeExpressionAnim = resolvedExpr;
            }
        }
        else if (_activeExpressionAnim is not null)
        {
            _instance.SetEmptyAnimation(TrackExpression, mix);
            _activeExpressionAnim = null;
        }

        // Track 2: Optional One-Shot Gesture / Reaction
        if (!string.IsNullOrWhiteSpace(gestureAnim))
        {
            var resolvedGesture = SpineSemanticAnimations.ResolveAction(
                _instance.Asset.AnimationNames, gestureAnim, _activeBaseAnim);
            if (resolvedGesture is not null)
            {
                if (_instance.SetAnimation(TrackGesture, resolvedGesture, loop: false, mixDuration: MathF.Min(0.18f, mix)))
                {
                    _activeGestureAnim = resolvedGesture;
                    _instance.AddEmptyAnimation(TrackGesture, MathF.Max(0.16f, mix), delay: 0f);
                }
            }
        }

        _targetOpacity = 1.0f;
    }

    /// <summary>
    /// Drives Track 3 lip-sync overlay during typewriter speech and smoothly dims/highlights speaker focus.
    /// </summary>
    public void SetSpeakingState(bool isTypingSpeech, bool isFocusedSpeaker)
    {
        _targetFocusBrightness = isFocusedSpeaker ? 1.0f : 0.56f;
        if (_instance is null)
            return;

        var wantLip = isTypingSpeech && isFocusedSpeaker;
        if (wantLip == _isSpeakingLipActive)
            return;

        if (wantLip)
        {
            var lipClip = SpineSemanticAnimations.ResolveAction(
                _instance.Asset.AnimationNames, "talk", _activeBaseAnim);
            if (lipClip is not null && _instance.SetAnimation(TrackLipSync, lipClip, loop: true, mixDuration: 0.08f))
            {
                _activeLipAnim = lipClip;
                _isSpeakingLipActive = true;
            }
        }
        else
        {
            if (_activeLipAnim is not null)
            {
                _instance.SetEmptyAnimation(TrackLipSync, 0.12f);
                _activeLipAnim = null;
            }
            _isSpeakingLipActive = false;
        }
    }

    public void SetTargetOpacity(float targetOpacity) => _targetOpacity = Math.Clamp(targetOpacity, 0f, 1f);

    /// <summary>
    /// Computes the opaque RGB spotlight tint (bright when focused speaker, gently dimmed when listening).
    /// Pair with <see cref="Opacity"/> on the EgoGui node for smooth fade-in / fade-out without alpha ambiguity.
    /// </summary>
    public EgoColor ComputeFocusTint()
    {
        var b = Math.Clamp(_focusBrightness, 0.25f, 1.0f);
        return EgoColor.FromFloats(b, b, b, 1.0f);
    }

    public void Update(float deltaSeconds)
    {
        var dt = MathF.Max(0f, deltaSeconds);
        var fadeLerp = Math.Clamp(dt * 8.5f, 0f, 1f);
        _opacity += (_targetOpacity - _opacity) * fadeLerp;
        _focusBrightness += (_targetFocusBrightness - _focusBrightness) * fadeLerp;

        _instance?.Update(dt);
    }

    private void HandleSpineEvent(int trackIndex, SpineEventData ev)
        => SpineEvent?.Invoke(trackIndex, ev);
}
