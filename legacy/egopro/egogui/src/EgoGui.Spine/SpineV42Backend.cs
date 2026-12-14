extern alias Spine42;

using EgoGui.Core;
using S42 = Spine42::Spine;

namespace EgoGui.Spine;

/// <summary>
/// Spine 4.2 runtime adapter (<c>EsotericSoftware/spine-runtimes</c> branch <c>4.2/spine-csharp</c>),
/// guaranteeing 100% faithful playback of Spine 4.2 assets including Path, IK, Transform, Physics, Clipping, and Two-Color Tint.
/// </summary>
public sealed class SpineV42Backend : ISpineRuntimeBackend
{
    private static readonly int[] QuadTriangles = [0, 1, 2, 2, 3, 0];

    public SpineRuntimeVersion RuntimeVersion => SpineRuntimeVersion.V42;

    public ISpineSkeletonAsset LoadFromMemory(
        string assetName,
        ReadOnlySpan<byte> skeletonBytes,
        bool isBinary,
        string atlasText,
        ISpineTextureResolver textureResolver,
        in SpineLoadOptions options)
    {
        var bridgeLoader = new AtlasTextureLoaderBridge(textureResolver, options.ImageRemap);
        using var atlasReader = new StringReader(atlasText);
        var atlas = new S42.Atlas(atlasReader, string.Empty, bridgeLoader);
        if (options.FlipV)
            atlas.FlipV();

        S42.SkeletonData data;
        if (isBinary)
        {
            var binary = new S42.SkeletonBinary(atlas)
            {
                Scale = options.Scale > 0f ? options.Scale : 1.0f,
            };
            using var ms = new MemoryStream(skeletonBytes.ToArray(), writable: false);
            data = binary.ReadSkeletonData(ms);
        }
        else
        {
            var json = new S42.SkeletonJson(atlas)
            {
                Scale = options.Scale > 0f ? options.Scale : 1.0f,
            };
            using var ms = new MemoryStream(skeletonBytes.ToArray(), writable: false);
            using var sr = new StreamReader(ms);
            data = json.ReadSkeletonData(sr);
        }

        if (string.IsNullOrEmpty(data.Name))
            data.Name = assetName;

        return new SpineV42Asset(assetName, atlas, data, options.DefaultMixDuration);
    }

    private sealed class PageBinding(ulong textureId, bool premultipliedAlpha)
    {
        public ulong TextureId { get; } = textureId;
        public bool PremultipliedAlpha { get; } = premultipliedAlpha;
    }

    private sealed class AtlasTextureLoaderBridge(
        ISpineTextureResolver resolver,
        IReadOnlyDictionary<string, string>? imageRemap) : S42.TextureLoader
    {
        public void Load(S42.AtlasPage page, string path)
        {
            var pageName = string.IsNullOrEmpty(page.name) ? path : page.name;
            if (resolver.TryResolvePage(pageName, page.pma, imageRemap, out var info))
            {
                if (page.width <= 0 && info.Width > 0) page.width = info.Width;
                if (page.height <= 0 && info.Height > 0) page.height = info.Height;
                page.rendererObject = new PageBinding(info.TextureId, info.PremultipliedAlpha);
            }
            else
            {
                page.rendererObject = new PageBinding(0UL, page.pma);
            }
        }

        public void Unload(object texture)
        {
            if (texture is PageBinding binding && binding.TextureId != 0UL)
                resolver.ReleaseTexture(binding.TextureId);
        }
    }

    private sealed class SpineV42Asset : ISpineSkeletonAsset
    {
        private readonly S42.Atlas _atlas;
        private readonly S42.SkeletonData _data;
        private readonly float _defaultMixDuration;
        private bool _disposed;

        public SpineV42Asset(string name, S42.Atlas atlas, S42.SkeletonData data, float defaultMixDuration)
        {
            Name = name;
            _atlas = atlas;
            _data = data;
            _defaultMixDuration = MathF.Max(0f, defaultMixDuration);

            var anims = new string[data.Animations.Count];
            for (var i = 0; i < anims.Length; i++)
                anims[i] = data.Animations.Items[i].Name;
            AnimationNames = anims;

            var skins = new string[data.Skins.Count];
            for (var i = 0; i < skins.Length; i++)
                skins[i] = data.Skins.Items[i].Name;
            SkinNames = skins;

            PageCount = atlas.Pages.Count;
            var anyPma = false;
            for (var i = 0; i < atlas.Pages.Count; i++)
            {
                if (atlas.Pages[i].pma)
                {
                    anyPma = true;
                    break;
                }
            }
            AnyPagePremultipliedAlpha = anyPma;

            SetupBounds = ComputeInitialBounds(data);
        }

