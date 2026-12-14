using System.Text;
using EgoGui.Core;
using EgoGui.Spine;
using EgoPro.Backend.Spine;
using Xunit;

namespace EgoPro.Backend.Tests.Spine;

public sealed class SpineRuntimeAndCatalogTests
{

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
}
