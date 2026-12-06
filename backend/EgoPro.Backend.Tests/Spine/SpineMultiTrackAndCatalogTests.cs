using System.Text;
using EgoGui.Core;
using EgoGui.Spine;
using EgoPro.Backend;
using EgoPro.Backend.Spine;
using Xunit;

namespace EgoPro.Backend.Tests.Spine;

public sealed class SpineMultiTrackAndCatalogTests
{
    private const string MinimalAtlas = """

        dummy.png
        size:64,64
        filter:Linear,Linear
        pma:true
        card_body
          bounds:0,0,64,64
        """;

    private static string BuildMultiTrackJson(string version) => $$"""
        {
          "skeleton": {
            "hash": "egopro-multitrack-test",
            "spine": "{{version}}",
            "x": -32,
            "y": -32,
            "width": 64,
            "height": 64
          },
          "bones": [
            { "name": "root" },
            { "name": "face", "parent": "root" },
            { "name": "mouth", "parent": "face" }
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
            "idle": {
              "bones": {
                "root": { "rotate": [ { "time": 0, "value": 0 }, { "time": 1.0, "value": 4 } ] }
              }
            },
            "expr_happy": {
              "bones": {
                "face": { "rotate": [ { "time": 0, "value": 5 }, { "time": 0.4, "value": 8 } ] }
              }
            },
            "face_blush": {
              "bones": {
                "face": { "rotate": [ { "time": 0, "value": -6 } ] }
              }
            },
            "attack": {
              "bones": {
                "root": { "rotate": [ { "time": 0, "value": 0 }, { "time": 0.25, "value": 24 } ] }
              }
            },
            "talk": {
              "bones": {
                "mouth": { "rotate": [ { "time": 0, "value": 0 }, { "time": 0.15, "value": 12 } ] }
              }
            }
          }
        }
        """;

    [Theory]
    [InlineData("4.3.12", SpineRuntimeVersion.V43)]
    [InlineData("4.2.22", SpineRuntimeVersion.V42)]
    public void VnPortraitController_DrivesFourTracksAndFocusSpotlight_OnBoth43And42(
        string version,
        SpineRuntimeVersion expectedRuntime)
    {
        var bytes = Encoding.UTF8.GetBytes(BuildMultiTrackJson(version));
        using var asset = SpineRuntimeRouter.Shared.LoadFromMemory(
            "vn_test_" + version,
            bytes,
            isBinary: false,
            MinimalAtlas,
            new NullSpineTextureResolver());

        Assert.Equal(expectedRuntime, asset.RuntimeVersion);

        var inst = asset.CreateInstance();
        var director = new SpineVnPortraitController();
        director.Attach(inst, initialBaseAnim: "idle", initialExpression: "normal", fadeInFrom: 0f);

        Assert.Equal("idle", director.ActiveBaseAnimation);
        Assert.Null(director.ActiveExpressionAnimation);

        // Apply expression + one-shot gesture on Tracks 1 & 2
        director.ApplyCue(baseAnim: null, expression: "smile", gestureAnim: "attack", skinName: null, mixDuration: 0.18f);
        Assert.Equal("expr_happy", director.ActiveExpressionAnimation);
        Assert.Equal("attack", director.ActiveGestureAnimation);

        // Activate Track 3 lip-sync while focused & typing
        director.SetSpeakingState(isTypingSpeech: true, isFocusedSpeaker: true);
        Assert.True(director.IsLipSyncActive);

        for (var i = 0; i < 20; i++)
            director.Update(0.03f);

        Assert.True(director.Opacity > 0.9f);
        Assert.True(director.FocusBrightness > 0.95f);

        // Switch expression via semantic alias ("shy" -> "face_blush")
        director.ApplyCue(null, "shy");
        Assert.Equal("face_blush", director.ActiveExpressionAnimation);

        // Return to neutral clears Track 1 cleanly; unfocused dims spotlight & stops Track 3 lip-sync
        director.ApplyCue(null, "normal");
        Assert.Null(director.ActiveExpressionAnimation);

        director.SetSpeakingState(isTypingSpeech: false, isFocusedSpeaker: false);
        Assert.False(director.IsLipSyncActive);

        for (var i = 0; i < 30; i++)
            director.Update(0.03f);

        Assert.True(director.FocusBrightness < 0.65f, $"Expected dimmed focus brightness < 0.65, got {director.FocusBrightness}");

        // Verify EgoSpineDrawer renders valid textured meshes with ComputeFocusTint()
        var drawer = new EgoSpineDrawer
        {
            Instance = inst,
            Options = EgoSpineDrawOptions.Default with { Tint = director.ComputeFocusTint() },
        };
        var buf = new EgoDrawBuffer();
        drawer.EmitDrawCommands(buf, new EgoRect(0f, 0f, 360f, 480f), director.Opacity, zIndex: 120);
        Assert.True(drawer.LastVertexCount >= 4);
        Assert.True(drawer.LastIndexCount >= 6);
    }

