using System.Text;
using EgoGui.Core;

namespace EgoGui.Spine;

public enum SpineRuntimeVersion : byte
{
    Unknown = 0,
    V42 = 42,
    V43 = 43,
}

public enum EgoSpineFitMode : byte
{
    Contain = 0,
    Cover = 1,
    Stretch = 2,
    Manual = 3,
}

public readonly record struct SpinePageTextureInfo(
    ulong TextureId,
    int Width,
    int Height,
    bool PremultipliedAlpha);

public readonly record struct SpineLoadOptions(
    float Scale = 1.0f,
    bool FlipV = false,
    IReadOnlyDictionary<string, string>? ImageRemap = null,
    float DefaultMixDuration = 0.2f);

public readonly record struct SpineEventData(
    string Name,
    int IntValue,
    float FloatValue,
    string StringValue,
    float Time);

public readonly record struct SpineMeshTransform(
    float OffsetX,
    float OffsetY,
    float ScaleX,
    float ScaleY,
    bool FlipY);

public readonly record struct EgoSpineDrawOptions(
    EgoSpineFitMode FitMode = EgoSpineFitMode.Contain,
    float FillRatio = 0.85f,
    float ManualScale = 1.0f,
    EgoVec2 ManualOffset = default,
    EgoColor Tint = default,
    bool FlipY = true)
{
    public static EgoSpineDrawOptions Default => new(
        FitMode: EgoSpineFitMode.Contain,
        FillRatio: 0.85f,
        ManualScale: 1.0f,
        ManualOffset: EgoVec2.Zero,
        Tint: EgoColor.White,
        FlipY: true);
}

/// <summary>
/// Engine-agnostic texture resolver used by <see cref="ISpineRuntimeBackend"/> when loading Spine atlases.
/// </summary>
public interface ISpineTextureResolver
{
    bool TryResolvePage(
        string atlasPageName,
        bool atlasDeclaredPma,
        IReadOnlyDictionary<string, string>? imageRemap,
        out SpinePageTextureInfo info);

    void ReleaseTexture(ulong textureId);
}

/// <summary>
/// Headless no-op texture resolver for unit tests and batch validation without a GPU.
/// </summary>
public sealed class NullSpineTextureResolver : ISpineTextureResolver
{
    private ulong _nextId = 1;

    public bool TryResolvePage(
        string atlasPageName,
        bool atlasDeclaredPma,
        IReadOnlyDictionary<string, string>? imageRemap,
        out SpinePageTextureInfo info)
    {
        info = new SpinePageTextureInfo(_nextId++, 1024, 1024, atlasDeclaredPma);
        return true;
    }

    public void ReleaseTexture(ulong textureId)
    {
    }
}

public interface ISpineSkeletonAsset : IDisposable
{
    string Name { get; }
    string SpineVersion { get; }
    SpineRuntimeVersion RuntimeVersion { get; }
    EgoRect SetupBounds { get; }
    IReadOnlyList<string> AnimationNames { get; }
    IReadOnlyList<string> SkinNames { get; }
    int PageCount { get; }
    bool AnyPagePremultipliedAlpha { get; }

    ISpineSkeletonInstance CreateInstance();
}

public interface ISpineSkeletonInstance
{
    ISpineSkeletonAsset Asset { get; }
    float TimeScale { get; set; }
    bool IsActive { get; }
    string? CurrentAnimation { get; }
    bool IsLooping { get; }
    float TrackTime { get; }
    float AnimationDuration { get; }

    event Action<int, string>? TrackStart;
    event Action<int, string>? TrackComplete;
    event Action<int, string>? TrackEnd;
    event Action<int, SpineEventData>? SpineEvent;

    string? ResolveDefaultAnimationName(string? preferred = null);
    bool SetAnimation(int trackIndex, string animationName, bool loop, float mixDuration = -1f);
    bool AddAnimation(int trackIndex, string animationName, bool loop, float delay = 0f, float mixDuration = -1f);
    void SetEmptyAnimation(int trackIndex, float mixDuration = 0.2f);
    void AddEmptyAnimation(int trackIndex, float mixDuration = 0.2f, float delay = 0f);
    void ClearTrack(int trackIndex);
    void ClearTracks();
    bool SetSkin(string? skinName);
    void SetToSetupPose();
    void Update(float deltaSeconds);
    EgoRect ComputeBounds();
    void EmitMesh(EgoSpineMeshBuilder builder, in SpineMeshTransform transform, float opacity, EgoColor tint);
}

public interface ISpineRuntimeBackend
{
    SpineRuntimeVersion RuntimeVersion { get; }

    ISpineSkeletonAsset LoadFromMemory(
        string assetName,
        ReadOnlySpan<byte> skeletonBytes,
        bool isBinary,
        string atlasText,
        ISpineTextureResolver textureResolver,
        in SpineLoadOptions options);
}

