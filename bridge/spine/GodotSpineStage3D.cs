using EgoGui.Core;
using EgoGui.Spine;
using Godot;

namespace EgoPro.GodotBridge.Spine;

/// <summary>
/// Standalone Godot 4.7.2 C# 3D HD-2D Spine renderer (<see cref="Node3D"/>) building dynamic multi-surface
/// <see cref="ArrayMesh"/> geometry with per-slot Z stepping (preventing Z-fighting) and PMA Spatial shaders.
/// Designed for EgoPro's Voxel 3D Duel Arena (<c>DuelZoneGrid</c>) &amp; HD-2D diorama stages.
/// </summary>
[Tool]
[GlobalClass]
public partial class GodotSpineStage3D : Node3D
{
    [Signal] public delegate void SpineReadyEventHandler();
    [Signal] public delegate void AnimationCompletedEventHandler(int trackIndex, string animationName);

    private readonly EgoSpineMeshBuilder _builder = new();
    private MeshInstance3D? _meshInstance;
    private ArrayMesh? _arrayMesh;
    private ISpineSkeletonAsset? _ownedAsset;
    private ISpineSkeletonInstance? _instance;
    private string? _idleAnimName;

    // Kinetic 3D action pulse & stance feedback (gives even single-animation card Spine lively battle reactivity!)
    private bool _defenseStance;
    private string _pulseKind = "";
    private float _pulseElapsed;
    private float _pulseDuration;
    private float _opacity = 1.0f;

    [Export(PropertyHint.GlobalFile, "*.json,*.skel")] public string SkeletonFilePath { get; set; } = string.Empty;
    [Export(PropertyHint.GlobalFile, "*.atlas")] public string AtlasFilePath { get; set; } = string.Empty;
    [Export] public string AnimationName { get; set; } = "animation";
    [Export] public bool Loop { get; set; } = true;
    [Export] public float TimeScale { get; set; } = 1.0f;
    [Export] public float TargetWorldHeight { get; set; } = 1.28f;
    [Export] public float MaxWorldWidth { get; set; } = 1.38f;
    [Export] public float SlotZStep { get; set; } = 0.0004f;
    [Export] public bool FaceActiveCameraY { get; set; } = false;
    [Export] public bool FlipX { get; set; } = false;
    [Export] public Color Tint { get; set; } = Colors.White;

    public ISpineSkeletonInstance? Instance => _instance;

    public bool is_loaded() => _instance is not null;

    public override void _Ready()
    {
        EnsureMeshNode();
        if (!string.IsNullOrWhiteSpace(SkeletonFilePath) && !string.IsNullOrWhiteSpace(AtlasFilePath))
            LoadFromFiles(SkeletonFilePath, AtlasFilePath);
    }

    public override void _ExitTree()
    {
        ClearInstance();
        _arrayMesh?.ClearSurfaces();
        _arrayMesh = null;
        base._ExitTree();
    }

    public bool LoadFromFiles(string skeletonPath, string atlasPath, IReadOnlyDictionary<string, string>? imageRemap = null)
    {
        ClearInstance();
        ISpineSkeletonAsset? asset = GodotSpineAssetService.LoadDirectSync(skeletonPath, atlasPath, imageRemap);
        if (asset is null)
            return false;

        _ownedAsset = asset;
        AttachSharedAsset(asset);
        return true;
    }

    public void AttachSharedAsset(ISpineSkeletonAsset asset)
    {
        EnsureMeshNode();
        _instance = asset.CreateInstance();
        _instance.TimeScale = MathF.Max(0f, TimeScale);
        _instance.TrackComplete += (track, name) =>
        {
            if (!Engine.IsEditorHint())
                EmitSignal(SignalName.AnimationCompleted, track, name);
        };

        string? anim = _instance.ResolveDefaultAnimationName(AnimationName);
        if (anim is not null)
        {
            _idleAnimName = anim;
            _instance.SetAnimation(0, anim, Loop, mixDuration: 0f);
        }

        RebuildArrayMesh();
        if (!Engine.IsEditorHint())
            EmitSignal(SignalName.SpineReady);
    }