    [Fact]
    public void SemanticAnimations_ResolvesExpressionsAliasesAndActions()
    {
        string[] clips = ["idle", "expr_happy", "em_angry", "act_strike", "animation2", "lipsync"];

        Assert.Null(SpineSemanticAnimations.ResolveExpression(clips, "normal"));
        Assert.Equal("expr_happy", SpineSemanticAnimations.ResolveExpression(clips, "joy"));
        Assert.Equal("em_angry", SpineSemanticAnimations.ResolveExpression(clips, "mad"));
        Assert.Null(SpineSemanticAnimations.ResolveExpression(clips, "unknown_mood"));

        Assert.Equal("act_strike", SpineSemanticAnimations.ResolveAction(clips, "attack", "idle"));
        Assert.Equal("animation2", SpineSemanticAnimations.ResolveAction(clips, "effect", "idle"));
        Assert.Equal("lipsync", SpineSemanticAnimations.ResolveAction(clips, "talk", "idle"));
    }

    [Fact]
    public void SpineAssetCatalog_DiscoversModAndCharacterFolders_AndResolvesCharacterFallback()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "EgoPro_SpineM4M5_" + Guid.NewGuid().ToString("N"));
        try
        {
            var modCharDir = Path.Combine(tempRoot, "mods", "starlight_pack", "assets", "spine", "characters", "chara_starlight");
            var cardDir = Path.Combine(tempRoot, "textures", "spine", "90000001");
            Directory.CreateDirectory(modCharDir);
            Directory.CreateDirectory(cardDir);

            File.WriteAllText(Path.Combine(modCharDir, "star.json"), BuildMultiTrackJson("4.3.12"));
            File.WriteAllText(Path.Combine(modCharDir, "star.atlas"), MinimalAtlas);

            File.WriteAllText(Path.Combine(cardDir, "card.json"), BuildMultiTrackJson("4.2.22"));
            File.WriteAllText(Path.Combine(cardDir, "card.atlas"), MinimalAtlas);

            var catalog = new SpineAssetCatalog();
            var count = catalog.ScanRoot(tempRoot);

            Assert.True(count >= 2);
            // Prefix match: "starlight" -> "chara_starlight" discovered inside mods/<id>/assets/spine/characters/
            Assert.True(catalog.TryGetByCharacterKey("starlight", 0, out var charDesc));
            Assert.Equal("chara_starlight", charDesc!.Key);

            // Card fallback: character without dedicated Spine falls back to its bound PrimaryCardCode (90000001)
            Assert.True(catalog.TryGetByCharacterKey("bound_spirit", 90000001, out var fallbackDesc));
            Assert.Equal(90000001, fallbackDesc!.CardId);
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    [Fact]
    public void LauncherUserSettings_PersistsSpine3DBoardEnabled()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "EgoPro_SetSpine_" + Guid.NewGuid().ToString("N"));
        try
        {
            var s = new LauncherUserSettings { Spine3DBoardEnabled = false };
            s.Save(tempDir);

            var reloaded = LauncherUserSettings.Load(tempDir);
            Assert.False(reloaded.Spine3DBoardEnabled);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }
}
