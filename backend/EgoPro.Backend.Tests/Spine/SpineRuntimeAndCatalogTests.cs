using System.Text;
using EgoGui.Core;
using EgoGui.Spine;
using EgoPro.Backend.Spine;
using Xunit;
using Xunit.Abstractions;

namespace EgoPro.Backend.Tests.Spine;

public sealed class SpineRuntimeAndCatalogTests
{
    private readonly ITestOutputHelper _output;

    public SpineRuntimeAndCatalogTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private const string MinimalAtlas = """

        dummy.png
        size:64,64
        filter:Linear,Linear
        pma:true
        card_body
          bounds:0,0,64,64
        """;

    private static string BuildMinimalJson(string version) => $$"""
        {
          "skeleton": {
            "hash": "egopro-original-test",
            "spine": "{{version}}",
            "x": -32,
            "y": -32,
            "width": 64,
            "height": 64
          },
          "bones": [
            { "name": "root" }
          ],
          "slots": [
            { "name": "body", "bone": "root", "attachment": "card_body" }
          ],
          "skins": [
            {
              "name": "default",
              "attachments": {
                "body": {
                  "card_body": { "x": 0, "y": 0, "width": 64, "height": 64 }
                }
              }
            }
          ],
          "animations": {
            "animation": {
              "bones": {
                "root": {
                  "rotate": [
                    { "time": 0, "value": 0 },
                    { "time": 0.5, "value": 15 }
                  ]
                }
              }
            }
          }
        }
        """;

    [Theory]
    [InlineData("4.3.12", SpineRuntimeVersion.V43)]
    [InlineData("4.2.22", SpineRuntimeVersion.V42)]
    public void Router_LoadsBoth43And42AndEmitsEgoGuiTexturedMesh(string version, SpineRuntimeVersion expectedRuntime)
    {
        var jsonBytes = Encoding.UTF8.GetBytes(BuildMinimalJson(version));
        var detected = SpineVersionDetector.Detect(jsonBytes, isBinary: false, out var rawVersion);
        Assert.Equal(expectedRuntime, detected);
        Assert.Equal(version, rawVersion);

        using var asset = SpineRuntimeRouter.Shared.LoadFromMemory(
            "original_test_" + version,
            jsonBytes,
            isBinary: false,
            MinimalAtlas,
            new NullSpineTextureResolver());

        Assert.Equal(expectedRuntime, asset.RuntimeVersion);
        Assert.True(asset.AnyPagePremultipliedAlpha);
        Assert.Contains("animation", asset.AnimationNames);

        var instance = asset.CreateInstance();
        Assert.True(instance.SetAnimation(0, "animation", loop: true));
        instance.Update(0.25f);

        // Verify direct EgoGui integration (UiNodeKind.CustomDraw -> EgoDrawCmdKind.TexturedMesh)
        var ui = new EgoUi();
        ui.DrawBuffer.EmitTessellatedMesh = false;
        ui.BeginFrame(new EgoInputFrame
        {
            ViewportSize = new EgoVec2(800f, 600f),
            DeltaTime = 0.016f,
        });

        using (ui.Div("stage").Size(400f, 300f))
        {
            ui.Spine("hero", instance, EgoSpineDrawOptions.Default).Size(400f, 300f);
        }

        var status = ui.EndFrame();
        Assert.Equal(EgoFrameStatus.Active, status);

        var meshCmdCount = 0;
        var totalVerts = 0;
        var totalIndices = 0;
        foreach (ref readonly var cmd in ui.DrawBuffer.Commands)
        {
            if (cmd.Kind == EgoDrawCmdKind.TexturedMesh)
            {
                meshCmdCount++;
                totalVerts += cmd.MeshVertexCount;
                totalIndices += cmd.MeshIndexCount;
                Assert.True((cmd.MeshFlags & EgoMeshFlags.PremultipliedAlpha) != 0);
                Assert.NotEqual(0UL, cmd.TextureId);
            }
        }

        Assert.Equal(1, meshCmdCount);
        Assert.Equal(4, totalVerts);
        Assert.Equal(6, totalIndices);
    }

    [Fact]
    public void SpineTomlParser_ParsesArrayOfTablesAndKeyedTables()
    {
        const string toml = """
            [[spine]]
            id = 90000001
            skeleton = "90000001/P0001.json"
            atlas = "90000001/P0001.atlas"

            [spine.img]
            "P0001.png" = "90000001/P0001.webp"
            "P0001_2.png" = "90000001/P0001_2.webp"

            [spine.90000002]
            skeleton = "90000002/P0002.skel"
            atlas = "90000002/P0002.atlas"
            animation = "idle"

            [spine.90000002.img]
            "P0002.png" = "90000002/P0002.webp"
            """;

        var list = SpineTomlParser.Parse(toml, @"C:\fake\textures\spine");
        Assert.Equal(2, list.Count);

        Assert.Equal("90000001", list[0].Key);
        Assert.Equal(90000001, list[0].CardId);
        Assert.False(list[0].IsBinary);
        Assert.Equal(2, list[0].ImageRemap.Count);
        Assert.Equal("90000001/P0001.webp", list[0].ImageRemap["P0001.png"]);

        Assert.Equal("90000002", list[1].Key);
        Assert.Equal(90000002, list[1].CardId);
        Assert.True(list[1].IsBinary);
        Assert.Equal("idle", list[1].PreferredAnimation);
    }

