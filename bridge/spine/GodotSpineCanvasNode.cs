using EgoGui.Core;
using EgoGui.Spine;
using Godot;

namespace EgoPro.GodotBridge.Spine;

/// <summary>
/// Standalone Godot 4.7.2 C# 2D Spine renderer (<see cref="Node2D"/>) powered by pure C# <see cref="EgoGui.Spine"/>.
/// Zero GDExtension / zero C++ binary dependency; supports <c>[Tool]</c> editor preview, Spine 4.3 &amp; 4.2,
/// Premultiplied Alpha (PMA), BlendModes, ClippingAttachment, PhysicsConstraint, and Two-Color Tint.
/// </summary>
[Tool]
[GlobalClass]
public partial class GodotSpineCanvasNode : Node2D
{
    [Signal] public delegate void AnimationStartedEventHandler(int trackIndex, string animationName);
    [Signal] public delegate void AnimationCompletedEventHandler(int trackIndex, string animationName);
    [Signal] public delegate void AnimationEndedEventHandler(int trackIndex, string animationName);
    [Signal] public delegate void SpineEventFiredEventHandler(int trackIndex, string eventName, int intValue, float floatValue, string stringValue);

    private readonly EgoSpineMeshBuilder _builder = new();
    private readonly GodotSpineCanvasLayerPool _layerPool = new();

    private ISpineSkeletonAsset? _ownedAsset;
    private ISpineSkeletonInstance? _instance;

    [Export(PropertyHint.GlobalFile, "*.json,*.skel")] public string SkeletonFilePath { get; set; } = string.Empty;
    [Export(PropertyHint.GlobalFile, "*.atlas")] public string AtlasFilePath { get; set; } = string.Empty;
    [Export] public string AnimationName { get; set; } = "animation";
    [Export] public string SkinName { get; set; } = string.Empty;
    [Export] public bool Loop { get; set; } = true;
    [Export] public float TimeScale { get; set; } = 1.0f;
    [Export] public bool AutoFitToViewportBox { get; set; } = true;
    [Export] public Vector2 FitBoxSize { get; set; } = new(640f, 640f);
    [Export(PropertyHint.Range, "0.1,1.5,0.01")] public float FillRatio { get; set; } = 0.85f;
    [Export] public float ManualScale { get; set; } = 1.0f;

    public ISpineSkeletonInstance? Instance => _instance;

    public override void _Ready()
    {
        if (!string.IsNullOrWhiteSpace(SkeletonFilePath) && !string.IsNullOrWhiteSpace(AtlasFilePath))
            LoadFromFiles(SkeletonFilePath, AtlasFilePath);
    }

    public override void _ExitTree()
    {
        ClearInstance();
        _layerPool.Dispose();
        base._ExitTree();
    }

    public bool LoadFromFiles(string skeletonPath, string atlasPath, IReadOnlyDictionary<string, string>? imageRemap = null)
    {
        ClearInstance();
        ISpineSkeletonAsset? asset = GodotSpineAssetService.LoadDirectSync(skeletonPath, atlasPath, imageRemap);
        if (asset is null)
            return false;

        _ownedAsset = asset;
        AttachAsset(asset, ownsAsset: true);
        return true;
    }

    public void AttachSharedAsset(ISpineSkeletonAsset asset)
    {
        ClearInstance();
        AttachAsset(asset, ownsAsset: false);
    }

    public bool Play(string? animationName = null, bool loop = true, int trackIndex = 0, float mixDuration = -1f)
    {
        if (_instance is null)
            return false;
        string? resolved = _instance.ResolveDefaultAnimationName(animationName ?? AnimationName);
        if (resolved is null)
            return false;
        AnimationName = resolved;
        Loop = loop;
        bool ok = _instance.SetAnimation(trackIndex, resolved, loop, mixDuration);
        QueueRedraw();
        return ok;
    }

    public override void _Process(double delta)
    {
        if (_instance is null || !IsVisibleInTree())
            return;

        _instance.TimeScale = MathF.Max(0f, TimeScale);
        _instance.Update((float)Math.Clamp(delta, 0.0, 0.05));
        QueueRedraw();
    }

    public override void _Draw()
    {
        Rid rootRid = GetCanvasItem();
        if (_instance is null)
        {
            if (_layerPool.HasAnyAllocated)
                _layerPool.HideAll();
            return;
        }

        EgoRect targetRect = new(-FitBoxSize.X * 0.5f, -FitBoxSize.Y * 0.5f, FitBoxSize.X, FitBoxSize.Y);
        SpineMeshTransform transform = SpineFitLayout.ComputeTransform(
            targetRect,
            _instance.Asset.SetupBounds,
            AutoFitToViewportBox ? EgoSpineFitMode.Contain : EgoSpineFitMode.Manual,
            FillRatio,
            ManualScale,
            EgoVec2.Zero,
            flipY: true);

        _builder.BeginFrame();
        _instance.EmitMesh(_builder, in transform, opacity: Modulate.A, EgoColor.FromFloats(Modulate.R, Modulate.G, Modulate.B, 1.0f));

        _layerPool.BeginFrame(rootRid);
        var batches = _builder.Batches;
        for (int i = 0; i < batches.Length; i++)
        {
            ref readonly var b = ref batches[i];
            if (!GodotSpineTextureRegistry.TryGet(b.TextureId, out Texture2D? tex) || tex is null)
                continue;

            ShaderMaterial mat = GodotSpineShaderCache.Get2DMaterial(b.BlendMode, b.MeshFlags, b.DarkColor);
            Rid layerRid = _layerPool.AcquireLayer(mat.GetRid());
            GodotSpineCanvasLayerPool.DrawTexturedMesh(
                layerRid,
                tex,
                _builder.Vertices.Slice(b.VertexOffset, b.VertexCount),
                _builder.Indices.Slice(b.IndexOffset, b.IndexCount),
                indexBaseOffset: 0);
        }
        _layerPool.EndFrame();
    }

    private void AttachAsset(ISpineSkeletonAsset asset, bool ownsAsset)
    {
        if (!ownsAsset)
            _ownedAsset = null;

        ISpineSkeletonInstance inst = asset.CreateInstance();
        inst.TimeScale = MathF.Max(0f, TimeScale);
        inst.TrackStart += (track, name) => EmitSignal(SignalName.AnimationStarted, track, name);
        inst.TrackComplete += (track, name) => EmitSignal(SignalName.AnimationCompleted, track, name);
        inst.TrackEnd += (track, name) => EmitSignal(SignalName.AnimationEnded, track, name);
        inst.SpineEvent += (track, ev) => EmitSignal(SignalName.SpineEventFired, track, ev.Name, ev.IntValue, ev.FloatValue, ev.StringValue);

        if (!string.IsNullOrWhiteSpace(SkinName))
            inst.SetSkin(SkinName);

        string? resolved = inst.ResolveDefaultAnimationName(AnimationName);
        if (resolved is not null)
            inst.SetAnimation(0, resolved, Loop);

        _instance = inst;
        QueueRedraw();
    }

    private void ClearInstance()
    {
        _instance = null;
        _ownedAsset?.Dispose();
        _ownedAsset = null;
    }
}
