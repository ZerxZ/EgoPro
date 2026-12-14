extern alias Spine43;

using EgoGui.Core;
using S43 = Spine43::Spine;

namespace EgoGui.Spine;

/// <summary>
/// Spine 4.3 runtime adapter (<c>EsotericSoftware/spine-runtimes</c> branch <c>4.3/spine-csharp</c>),
/// supporting the decoupled Pose system, Sequence regions, ClippingAttachment, PhysicsConstraint, SliderConstraint, and Two-Color Tint.
/// </summary>
public sealed class SpineV43Backend : ISpineRuntimeBackend
{
    private static readonly int[] QuadTriangles = [0, 1, 2, 2, 3, 0];

    public SpineRuntimeVersion RuntimeVersion => SpineRuntimeVersion.V43;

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
        var atlas = new S43.Atlas(atlasReader, string.Empty, bridgeLoader);
        if (options.FlipV)
            atlas.FlipV();

        S43.SkeletonData data;
        if (isBinary)
        {
            var binary = new S43.SkeletonBinary(atlas)
            {
                Scale = options.Scale > 0f ? options.Scale : 1.0f,
            };
            using var ms = new MemoryStream(skeletonBytes.ToArray(), writable: false);
            data = binary.ReadSkeletonData(ms);
        }
        else
        {
            var json = new S43.SkeletonJson(atlas)
            {
                Scale = options.Scale > 0f ? options.Scale : 1.0f,
            };
            using var ms = new MemoryStream(skeletonBytes.ToArray(), writable: false);
            using var sr = new StreamReader(ms);
            data = json.ReadSkeletonData(sr);
        }

        if (string.IsNullOrEmpty(data.Name))
            data.Name = assetName;