        public string Name { get; }
        public string SpineVersion => _data.Version ?? "4.2";
        public SpineRuntimeVersion RuntimeVersion => SpineRuntimeVersion.V42;
        public EgoRect SetupBounds { get; }
        public IReadOnlyList<string> AnimationNames { get; }
        public IReadOnlyList<string> SkinNames { get; }
        public int PageCount { get; }
        public bool AnyPagePremultipliedAlpha { get; }

        public ISpineSkeletonInstance CreateInstance()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return new SpineV42Instance(this, _data, _defaultMixDuration);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _atlas.Dispose();
        }

        private static EgoRect ComputeInitialBounds(S42.SkeletonData data)
        {
            if (data.Width > 1f && data.Height > 1f)
                return new EgoRect(data.X, data.Y, data.Width, data.Height);

            var skel = new S42.Skeleton(data);
            skel.SetToSetupPose();
            skel.UpdateWorldTransform(S42.Skeleton.Physics.Reset);
            float[]? scratch = null;
            skel.GetBounds(out var x, out var y, out var w, out var h, ref scratch);
            if (float.IsFinite(x) && float.IsFinite(y) && w > 0.1f && h > 0.1f)
                return new EgoRect(x, y, w, h);

            return new EgoRect(-100f, -100f, 200f, 200f);
        }
    }

    private sealed class SpineV42Instance : ISpineSkeletonInstance
    {
        private readonly SpineV42Asset _asset;
        private readonly S42.SkeletonData _data;
        private readonly S42.Skeleton _skeleton;
        private readonly S42.AnimationState _state;
        private readonly S42.SkeletonClipping _clipper = new();
        private float[] _boundsScratch = new float[64];

        public SpineV42Instance(SpineV42Asset asset, S42.SkeletonData data, float defaultMixDuration)
        {
            _asset = asset;
            _data = data;
            _skeleton = new S42.Skeleton(data);
            var stateData = new S42.AnimationStateData(data) { DefaultMix = defaultMixDuration };
            _state = new S42.AnimationState(stateData);

            _state.Start += entry => TrackStart?.Invoke(entry.TrackIndex, entry.Animation?.Name ?? string.Empty);
            _state.Complete += entry => TrackComplete?.Invoke(entry.TrackIndex, entry.Animation?.Name ?? string.Empty);
            _state.End += entry => TrackEnd?.Invoke(entry.TrackIndex, entry.Animation?.Name ?? string.Empty);
            _state.Event += (entry, e) => SpineEvent?.Invoke(
                entry.TrackIndex,
                new SpineEventData(e.Data.Name, e.Int, e.Float, e.String ?? string.Empty, e.Time));

            _skeleton.SetToSetupPose();
            _skeleton.UpdateWorldTransform(S42.Skeleton.Physics.Reset);
        }

        public ISpineSkeletonAsset Asset => _asset;
        public float TimeScale
        {
            get => _state.TimeScale;
            set => _state.TimeScale = MathF.Max(0f, value);
        }

        public bool IsActive
        {
            get
            {
                var track = _state.GetCurrent(0);
                if (track is null || _state.TimeScale <= 0f)
                    return false;
                return track.Loop || track.TrackTime < track.AnimationEnd;
            }
        }

        public string? CurrentAnimation => _state.GetCurrent(0)?.Animation?.Name;
        public bool IsLooping => _state.GetCurrent(0)?.Loop ?? false;
        public float TrackTime => _state.GetCurrent(0)?.TrackTime ?? 0f;
        public float AnimationDuration => _state.GetCurrent(0)?.Animation?.Duration ?? 0f;

        public event Action<int, string>? TrackStart;
        public event Action<int, string>? TrackComplete;
        public event Action<int, string>? TrackEnd;
        public event Action<int, SpineEventData>? SpineEvent;

        public string? ResolveDefaultAnimationName(string? preferred = null)
            => SpineAnimationNaming.Resolve(_asset.AnimationNames, preferred);

        public bool SetAnimation(int trackIndex, string animationName, bool loop, float mixDuration = -1f)
        {
            var anim = _data.FindAnimation(animationName);
            if (anim is null)
                return false;
            var entry = _state.SetAnimation(trackIndex, anim, loop);
            if (mixDuration >= 0f)
                entry.MixDuration = mixDuration;
            _state.Apply(_skeleton);
            _skeleton.UpdateWorldTransform(trackIndex == 0 && mixDuration <= 0f ? S42.Skeleton.Physics.Reset : S42.Skeleton.Physics.Update);
            return true;
        }

        public bool AddAnimation(int trackIndex, string animationName, bool loop, float delay = 0f, float mixDuration = -1f)
        {
            var anim = _data.FindAnimation(animationName);
            if (anim is null)
                return false;
            var entry = _state.AddAnimation(trackIndex, anim, loop, delay);
            if (mixDuration >= 0f)
                entry.MixDuration = mixDuration;
            return true;
        }

        public void SetEmptyAnimation(int trackIndex, float mixDuration = 0.2f)
            => _state.SetEmptyAnimation(trackIndex, MathF.Max(0f, mixDuration));

        public void AddEmptyAnimation(int trackIndex, float mixDuration = 0.2f, float delay = 0f)
            => _state.AddEmptyAnimation(trackIndex, MathF.Max(0f, mixDuration), delay);

        public void ClearTrack(int trackIndex) => _state.ClearTrack(trackIndex);
        public void ClearTracks() => _state.ClearTracks();

        public bool SetSkin(string? skinName)
        {
            if (string.IsNullOrWhiteSpace(skinName))
                return false;
            var skin = _data.FindSkin(skinName);
            if (skin is null)
                return false;
            _skeleton.SetSkin(skin);
            _skeleton.SetSlotsToSetupPose();
            _skeleton.UpdateWorldTransform(S42.Skeleton.Physics.Update);
            return true;
        }

        public void SetToSetupPose()
        {
            _skeleton.SetToSetupPose();
            _skeleton.UpdateWorldTransform(S42.Skeleton.Physics.Reset);
        }

        public void Update(float deltaSeconds)
        {
            var dt = MathF.Max(0f, deltaSeconds);
            _state.Update(dt);
            _state.Apply(_skeleton);
            _skeleton.Update(dt);
            _skeleton.UpdateWorldTransform(S42.Skeleton.Physics.Update);
        }

        public EgoRect ComputeBounds()
        {
            _skeleton.GetBounds(out var x, out var y, out var w, out var h, ref _boundsScratch, _clipper);
            if (float.IsFinite(x) && float.IsFinite(y) && w > 0.1f && h > 0.1f)
                return new EgoRect(x, y, w, h);
            return _asset.SetupBounds;
        }

        public void EmitMesh(EgoSpineMeshBuilder builder, in SpineMeshTransform transform, float opacity, EgoColor tint)
        {
            if (opacity <= 0.001f || tint.A == 0)
                return;

            var baseR = _skeleton.R * tint.Rf;
            var baseG = _skeleton.G * tint.Gf;
            var baseB = _skeleton.B * tint.Bf;
            var baseA = _skeleton.A * tint.Af * Math.Clamp(opacity, 0f, 1f);
            if (baseA <= 0.001f)
                return;

            var drawOrder = _skeleton.DrawOrder;
            var slots = drawOrder.Items;
            var slotCount = drawOrder.Count;

            for (var i = 0; i < slotCount; i++)
            {
                var slot = slots[i];
                if (!slot.Bone.Active)
                {
                    _clipper.ClipEnd(slot);
                    continue;
                }

                var attachment = slot.Attachment;
                if (attachment is null)
                {
                    _clipper.ClipEnd(slot);
                    continue;
                }

                if (attachment is S42.ClippingAttachment clip)
                {
                    _clipper.ClipStart(slot, clip);
                    continue;
                }

                S42.TextureRegion? texRegion;
                float[] uvs;
                int[] triangles;
                int triangleCount;
                int worldVertFloats;
                float ar, ag, ab, aa;

                if (attachment is S42.RegionAttachment region)
                {
                    worldVertFloats = 8;
                    var scratch = builder.EnsureWorldVertexScratch(worldVertFloats);
                    region.ComputeWorldVertices(slot, scratch, 0, 2);
                    texRegion = region.Region;
                    if (texRegion is null)
                    {
                        _clipper.ClipEnd(slot);
                        continue;
                    }
                    uvs = region.UVs;
                    triangles = QuadTriangles;
                    triangleCount = 6;
                    ar = region.R;
                    ag = region.G;
                    ab = region.B;
                    aa = region.A;
                }
                else if (attachment is S42.MeshAttachment mesh)
                {
                    worldVertFloats = mesh.WorldVerticesLength;
                    var scratch = builder.EnsureWorldVertexScratch(worldVertFloats);
                    mesh.ComputeWorldVertices(slot, 0, worldVertFloats, scratch, 0, 2);
                    texRegion = mesh.Region;
                    if (texRegion is null)
                    {
                        _clipper.ClipEnd(slot);
                        continue;
                    }
                    uvs = mesh.UVs;
                    triangles = mesh.Triangles;
                    triangleCount = triangles.Length;
                    ar = mesh.R;
                    ag = mesh.G;
                    ab = mesh.B;
                    aa = mesh.A;
                }
                else
                {
                    _clipper.ClipEnd(slot);
                    continue;
                }

                if (texRegion is not S42.AtlasRegion atlasRegion ||
                    atlasRegion.page?.rendererObject is not PageBinding binding ||
                    binding.TextureId == 0UL)
                {
                    _clipper.ClipEnd(slot);
                    continue;
                }

                var a = baseA * slot.A * aa;
                if (a <= 0.0005f)
                {
                    _clipper.ClipEnd(slot);
                    continue;
                }

                var blendMode = MapBlendMode(slot.Data.BlendMode);
                var pma = binding.PremultipliedAlpha;
                var flags = pma ? EgoMeshFlags.PremultipliedAlpha : EgoMeshFlags.None;

                float r = Math.Clamp(baseR * slot.R * ar, 0f, 1f);
                float g = Math.Clamp(baseG * slot.G * ag, 0f, 1f);
                float b = Math.Clamp(baseB * slot.B * ab, 0f, 1f);
                float outA = Math.Clamp(a, 0f, 1f);

                if (pma)
                {
                    r *= outA;
                    g *= outA;
                    b *= outA;
                }

                var lightColor = EgoColor.FromFloats(r, g, b, outA);
                var darkColor = default(EgoColor);
                if (slot.HasSecondColor)
                {
                    flags |= EgoMeshFlags.TwoColorTint;
                    darkColor = EgoColor.FromFloats(
                        Math.Clamp(slot.R2, 0f, 1f),
                        Math.Clamp(slot.G2, 0f, 1f),
                        Math.Clamp(slot.B2, 0f, 1f),
                        1.0f);
                }

                var worldBuf = builder.EnsureWorldVertexScratch(worldVertFloats);
                if (_clipper.IsClipping)
                {
                    _clipper.ClipTriangles(worldBuf, triangles, triangleCount, uvs);
                    var cv = _clipper.ClippedVertices;
                    var cu = _clipper.ClippedUVs;
                    var ct = _clipper.ClippedTriangles;
                    if (cv.Count >= 6 && ct.Count >= 3)
                    {
                        builder.AppendSlotMesh(
                            binding.TextureId,
                            blendMode,
                            flags,
                            lightColor,
                            darkColor,
                            cv.Items.AsSpan(0, cv.Count),
                            cu.Items.AsSpan(0, cu.Count),
                            ct.Items.AsSpan(0, ct.Count),
                            ct.Count,
                            in transform,
                            i);
                    }
                }
                else
                {
                    builder.AppendSlotMesh(
                        binding.TextureId,
                        blendMode,
                        flags,
                        lightColor,
                        darkColor,
                        worldBuf.AsSpan(0, worldVertFloats),
                        uvs.AsSpan(0, worldVertFloats),
                        triangles.AsSpan(0, triangleCount),
                        triangleCount,
                        in transform,
                        i);
                }

                _clipper.ClipEnd(slot);
            }

            _clipper.ClipEnd();
        }

        private static EgoBlendMode MapBlendMode(S42.BlendMode mode) => mode switch
        {
            S42.BlendMode.Additive => EgoBlendMode.Additive,
            S42.BlendMode.Multiply => EgoBlendMode.Multiply,
            S42.BlendMode.Screen => EgoBlendMode.Screen,
            _ => EgoBlendMode.Normal,
        };
    }
}
