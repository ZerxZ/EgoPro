using EgoGui.Core;
using EgoGui.Spine;
using Godot;

namespace EgoPro.GodotBridge.Spine;

/// <summary>
/// Standalone Godot 4.7.2 C# 3D HD-2D Spine renderer (<see cref="Node3D"/>) building dynamic multi-surface
/// <see cref="ArrayMesh"/> geometry with per-slot Z stepping (preventing Z-fighting) and PMA Spatial shaders.
/// Designed for EgoPro's Voxel 3D Duel Arena &amp; HD-2D diorama stages.
/// </summary>
[Tool]
[GlobalClass]
public partial class GodotSpineStage3D : Node3D
{
    private readonly EgoSpineMeshBuilder _builder = new();
    private MeshInstance3D? _meshInstance;
    private ArrayMesh? _arrayMesh;
    private ISpineSkeletonAsset? _ownedAsset;
    private ISpineSkeletonInstance? _instance;

    [Export(PropertyHint.GlobalFile, "*.json,*.skel")] public string SkeletonFilePath { get; set; } = string.Empty;
    [Export(PropertyHint.GlobalFile, "*.atlas")] public string AtlasFilePath { get; set; } = string.Empty;
    [Export] public string AnimationName { get; set; } = "animation";
    [Export] public bool Loop { get; set; } = true;
    [Export] public float TimeScale { get; set; } = 1.0f;
    [Export] public float TargetWorldHeight { get; set; } = 2.6f;
    [Export] public float SlotZStep { get; set; } = 0.0005f;
    [Export] public bool FaceActiveCameraY { get; set; } = true;
    [Export] public Color Tint { get; set; } = Colors.White;

    public ISpineSkeletonInstance? Instance => _instance;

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
        string? anim = _instance.ResolveDefaultAnimationName(AnimationName);
        if (anim is not null)
            _instance.SetAnimation(0, anim, Loop);
        RebuildArrayMesh();
    }

    public override void _Process(double delta)
    {
        if (_instance is null || !IsVisibleInTree())
            return;

        if (FaceActiveCameraY && !Engine.IsEditorHint() && GetViewport()?.GetCamera3D() is { } cam)
        {
            Vector3 toCam = cam.GlobalPosition - GlobalPosition;
            toCam.Y = 0f;
            if (toCam.LengthSquared() > 0.0001f)
                LookAt(GlobalPosition - toCam, Vector3.Up);
        }

        _instance.TimeScale = MathF.Max(0f, TimeScale);
        _instance.Update((float)Math.Clamp(delta, 0.0, 0.05));
        RebuildArrayMesh();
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

    private void RebuildArrayMesh()
    {
        if (_instance is null || _arrayMesh is null)
            return;

        EgoRect bounds = _instance.Asset.SetupBounds;
        float scale = TargetWorldHeight / MathF.Max(1f, bounds.Height);
        float centerX = bounds.X + bounds.Width * 0.5f;
        float bottomY = bounds.Y;

        // Spine Y-up maps directly to Godot 3D Y-up (FlipY = false), grounded at local Y = 0!
        var transform = new SpineMeshTransform(
            OffsetX: -centerX * scale,
            OffsetY: -bottomY * scale,
            ScaleX: scale,
            ScaleY: scale,
            FlipY: false);

        _builder.BeginFrame();
        _instance.EmitMesh(_builder, in transform, Tint.A, EgoColor.FromFloats(Tint.R, Tint.G, Tint.B, 1.0f));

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
        _ownedAsset?.Dispose();
        _ownedAsset = null;
    }
}