        return new SpineV43Asset(assetName, atlas, data, options.DefaultMixDuration);
    }

    private sealed class PageBinding(ulong textureId, bool premultipliedAlpha)
    {
        public ulong TextureId { get; } = textureId;
        public bool PremultipliedAlpha { get; } = premultipliedAlpha;
    }

    private sealed class AtlasTextureLoaderBridge(
        ISpineTextureResolver resolver,
        IReadOnlyDictionary<string, string>? imageRemap) : S43.TextureLoader
    {
        public void Load(S43.AtlasPage page, string path)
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

    private sealed class SpineV43Asset : ISpineSkeletonAsset
    {
        private readonly S43.Atlas _atlas;
        private readonly S43.SkeletonData _data;
        private readonly float _defaultMixDuration;
        private bool _disposed;

        public SpineV43Asset(string name, S43.Atlas atlas, S43.SkeletonData data, float defaultMixDuration)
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
        public string SpineVersion => _data.Version ?? "4.3";
        public SpineRuntimeVersion RuntimeVersion => SpineRuntimeVersion.V43;
        public EgoRect SetupBounds { get; }
        public IReadOnlyList<string> AnimationNames { get; }
        public IReadOnlyList<string> SkinNames { get; }
        public int PageCount { get; }
        public bool AnyPagePremultipliedAlpha { get; }

        public ISpineSkeletonInstance CreateInstance()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return new SpineV43Instance(this, _data, _defaultMixDuration);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _atlas.Dispose();
        }

        private static EgoRect ComputeInitialBounds(S43.SkeletonData data)
        {
            if (data.Width > 1f && data.Height > 1f)
                return new EgoRect(data.X, data.Y, data.Width, data.Height);

            var skel = new S43.Skeleton(data);
            skel.SetupPose();
            skel.UpdateWorldTransform(S43.Physics.Reset);
            float[]? scratch = null;
            skel.GetBounds(out var x, out var y, out var w, out var h, ref scratch);
            if (float.IsFinite(x) && float.IsFinite(y) && w > 0.1f && h > 0.1f)
                return new EgoRect(x, y, w, h);

            return new EgoRect(-100f, -100f, 200f, 200f);
        }
    }

    private sealed class SpineV43Instance : ISpineSkeletonInstance
    {
        private readonly SpineV43Asset _asset;
        private readonly S43.SkeletonData _data;
        private readonly S43.Skeleton _skeleton;
        private readonly S43.AnimationState _state;
        private readonly S43.SkeletonClipping _clipper = new();
        private float[] _boundsScratch = new float[64];

        public SpineV43Instance(SpineV43Asset asset, S43.SkeletonData data, float defaultMixDuration)
        {
            _asset = asset;
            _data = data;
            _skeleton = new S43.Skeleton(data);
            var stateData = new S43.AnimationStateData(data) { DefaultMix = defaultMixDuration };
            _state = new S43.AnimationState(stateData);

            _state.Start += entry => TrackStart?.Invoke(entry.TrackIndex, entry.Animation?.Name ?? string.Empty);
            _state.Complete += entry => TrackComplete?.Invoke(entry.TrackIndex, entry.Animation?.Name ?? string.Empty);
            _state.End += entry => TrackEnd?.Invoke(entry.TrackIndex, entry.Animation?.Name ?? string.Empty);
            _state.Event += (entry, e) => SpineEvent?.Invoke(
                entry.TrackIndex,
                new SpineEventData(e.Data.Name, e.Int, e.Float, e.String ?? string.Empty, e.Time));

            _skeleton.SetupPose();
            _skeleton.UpdateWorldTransform(S43.Physics.Reset);
        }

        private S43.TrackEntry? GetTrack0()
            => _state.Tracks.Count > 0 ? _state.Tracks.Items[0] : null;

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
                var track = GetTrack0();
                if (track is null || _state.TimeScale <= 0f)
                    return false;
                return track.Loop || track.TrackTime < track.AnimationEnd;
            }
        }

        public string? CurrentAnimation => GetTrack0()?.Animation?.Name;
        public bool IsLooping => GetTrack0()?.Loop ?? false;
        public float TrackTime => GetTrack0()?.TrackTime ?? 0f;
        public float AnimationDuration => GetTrack0()?.Animation?.Duration ?? 0f;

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
            _skeleton.UpdateWorldTransform(trackIndex == 0 && mixDuration <= 0f ? S43.Physics.Reset : S43.Physics.Update);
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
            _skeleton.SetupPoseSlots();
            _skeleton.UpdateWorldTransform(S43.Physics.Update);
            return true;
        }

        public void SetToSetupPose()
        {
            _skeleton.SetupPose();
            _skeleton.UpdateWorldTransform(S43.Physics.Reset);
        }

        public void Update(float deltaSeconds)
        {
            var dt = MathF.Max(0f, deltaSeconds);
            _state.Update(dt);
            _state.Apply(_skeleton);
            _skeleton.Update(dt);
            _skeleton.UpdateWorldTransform(S43.Physics.Update);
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

            var skelColor = _skeleton.GetColor();
            var baseR = skelColor.r * tint.Rf;
            var baseG = skelColor.g * tint.Gf;
            var baseB = skelColor.b * tint.Bf;
            var baseA = skelColor.a * tint.Af * Math.Clamp(opacity, 0f, 1f);
            if (baseA <= 0.001f)
                return;

            var drawOrder = _skeleton.DrawOrder.AppliedPose;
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

                var slotPose = slot.AppliedPose;
                var attachment = slotPose.Attachment;
                if (attachment is null)
                {
                    _clipper.ClipEnd(slot);
                    continue;
                }

                if (attachment is S43.ClippingAttachment clip)
                {
                    _clipper.ClipStart(_skeleton, slot, clip);
                    continue;
                }

                S43.TextureRegion? texRegion;
                float[] uvs;
                int[] triangles;
                int triangleCount;
                int worldVertFloats;
                S43.Color32F attachColor;

                if (attachment is S43.RegionAttachment region)
                {
                    var seqIdx = region.Sequence.ResolveIndex(slotPose);
                    texRegion = region.Sequence.GetRegion(seqIdx);
                    if (texRegion is null)
                    {
                        _clipper.ClipEnd(slot);
                        continue;
                    }
                    uvs = region.Sequence.GetUVs(seqIdx);
                    var offsets = region.Sequence.GetOffsets(seqIdx);
                    worldVertFloats = 8;
                    var scratch = builder.EnsureWorldVertexScratch(worldVertFloats);
                    region.ComputeWorldVertices(slot, offsets, scratch, 0, 2);
                    triangles = QuadTriangles;
                    triangleCount = 6;
                    attachColor = region.GetColor();
                }
                else if (attachment is S43.MeshAttachment mesh)
                {
                    var seqIdx = mesh.Sequence.ResolveIndex(slotPose);
                    texRegion = mesh.Sequence.GetRegion(seqIdx);
                    if (texRegion is null)
                    {
                        _clipper.ClipEnd(slot);
                        continue;
                    }
                    uvs = mesh.Sequence.GetUVs(seqIdx);
                    worldVertFloats = mesh.WorldVerticesLength;
                    var scratch = builder.EnsureWorldVertexScratch(worldVertFloats);
                    mesh.ComputeWorldVertices(_skeleton, slot, 0, worldVertFloats, scratch, 0, 2);
                    triangles = mesh.Triangles;
                    triangleCount = triangles.Length;
                    attachColor = mesh.GetColor();
                }
                else
                {
                    _clipper.ClipEnd(slot);
                    continue;
                }

                if (texRegion is not S43.AtlasRegion atlasRegion ||
                    atlasRegion.page?.rendererObject is not PageBinding binding ||
                    binding.TextureId == 0UL)
                {
                    _clipper.ClipEnd(slot);
                    continue;
                }

                var slotColor = slotPose.GetColor();
                var a = baseA * slotColor.a * attachColor.a;
                if (a <= 0.0005f)
                {
                    _clipper.ClipEnd(slot);
                    continue;
                }

                var blendMode = MapBlendMode(slot.Data.BlendMode);
                var pma = binding.PremultipliedAlpha;
                var flags = pma ? EgoMeshFlags.PremultipliedAlpha : EgoMeshFlags.None;

                float r = Math.Clamp(baseR * slotColor.r * attachColor.r, 0f, 1f);
                float g = Math.Clamp(baseG * slotColor.g * attachColor.g, 0f, 1f);
                float b = Math.Clamp(baseB * slotColor.b * attachColor.b, 0f, 1f);
                float outA = Math.Clamp(a, 0f, 1f);

                if (pma)
                {
                    r *= outA;
                    g *= outA;
                    b *= outA;
                }

                var lightColor = EgoColor.FromFloats(r, g, b, outA);
                var darkColor = default(EgoColor);
                if (slotPose.HasDarkColor && slotPose.GetDarkColor() is { } dc)
                {
                    flags |= EgoMeshFlags.TwoColorTint;
                    darkColor = EgoColor.FromFloats(
                        Math.Clamp(dc.r, 0f, 1f),
                        Math.Clamp(dc.g, 0f, 1f),
                        Math.Clamp(dc.b, 0f, 1f),
                        1.0f);
                }

                var worldBuf = builder.EnsureWorldVertexScratch(worldVertFloats);
                if (_clipper.IsClipping)
                {
                    if (_clipper.ClipTriangles(worldBuf, triangles, triangleCount, uvs))
                    {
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

        private static EgoBlendMode MapBlendMode(S43.BlendMode mode) => mode switch
        {
            S43.BlendMode.Additive => EgoBlendMode.Additive,
            S43.BlendMode.Multiply => EgoBlendMode.Multiply,
            S43.BlendMode.Screen => EgoBlendMode.Screen,
            _ => EgoBlendMode.Normal,
        };
    }
}