    public bool play_animation(string animName, bool loop = true, int trackIndex = 0, float mixDuration = 0.18f)
    {
        if (_instance is null || string.IsNullOrWhiteSpace(animName))
            return false;
        return _instance.SetAnimation(trackIndex, animName, loop, mixDuration);
    }

    /// <summary>
    /// Triggers a 3D duel monster action (<c>"summon"</c>, <c>"attack"</c>, <c>"effect"</c>, <c>"hit"</c>):
    /// plays a matching secondary Spine animation track if present AND drives a kinetic HD-2D scale/tint/speed pulse.
    /// </summary>
    public void play_action_pulse(string actionKind)
    {
        _pulseKind = (actionKind ?? "").Trim().ToLowerInvariant();
        _pulseElapsed = 0f;
        _pulseDuration = _pulseKind switch
        {
            "attack" => 0.48f,
            "summon" => 0.52f,
            "effect" => 0.44f,
            "hit" => 0.34f,
            _ => 0.36f,
        };

        if (_instance is not null && !string.IsNullOrEmpty(_pulseKind))
        {
            string? clip = SpineSemanticAnimations.ResolveAction(_instance.Asset.AnimationNames, _pulseKind, _idleAnimName);
            if (clip is not null)
            {
                if (_instance.SetAnimation(1, clip, loop: false, mixDuration: 0.10f))
                    _instance.AddEmptyAnimation(1, 0.20f, delay: 0f);
            }
        }
    }

    public void set_defense_stance(bool isDefense)
    {
        _defenseStance = isDefense;
    }

    public void set_opacity(float alpha)
    {
        _opacity = Math.Clamp(alpha, 0f, 1f);
    }

    public override void _Process(double delta)
    {
        if (_instance is null || !IsVisibleInTree())
            return;

        float dt = (float)Math.Clamp(delta, 0.0, 0.05);

        if (FaceActiveCameraY && !Engine.IsEditorHint() && GetViewport()?.GetCamera3D() is { } cam)
        {
            Vector3 toCam = cam.GlobalPosition - GlobalPosition;
            toCam.Y = 0f;
            if (toCam.LengthSquared() > 0.0001f)
                LookAt(GlobalPosition - toCam, Vector3.Up);
        }

        // Evaluate kinetic battle pulse
        float pulseScale = _defenseStance ? 0.90f : 1.0f;
        float speedMult = _defenseStance ? 0.84f : 1.0f;
        Color effTint = _defenseStance
            ? new Color(Tint.R * 0.84f, Tint.G * 0.94f, Tint.B * 1.0f, Tint.A * _opacity)
            : new Color(Tint.R, Tint.G, Tint.B, Tint.A * _opacity);

        if (_pulseDuration > 0f && _pulseElapsed < _pulseDuration)
        {
            _pulseElapsed += dt;
            float u = Math.Clamp(_pulseElapsed / _pulseDuration, 0f, 1f);
            float env = MathF.Sin(u * MathF.PI); // 0 -> 1 -> 0 smooth bell curve

            switch (_pulseKind)
            {
                case "attack":
                    pulseScale *= 1.0f + env * 0.20f;
                    speedMult *= 1.0f + env * 0.70f;
                    effTint = effTint.Lerp(new Color(1.0f, 0.86f, 0.56f, effTint.A), env * 0.45f);
                    break;
                case "effect":
                    pulseScale *= 1.0f + env * 0.14f;
                    speedMult *= 1.0f + env * 0.45f;
                    effTint = effTint.Lerp(new Color(0.56f, 0.96f, 1.0f, effTint.A), env * 0.48f);
                    break;
                case "summon":
                    pulseScale *= 1.0f + env * 0.16f;
                    effTint = effTint.Lerp(new Color(1.0f, 0.96f, 0.78f, effTint.A), env * 0.50f);
                    break;
                case "hit":
                    pulseScale *= 1.0f - env * 0.08f;
                    effTint = effTint.Lerp(new Color(1.0f, 0.36f, 0.34f, effTint.A), env * 0.65f);
                    break;
            }

            if (_pulseElapsed >= _pulseDuration)
                _pulseDuration = 0f;
        }

        if (_meshInstance is not null && GodotObject.IsInstanceValid(_meshInstance))
            _meshInstance.Scale = new Vector3(pulseScale, pulseScale, 1.0f);

        _instance.TimeScale = MathF.Max(0f, TimeScale * speedMult);
        _instance.Update(dt);
        RebuildArrayMesh(effTint);
    }

