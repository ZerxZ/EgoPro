using EgoGui.Codegen;
using EgoGui.Core;
using EgoGui.Designer;
using EgoPro.Backend;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class EraGuiSandboxTests
{
    [Fact]
    public async Task VisualDesigner_To_EraScriptCodegen_CompilesAndRunsLiveInSandbox_And_FiresButtonClick()
    {
        // 1. Visually assemble a HUD in EgoGui.Designer
        var doc = new EgoDesignerDocument();
        doc.Blueprint.Name = "ModQuestBanner";
        var row = doc.AddFromPalette("row");
        doc.SetSelectedStyle("width", "420px");
        doc.SetSelectedStyle("height", "60px");
        var lbl = doc.AddFromPalette("span", "任务目标");
        doc.SetSelectedTextBinding("quest_title");
        var bar = doc.AddFromPalette("progress");
        var btn = doc.AddFromPalette("button", "领取奖励", onClick: "claim_reward");

        // 2. Generate sandbox-safe EraScript (.ers) code via EgoGui.Codegen
        var ersCode = doc.GetGeneratedCode(EgoCodegenTarget.EraScript);
        Assert.Contains("export function render_mod_quest_banner(ui, props, handlers)", ersCode);

        // 3. Compile & load the generated .ers module inside zero-Lua-stdlib EraRuntime sandbox!
        var sandbox = new EraGuiSandboxHost();
        var module = await sandbox.LoadScriptModuleAsync(ersCode, "mods/quest/banner.gen.ers");

        // 4. Execute across 3 frames driving a real EgoUi DOD Arena and click the generated button!
        var ui = new EgoUi();
        var props = new Dictionary<string, object?>
        {
            ["quest_title"] = "星芒试炼完成",
            ["lp_ratio"] = 0.9f,
        };
        var firedEvents = new List<string>();
        var handlers = new[] { "claim_reward" };

        async Task RunFrame(EgoInputFrame input)
        {
            ui.BeginFrame(input);
            await sandbox.RenderModuleAsync(ui, module, "render_mod_quest_banner", props, ev => firedEvents.Add(ev), handlers);
            ui.EndFrame();
        }

        // Frame 1: initial layout
        var f1 = EgoInputFrame.Create(1280f, 720f);
        await RunFrame(f1);

        var rootId = EgoId.Root.Combine(doc.Blueprint.Root.Id);
        var rowId = rootId.Combine(row.Id);
        var btnRect = ui.GetLastRect(rowId.Combine(btn.Id));
        Assert.False(btnRect.IsEmpty, "EraScript-rendered button should have a valid resolved layout rect.");
        Assert.Empty(firedEvents);

        // Frame 2: pointer press over the button rendered by EraScript
        var f2 = f1;
        f2.PointerPos = btnRect.Center;
        f2.PointerDown = true;
        f2.PointerPressed = true;
        await RunFrame(f2);

        // Frame 3: pointer release -> EraScript invokes handlers.claim_reward()!
        var f3 = f1;
        f3.PointerPos = btnRect.Center;
        f3.PointerReleased = true;
        await RunFrame(f3);

        Assert.Single(firedEvents);
        Assert.Equal("claim_reward", firedEvents[0]);
    }
}