    [Fact]
    public void LocalExternalYgoPro3Spine_FullBatchHeadlessSmokeTest()
    {
        var externalRoot = FindLocalExternalSpineRoot();
        if (externalRoot is null)
        {
            _output.WriteLine("SKIP: .external/YGOPro3_Spine not present in this environment (BYOD external test pack).");
            return;
        }

        var catalog = new SpineAssetCatalog();
        var loadedCount = catalog.ScanRoot(externalRoot);
        _output.WriteLine($"Scanned external BYOD Spine pack: {loadedCount} descriptors.");
        Assert.True(loadedCount >= 100, $"Expected external Spine pack entries, got {loadedCount}");

        var builder = new EgoSpineMeshBuilder();
        var targetRect = new EgoRect(0f, 0f, 1280f, 720f);
        var v42Count = 0;
        var v43Count = 0;
        var totalResolvedPages = 0;
        var failures = new List<string>();

        foreach (var desc in catalog.Entries)
        {
            try
            {
                var resolver = new FileVerifyingTextureResolver(desc);
                using var asset = SpineRuntimeRouter.Shared.LoadFromFiles(
                    desc.SkeletonPath,
                    desc.AtlasPath,
                    resolver,
                    new SpineLoadOptions(Scale: desc.Scale, ImageRemap: desc.ImageRemap));

                if (asset.RuntimeVersion == SpineRuntimeVersion.V42) v42Count++;
                else if (asset.RuntimeVersion == SpineRuntimeVersion.V43) v43Count++;

                totalResolvedPages += resolver.ResolvedFiles;
                if (resolver.MissingPages.Count > 0)
                {
                    failures.Add($"{desc.Key}: missing pages [{string.Join(", ", resolver.MissingPages)}]");
                    continue;
                }

                var instance = asset.CreateInstance();
                var anim = instance.ResolveDefaultAnimationName(desc.PreferredAnimation);
                if (anim is not null)
                    instance.SetAnimation(0, anim, loop: false);

                for (var f = 0; f < 5; f++)
                    instance.Update(1f / 30f);

                var transform = SpineFitLayout.ComputeTransform(targetRect, asset.SetupBounds, EgoSpineFitMode.Contain);
                builder.BeginFrame();
                instance.EmitMesh(builder, in transform, opacity: 1.0f, EgoColor.White);

                if (builder.VertexCount <= 0 || builder.IndexCount <= 0)
                {
                    // Some animations start faded in at t=0; advance slightly further before failing
                    instance.Update(0.5f);
                    builder.BeginFrame();
                    instance.EmitMesh(builder, in transform, opacity: 1.0f, EgoColor.White);
                }

                if (builder.VertexCount <= 0 || builder.IndexCount <= 0)
                    failures.Add($"{desc.Key}: emitted 0 vertices/indices after animation update");
            }
            catch (Exception ex)
            {
                failures.Add($"{desc.Key}: {ex.GetType().Name}: {ex.Message}");
            }
        }

        _output.WriteLine($"Completed {catalog.Count} skeletons: V42={v42Count}, V43={v43Count}, ResolvedPages={totalResolvedPages}, Failures={failures.Count}");
        if (failures.Count > 0)
        {
            foreach (var f in failures.Take(20))
                _output.WriteLine("FAIL: " + f);
        }

        Assert.Empty(failures);
    }

    private static string? FindLocalExternalSpineRoot()
    {
        var cur = Directory.GetCurrentDirectory();
        for (var i = 0; i < 8 && !string.IsNullOrWhiteSpace(cur); i++)
        {
            var candidate = Path.Combine(cur, ".external", "YGOPro3_Spine");
            if (Directory.Exists(candidate))
                return candidate;
            cur = Directory.GetParent(cur)?.FullName;
        }
        return null;
    }

    private sealed class FileVerifyingTextureResolver(SpineAssetDescriptor descriptor) : ISpineTextureResolver
    {
        private ulong _nextId = 1;
        public int ResolvedFiles { get; private set; }
        public List<string> MissingPages { get; } = [];

        public bool TryResolvePage(
            string atlasPageName,
            bool atlasDeclaredPma,
            IReadOnlyDictionary<string, string>? imageRemap,
            out SpinePageTextureInfo info)
        {
            var resolvedPath = descriptor.ResolveImageFilePath(atlasPageName);
            if (resolvedPath is null || !File.Exists(resolvedPath))
            {
                MissingPages.Add(atlasPageName);
                info = default;
                return false;
            }

            ResolvedFiles++;
            info = new SpinePageTextureInfo(_nextId++, 1024, 1024, atlasDeclaredPma);
            return true;
        }

        public void ReleaseTexture(ulong textureId)
        {
        }
    }
}
