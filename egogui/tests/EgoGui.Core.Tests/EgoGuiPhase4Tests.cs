using System.Text;
using EgoGui.Core;
using EgoGui.Native;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed unsafe class EgoGuiPhase4Tests
{
    [Fact]
    public void NativeC99Abi_Lifecycle_Utf8Widgets_Hooks_And_DrawBufferPointers_WorkCleanly()
    {
        Assert.Equal(0x00010000u, EgoGuiNativeApi.AbiVersion);

        var ctx = EgoGuiNativeApi.Create();
        Assert.NotEqual(nint.Zero, ctx);

        try
        {
            var f1 = new EgoCInputFrame { ViewportWidth = 800f, ViewportHeight = 600f, DeltaTime = 1f / 60f, DpiScale = 1f };
            var v1 = RunNativeFrame(ctx, f1, increment: false, out var view1);
            Assert.Equal(10, v1);
            Assert.True(view1.VertexCount > 0);
            Assert.True(view1.IndexCount > 0);
            Assert.True(view1.BatchCount > 0);
            Assert.True(view1.Vertices != null);

            // Second frame increments C ABI React Hook state & preserves across frames
            var v2 = RunNativeFrame(ctx, f1, increment: true, out _);
            Assert.Equal(11, v2);
        }
        finally
        {
            EgoGuiNativeApi.Destroy(ctx);
        }
    }

    private static int RunNativeFrame(nint ctx, in EgoCInputFrame input, bool increment, out EgoCDrawBufferView view)
    {
        var idPanel = "root_card"u8;
        var idBtn = "btn_inc"u8;
        var lblBtn = "增加计数"u8;
        var idLbl = "lbl_cnt"u8;

        var desc = new EgoCBoxDesc
        {
            Display = 0,
            FlexDirection = 0,
            Width = 360f,
            Height = 64f,
            Gap = 10f,
            Padding = 10f,
            Radius = 8f,
            ChamferTopRight = 10f,
            BackgroundRgba = EgoColor.FromHex("#1F2A3F").PackedRgba,
        };

        var localInput = input;
        EgoGuiNativeApi.BeginFrame(ctx, &localInput);
        fixed (byte* pPanel = idPanel)
        fixed (byte* pBtn = idBtn)
        fixed (byte* pLblBtn = lblBtn)
        fixed (byte* pLbl = idLbl)
        {
            EgoGuiNativeApi.BoxOpen(ctx, pPanel, idPanel.Length, &desc);
            var cur = EgoGuiNativeApi.UseStateI32(ctx, initial: 10, setValue: 0, shouldSet: 0);
            if (increment)
                cur = EgoGuiNativeApi.UseStateI32(ctx, initial: 10, setValue: cur + 1, shouldSet: 1);

            var txtBytes = Encoding.UTF8.GetBytes($"Count={cur}");
            fixed (byte* pTxt = txtBytes)
                EgoGuiNativeApi.LabelUtf8(ctx, pLbl, idLbl.Length, pTxt, txtBytes.Length, 16f, EgoColor.White.PackedRgba, 1);

            _ = EgoGuiNativeApi.ButtonUtf8(ctx, pBtn, idBtn.Length, pLblBtn, lblBtn.Length);
            EgoGuiNativeApi.BoxClose(ctx);

            EgoCDrawBufferView outView = default;
            EgoGuiNativeApi.EndFrame(ctx, &outView);
            view = outView;
            return cur;
        }
    }
}