public static class SpineVersionDetector
{
    public static SpineRuntimeVersion Detect(ReadOnlySpan<byte> skeletonBytes, bool isBinary, out string rawVersion)
    {
        rawVersion = string.Empty;
        if (skeletonBytes.IsEmpty)
            return SpineRuntimeVersion.Unknown;

        rawVersion = isBinary
            ? TryReadBinaryVersion(skeletonBytes)
            : TryReadJsonVersion(skeletonBytes);

        return ClassifyVersion(rawVersion);
    }

    public static SpineRuntimeVersion ClassifyVersion(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
            return SpineRuntimeVersion.Unknown;

        var trimmed = version.Trim();
        if (trimmed.StartsWith("4.3", StringComparison.Ordinal))
            return SpineRuntimeVersion.V43;
        if (trimmed.StartsWith("4.2", StringComparison.Ordinal))
            return SpineRuntimeVersion.V42;
        return SpineRuntimeVersion.Unknown;
    }

    private static string TryReadJsonVersion(ReadOnlySpan<byte> bytes)
    {
        // Only inspect the leading 8 KiB where the "skeleton" header object resides.
        var scanLen = Math.Min(bytes.Length, 8192);
        var text = Encoding.UTF8.GetString(bytes.Slice(0, scanLen));
        var idx = text.IndexOf("\"spine\"", StringComparison.Ordinal);
        if (idx < 0)
            return string.Empty;

        var colon = text.IndexOf(':', idx + 7);
        if (colon < 0)
            return string.Empty;

        var q1 = text.IndexOf('"', colon + 1);
        if (q1 < 0)
            return string.Empty;

        var q2 = text.IndexOf('"', q1 + 1);
        if (q2 <= q1)
            return string.Empty;

        return text.Substring(q1 + 1, q2 - q1 - 1).Trim();
    }

    private static string TryReadBinaryVersion(ReadOnlySpan<byte> bytes)
    {
        // Spine 4.x .skel binary header starts with:
        //   int64 hash (8 bytes: low + high int32)
        //   varint stringLength (byteCount + 1; 0=null, 1=empty) followed by UTF-8 version string.
        if (bytes.Length < 12)
            return string.Empty;

        var pos = 8;
        if (!TryReadVarInt(bytes, ref pos, out var lenWithBias))
            return string.Empty;

        var byteCount = lenWithBias - 1;
        if (byteCount <= 0 || byteCount > 32 || pos + byteCount > bytes.Length)
            return string.Empty;

        return Encoding.UTF8.GetString(bytes.Slice(pos, byteCount)).Trim();
    }

    private static bool TryReadVarInt(ReadOnlySpan<byte> bytes, ref int pos, out int value)
    {
        value = 0;
        var shift = 0;
        while (pos < bytes.Length && shift < 35)
        {
            var b = bytes[pos++];
            value |= (b & 0x7F) << shift;
            if ((b & 0x80) == 0)
                return true;
            shift += 7;
        }
        return false;
    }
}

public static class SpineFitLayout
{
    public static SpineMeshTransform ComputeTransform(
        EgoRect targetRect,
        EgoRect skeletonBounds,
        EgoSpineFitMode fitMode,
        float fillRatio = 0.85f,
        float manualScale = 1.0f,
        EgoVec2 manualOffset = default,
        bool flipY = true)
    {
        var cx = targetRect.X + targetRect.Width * 0.5f;
        var cy = targetRect.Y + targetRect.Height * 0.5f;

        if (fitMode == EgoSpineFitMode.Manual)
        {
            var s = MathF.Max(0.0001f, manualScale);
            return new SpineMeshTransform(
                OffsetX: cx + manualOffset.X,
                OffsetY: cy + manualOffset.Y,
                ScaleX: s,
                ScaleY: s,
                FlipY: flipY);
        }

        var bw = MathF.Max(1f, skeletonBounds.Width);
        var bh = MathF.Max(1f, skeletonBounds.Height);
        var ratio = Math.Clamp(fillRatio, 0.05f, 2.0f);
        var availW = MathF.Max(1f, targetRect.Width * ratio);
        var availH = MathF.Max(1f, targetRect.Height * ratio);

        var sx = availW / bw;
        var sy = availH / bh;
        if (fitMode == EgoSpineFitMode.Contain)
        {
            var u = MathF.Min(sx, sy);
            sx = u;
            sy = u;
        }
        else if (fitMode == EgoSpineFitMode.Cover)
        {
            var u = MathF.Max(sx, sy);
            sx = u;
            sy = u;
        }

        var skelCenterX = skeletonBounds.X + skeletonBounds.Width * 0.5f;
        var skelCenterY = skeletonBounds.Y + skeletonBounds.Height * 0.5f;

        var offsetX = cx - skelCenterX * sx + manualOffset.X;
        var offsetY = flipY
            ? cy + skelCenterY * sy + manualOffset.Y
            : cy - skelCenterY * sy + manualOffset.Y;

        return new SpineMeshTransform(offsetX, offsetY, sx, sy, flipY);
    }
}