    private void EnsureMeshNode()
    {
        if (_meshInstance is not null && GodotObject.IsInstanceValid(_meshInstance))
            return;

        _arrayMesh = new ArrayMesh();
        _meshInstance = new MeshInstance3D
        {
            Name = "SpineArrayMesh",
            Mesh = _arrayMesh,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_meshInstance);
    }

    private void RebuildArrayMesh(Color? tintOverride = null)
    {
        if (_instance is null || _arrayMesh is null)
            return;

        Color effectiveTint = tintOverride ?? new Color(Tint.R, Tint.G, Tint.B, Tint.A * _opacity);
        if (effectiveTint.A <= 0.002f)
        {
            _arrayMesh.ClearSurfaces();
            return;
        }

        EgoRect bounds = _instance.Asset.SetupBounds;
        float scaleH = TargetWorldHeight / MathF.Max(1f, bounds.Height);
        float scaleW = MaxWorldWidth > 0.05f ? (MaxWorldWidth / MathF.Max(1f, bounds.Width)) : scaleH;
        float scale = MathF.Min(scaleH, scaleW);
        float centerX = bounds.X + bounds.Width * 0.5f;
        float bottomY = bounds.Y;
        float sx = FlipX ? -scale : scale;

        // Spine Y-up maps directly to Godot 3D Y-up (FlipY = false), grounded at local Y = 0!
        var transform = new SpineMeshTransform(
            OffsetX: -centerX * sx,
            OffsetY: -bottomY * scale,
            ScaleX: sx,
            ScaleY: scale,
            FlipY: false);

        _builder.BeginFrame();
        _instance.EmitMesh(
            _builder,
            in transform,
            effectiveTint.A,
            EgoColor.FromFloats(effectiveTint.R, effectiveTint.G, effectiveTint.B, 1.0f));

        _arrayMesh.ClearSurfaces();
        var batches = _builder.Batches;
        int surfaceIdx = 0;

        for (int bIdx = 0; bIdx < batches.Length; bIdx++)
        {
            ref readonly var b = ref batches[bIdx];
            if (b.VertexCount <= 0 || b.IndexCount <= 0)
                continue;
            if (!GodotSpineTextureRegistry.TryGet(b.TextureId, out Texture2D? tex) || tex is null)
                continue;

            var vertsSpan = _builder.Vertices.Slice(b.VertexOffset, b.VertexCount);
            var idxSpan = _builder.Indices.Slice(b.IndexOffset, b.IndexCount);

            var pos3 = new Vector3[b.VertexCount];
            var uvs = new Vector2[b.VertexCount];
            var cols = new Color[b.VertexCount];
            float z = bIdx * SlotZStep;

            for (int i = 0; i < b.VertexCount; i++)
            {
                ref readonly var v = ref vertsSpan[i];
                pos3[i] = new Vector3(v.X, v.Y, z);
                uvs[i] = new Vector2(v.U, v.V);
                uint rgba = v.Rgba;
                cols[i] = new Color(
                    (rgba & 0xFF) / 255f,
                    ((rgba >> 8) & 0xFF) / 255f,
                    ((rgba >> 16) & 0xFF) / 255f,
                    ((rgba >> 24) & 0xFF) / 255f);
            }

            var indices = new int[b.IndexCount];
            for (int i = 0; i < b.IndexCount; i++)
                indices[i] = (int)idxSpan[i];

            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = pos3;
            arrays[(int)Mesh.ArrayType.TexUV] = uvs;
            arrays[(int)Mesh.ArrayType.Color] = cols;
            arrays[(int)Mesh.ArrayType.Index] = indices;

            _arrayMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            ShaderMaterial mat = GodotSpineShaderCache.Get3DMaterial(b.TextureId, tex, b.BlendMode, b.MeshFlags, b.DarkColor);
            _arrayMesh.SurfaceSetMaterial(surfaceIdx++, mat);
        }
    }

    private void ClearInstance()
    {
        _instance = null;
        _idleAnimName = null;
        _ownedAsset?.Dispose();
        _ownedAsset = null;
    }
}
