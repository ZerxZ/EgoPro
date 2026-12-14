using System.Runtime.CompilerServices;
using EgoGui.Core;

namespace EgoGui.Spine;

public static class SpineAnimationNaming
{
    public static string? Resolve(IReadOnlyList<string> animationNames, string? preferred = null)
    {
        if (animationNames.Count == 0)
            return null;

        if (!string.IsNullOrWhiteSpace(preferred))
        {
            for (var i = 0; i < animationNames.Count; i++)
            {
                if (string.Equals(animationNames[i], preferred, StringComparison.Ordinal))
                    return animationNames[i];
            }
            for (var i = 0; i < animationNames.Count; i++)
            {
                if (string.Equals(animationNames[i], preferred, StringComparison.OrdinalIgnoreCase))
                    return animationNames[i];
            }
        }

        // Standard fallback priority matching YGOPro3 / MDPro3 / VN conventions
        ReadOnlySpan<string> defaults = ["animation", "idle", "stand", "loop", "animation_kde"];
        for (var d = 0; d < defaults.Length; d++)
        {
            for (var i = 0; i < animationNames.Count; i++)
            {
                if (string.Equals(animationNames[i], defaults[d], StringComparison.OrdinalIgnoreCase))
                    return animationNames[i];
            }
        }

        return animationNames[0];
    }
}

/// <summary>
/// Auto-detects Spine 4.2 vs 4.3 skeleton headers and routes loading to the exact matching official <c>spine-csharp</c> runtime.
/// </summary>
public sealed class SpineRuntimeRouter
{
    public static SpineRuntimeRouter Shared { get; } = new();

    private readonly SpineV43Backend _v43 = new();
    private readonly SpineV42Backend _v42 = new();

    public ISpineSkeletonAsset LoadFromMemory(
        string assetName,
        ReadOnlySpan<byte> skeletonBytes,
        bool isBinary,
        string atlasText,
        ISpineTextureResolver textureResolver,
        in SpineLoadOptions options = default)
    {
        var effectiveOptions = options.Scale <= 0f
            ? options with { Scale = 1.0f, DefaultMixDuration = options.DefaultMixDuration <= 0f ? 0.2f : options.DefaultMixDuration }
            : options;

        var detected = SpineVersionDetector.Detect(skeletonBytes, isBinary, out _);
        ISpineRuntimeBackend primary = detected == SpineRuntimeVersion.V42 ? _v42 : _v43;
        ISpineRuntimeBackend secondary = detected == SpineRuntimeVersion.V42 ? _v43 : _v42;

        try
        {
            return primary.LoadFromMemory(assetName, skeletonBytes, isBinary, atlasText, textureResolver, in effectiveOptions);
        }
        catch when (detected == SpineRuntimeVersion.Unknown)
        {
            return secondary.LoadFromMemory(assetName, skeletonBytes, isBinary, atlasText, textureResolver, in effectiveOptions);
        }
    }

    public ISpineSkeletonAsset LoadFromFiles(
        string skeletonPath,
        string atlasPath,
        ISpineTextureResolver textureResolver,
        in SpineLoadOptions options = default)
    {
        var skeletonBytes = File.ReadAllBytes(skeletonPath);
        var atlasText = File.ReadAllText(atlasPath);
        var isBinary = skeletonPath.EndsWith(".skel", StringComparison.OrdinalIgnoreCase)
            || skeletonPath.EndsWith(".bytes", StringComparison.OrdinalIgnoreCase);
        var assetName = Path.GetFileNameWithoutExtension(skeletonPath);
        return LoadFromMemory(assetName, skeletonBytes, isBinary, atlasText, textureResolver, in options);
    }
}

/// <summary>
/// Reusable <see cref="IEgoCustomDrawer"/> wrapping one <see cref="ISpineSkeletonInstance"/> for zero-GC EgoGui rendering.
/// </summary>
public sealed class EgoSpineDrawer : IEgoCustomDrawer
{
    private readonly EgoSpineMeshBuilder _builder = new();

    public ISpineSkeletonInstance? Instance { get; set; }
    public EgoSpineDrawOptions Options { get; set; } = EgoSpineDrawOptions.Default;

    public int LastVertexCount => _builder.VertexCount;
    public int LastIndexCount => _builder.IndexCount;
    public int LastBatchCount => _builder.BatchCount;

    public void EmitDrawCommands(EgoDrawBuffer drawBuffer, EgoRect layoutRect, float opacity, int zIndex)
    {
        var instance = Instance;
        if (instance is null || layoutRect.IsEmpty || opacity <= 0.001f)
            return;

        var tint = Options.Tint.A > 0 ? Options.Tint : EgoColor.White;
        var transform = SpineFitLayout.ComputeTransform(
            layoutRect,
            instance.Asset.SetupBounds,
            Options.FitMode,
            Options.FillRatio > 0f ? Options.FillRatio : 0.85f,
            Options.ManualScale > 0f ? Options.ManualScale : 1.0f,
            Options.ManualOffset,
            Options.FlipY);

        _builder.BeginFrame();
        instance.EmitMesh(_builder, in transform, opacity, tint);
        _builder.FlushToDrawBuffer(drawBuffer, zIndex);
    }
}

/// <summary>
/// Declarative <see cref="EgoUi"/> extension methods for embedding Spine animations in any EgoGui layout.
/// </summary>
public static class EgoUiSpineExtensions
{
    private static readonly ConditionalWeakTable<ISpineSkeletonInstance, EgoSpineDrawer> s_drawers = new();

    public static EgoLeafHandle Spine(
        this EgoUi ui,
        ReadOnlySpan<char> id,
        ISpineSkeletonInstance? instance,
        in EgoSpineDrawOptions options = default)
    {
        if (instance is null)
            return ui.CustomDraw(id, null);

        var drawer = s_drawers.GetOrCreateValue(instance);
        drawer.Instance = instance;
        drawer.Options = options.FillRatio <= 0f && options.ManualScale <= 0f && options.Tint.A == 0
            ? EgoSpineDrawOptions.Default
            : options;

        if (instance.IsActive)
            ui.RequestActiveAnimation();

        return ui.CustomDraw(id, drawer);
    }
}
