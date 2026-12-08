using EgoGui.Core;
using EgoGui.Widgets;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class EgoCodeEditorAndModernWidgetsTests
{
    // =========================================================================
    // 1. Syntax Highlighters
    // =========================================================================

    [Fact]
    public void SyntaxHighlighters_TokenizeEraScriptEraConfigCSharpLuaAndJson()
    {
        var tokens = new List<EgoSyntaxToken>();
        var state = 0;

        // EraScript: @EVENT directive, speaker, ${interp}, comment
        var eraHl = EgoSyntaxHighlighters.Get(EgoSyntaxLanguage.EraScript);
        tokens.Clear();
        state = eraHl.TokenizeLine("@EVENT \"duel_talk\" // comment", state, tokens);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Directive);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.String);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Comment);

        tokens.Clear();
        state = eraHl.TokenizeLine("  aria.excited: HP=${duel.self_lp}!", state, tokens);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Speaker);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Interpolation);

        // EraConfig: chara block + hex color
        var ercHl = EgoSyntaxHighlighters.Get(EgoSyntaxLanguage.EraConfig);
        state = 0;
        tokens.Clear();
        state = ercHl.TokenizeLine("chara starlight_aria {", state, tokens);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Keyword);
        tokens.Clear();
        state = ercHl.TokenizeLine("  color = #38BDF8", state, tokens);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Property);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Interpolation);

        // C#: multi-line block comment state propagates across lines
        var csHl = EgoSyntaxHighlighters.Get(EgoSyntaxLanguage.CSharp);
        state = 0;
        tokens.Clear();
        state = csHl.TokenizeLine("/* start block", state, tokens);
        Assert.Equal(1, state);
        Assert.Single(tokens);
        Assert.Equal(EgoTokenKind.Comment, tokens[0].Kind);
        tokens.Clear();
        state = csHl.TokenizeLine("still comment */ public int x = 42;", state, tokens);
        Assert.Equal(0, state);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Keyword);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Number);

        // Lua & JSON
        var luaHl = EgoSyntaxHighlighters.Get(EgoSyntaxLanguage.Lua);
        state = 0;
        tokens.Clear();
        state = luaHl.TokenizeLine("local function foo(x) return x + 1 end", state, tokens);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Keyword);

        var jsonHl = EgoSyntaxHighlighters.Get(EgoSyntaxLanguage.Json);
        state = 0;
        tokens.Clear();
        state = jsonHl.TokenizeLine("  \"title\": \"EgoPro\", \"count\": 3, \"enabled\": true", state, tokens);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Property);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.String);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Number);
        Assert.Contains(tokens, t => t.Kind == EgoTokenKind.Keyword);
    }

    // =========================================================================
    // 2. CodeMirror-Class EgoCodeEditor Tests
    // =========================================================================

    [Fact]
    public void CodeEditor_EditingCommands_IndentCommentDuplicateMoveUndoRedo_WorkEndToEnd()
    {
        var ui = new EgoUi();
        var clip = new InMemoryClipboard();
        ui.Clipboard = clip;
        var st = new EgoCodeEditorState();
        var opts = new EgoCodeEditorOptions { Language = EgoSyntaxLanguage.EraScript, TabSize = 2 };
        string code = "line1\nline2\nline3";

        void FocusEditor()
        {
            // Render once to compute layout rect, then click inside canvas to focus
            ui.BeginFrame(EgoInputFrame.Create(800f, 500f, 0.016f));
            EgoCodeEditor.Render(ui, "ed", st, ref code, 760f, 440f, opts);
            ui.EndFrame();

            var canvasId = EgoId.Root.Combine("ed").Combine("__code_canvas");
            ui.SetFocus(canvasId);
        }

        void Press(EgoKey key, EgoKeyModifiers mods = EgoKeyModifiers.None, char typed = '\0')
        {
            var inp = EgoInputFrame.Create(800f, 500f, 0.05f);
            inp.PressedKey = key;
            inp.Modifiers = mods;
            inp.TypedChar = typed;
            ui.BeginFrame(inp);
            EgoCodeEditor.Render(ui, "ed", st, ref code, 760f, 440f, opts);
            ui.EndFrame();
        }

        FocusEditor();

        // 1. Ctrl+D duplicate first line
        st.CaretOffset = 2;
        st.SelectionAnchor = 2;
        Press(EgoKey.D, EgoKeyModifiers.Ctrl);
        Assert.Equal("line1\nline1\nline2\nline3", code);

        // 2. Ctrl+Z Undo restores original
        Press(EgoKey.Z, EgoKeyModifiers.Ctrl);
        Assert.Equal("line1\nline2\nline3", code);

        // 3. Ctrl+Y Redo re-applies
        Press(EgoKey.Y, EgoKeyModifiers.Ctrl);
        Assert.Equal("line1\nline1\nline2\nline3", code);

        // Undo back to 3 lines
        Press(EgoKey.Z, EgoKeyModifiers.Ctrl);
        Assert.Equal("line1\nline2\nline3", code);

        // 4. Ctrl+/ toggles line comment on line 1
        st.CaretOffset = 0;
        st.SelectionAnchor = 0;
        Press(EgoKey.Slash, EgoKeyModifiers.Ctrl);
        Assert.StartsWith("// line1", code);

        // Toggle comment off again
        Press(EgoKey.Slash, EgoKeyModifiers.Ctrl);
        Assert.Equal("line1\nline2\nline3", code);

        // 5. Alt+Down moves line 1 down past line 2
        st.CaretOffset = 0;
        st.SelectionAnchor = 0;
        Press(EgoKey.Down, EgoKeyModifiers.Alt);
        Assert.Equal("line2\nline1\nline3", code);

        // 6. Select all + Tab indents all lines, Shift+Tab outdents them
        Press(EgoKey.A, EgoKeyModifiers.Ctrl);
        Assert.Equal(0, st.SelectionStart);
        Assert.Equal(code.Length, st.SelectionEnd);

        Press(EgoKey.Tab);
        Assert.Equal("  line2\n  line1\n  line3", code);

        Press(EgoKey.Tab, EgoKeyModifiers.Shift);
        Assert.Equal("line2\nline1\nline3", code);

        // 7. Ctrl+C copies selection to clipboard
        Press(EgoKey.A, EgoKeyModifiers.Ctrl);
        Press(EgoKey.C, EgoKeyModifiers.Ctrl);
        Assert.Equal("line2\nline1\nline3", clip.GetText());
    }

    [Fact]
    public void CodeEditor_AutoCloseBrackets_SmartEnter_FindReplace_Folding_And_Autocomplete()
    {
        var ui = new EgoUi();
        var st = new EgoCodeEditorState();
        var opts = new EgoCodeEditorOptions { Language = EgoSyntaxLanguage.EraScript, TabSize = 4 };
        string code = "@EVENT \"intro\"\n{\n    aria.smile: hello\n}\naria.smile: hello again";

        ui.BeginFrame(EgoInputFrame.Create(800f, 500f, 0.016f));
        EgoCodeEditor.Render(ui, "ed2", st, ref code, 760f, 440f, opts);
        ui.EndFrame();

        // Fold range detected for lines 1..3 (brace block)
        Assert.True(st.FoldRanges.ContainsKey(1), "Expected fold range on opening '{' line");
        int beforeVis = st.VisibleLines.Count;
        st.ToggleFold(1);
        Assert.True(st.VisibleLines.Count < beforeVis);
        st.UnfoldAll();
        Assert.Equal(beforeVis, st.VisibleLines.Count);

        // Find matches
        st.FindOpen = true;
        st.FindQuery = "hello";
        st.RefreshFindMatches(code);
        Assert.Equal(2, st.Matches.Count);

        // Diagnostics & GoToLine
        st.Diagnostics.Add(new EgoCodeDiagnostic(3, 5, 10, EgoCodeDiagnosticSeverity.Warning, "Test warning", "W001"));
        st.GoToLine(3);
        Assert.Equal(2, st.GetLineCol(st.CaretOffset).Line);

        // Auto-close brackets + Smart Enter inside `{|}`
        var canvasId = EgoId.Root.Combine("ed2").Combine("__code_canvas");
        ui.SetFocus(canvasId);
        code = "func() ";
        st.CaretOffset = code.Length;
        st.SelectionAnchor = code.Length;

        var inpBrace = EgoInputFrame.Create(800f, 500f, 0.05f);
        inpBrace.TypedChar = '{';
        ui.BeginFrame(inpBrace);
        EgoCodeEditor.Render(ui, "ed2", st, ref code, 760f, 440f, opts);
        ui.EndFrame();
        Assert.Equal("func() {}", code);
        Assert.Equal(8, st.CaretOffset); // caret placed between { and }

        var inpEnter = EgoInputFrame.Create(800f, 500f, 0.05f);
        inpEnter.PressedKey = EgoKey.Enter;
        ui.BeginFrame(inpEnter);
        EgoCodeEditor.Render(ui, "ed2", st, ref code, 760f, 440f, opts);
        ui.EndFrame();
        Assert.Equal("func() {\n    \n}", code);

        // Autocomplete trigger via Ctrl+Space & commit with Enter
        code = "@EV";
        st.CaretOffset = 3;
        st.SelectionAnchor = 3;
        var inpAc = EgoInputFrame.Create(800f, 500f, 0.05f);
        inpAc.PressedKey = EgoKey.Space;
        inpAc.Modifiers = EgoKeyModifiers.Ctrl;
        ui.BeginFrame(inpAc);
        EgoCodeEditor.Render(ui, "ed2", st, ref code, 760f, 440f, opts);
        ui.EndFrame();
        Assert.True(st.CompletionOpen);
        Assert.NotEmpty(st.CompletionItems);

        var inpAccept = EgoInputFrame.Create(800f, 500f, 0.05f);
        inpAccept.PressedKey = EgoKey.Enter;
        ui.BeginFrame(inpAccept);
        EgoCodeEditor.Render(ui, "ed2", st, ref code, 760f, 440f, opts);
        ui.EndFrame();
        Assert.False(st.CompletionOpen);
        Assert.Contains("@EVENT", code);
    }

    // =========================================================================
    // 3. Modern UI Widgets Suite
    // =========================================================================

    [Fact]
    public void ModernWidgets_AllElevenComponents_RenderAndInteractCleanly()
    {
        var ui = new EgoUi();

        bool paletteOpen = true;
        string paletteQuery = "scr";
        EgoCommandItem[] cmds =
        [
            new("open_script", "Open Script Editor", "Navigation", "Edit .erk files", "Ctrl+1"),
            new("open_chara", "Open Character DB", "Navigation", "Edit .erc files", "Ctrl+2"),
        ];

        EgoStepItem[] steps =
        [
            new("Profile", "Basic info"),
            new("Deck", "Cards & AI"),
            new("Publish", "Green build"),
        ];
        int activeStep = 1;

        EgoTimelineItem[] timeline =
        [
            new("Compile", "EraCompiler succeeded", "12:01", EgoStatusIntent.Success, "OK"),
            new("Deploy", "Ready for export", "12:02", EgoStatusIntent.Info, "STEP 2"),
        ];

        float rating = 3.5f;
        var tags = new List<string> { "voxel", "hd2d" };
        string[] tagSuggestions = ["spine", "erascript"];
        float[] spark = [12f, 18f, 15f, 24f, 32f, 29f, 41f];
        int activeSlide = 0;
        float knobVal = 50f;
        int sideIdx = 0;
        bool sideExpanded = true;
        EgoNavRailItem[] navItems =
        [
            new("home", "Home", "⌂"),
            new("scripts", "Scripts", "✎", BadgeCount: 3),
            new("mods", "Mods", "◈"),
        ];

        // Frame 1: Render all 11 modern widgets together
        ui.BeginFrame(EgoInputFrame.Create(1280f, 900f, 0.016f));
        using (ui.Column("showcase").Size(1200f, 860f).Gap(10f).Pad(10f))
        {
            EgoStepper.Render(ui, "st_1", steps, ref activeStep);
            EgoTimeline.Render(ui, "tl_1", timeline, width: 420f);
            EgoRating.Render(ui, "rt_1", ref rating, allowHalf: true);
            EgoTagInput.Render(ui, "tg_1", tags, "Add tag...", tagSuggestions);
            EgoToggleCard.Render(ui, "tc_1", "Hardcore Mode", "Enable advanced OCG triggers", selected: true, badge: "PRO");
            EgoStatCard.Render(ui, "sc_1", "Active Scripts", 42f, deltaText: "+12%", sparkline: spark, width: 240f);
            EgoCarousel.Render(ui, "cr_1", 3, ref activeSlide, 320f, 120f, (u, idx, w, h) =>
            {
                u.Label("slide_lbl", $"Slide #{idx + 1}").FontSize(14f).Color(EgoColor.White);
            });
            EgoRadialKnob.Render(ui, "kn_1", "Gain", ref knobVal, 0f, 100f, suffix: "%");
            EgoFileDropZone.Render(ui, "dz_1", "Drop .erc / .erk", "Drag files here", [".erc", ".erk"]);
            EgoCollapsibleSideNav.Render(ui, "sn_1", navItems, ref sideIdx, ref sideExpanded, height: 220f);
        }
        // Command Palette overlay
        string? activated = EgoCommandPalette.Render(ui, "cp_1", ref paletteOpen, ref paletteQuery, cmds);
        ui.EndFrame();

        Assert.Null(activated);
        Assert.True(paletteOpen);
        Assert.True(ui.DrawBuffer.Commands.Length > 40);

        // Frame 2: Press Escape to close Command Palette cleanly
        var esc = EgoInputFrame.Create(1280f, 900f, 0.016f);
        esc.PressedKey = EgoKey.Escape;
        ui.BeginFrame(esc);
        EgoCommandPalette.Render(ui, "cp_1", ref paletteOpen, ref paletteQuery, cmds);
        ui.EndFrame();
        Assert.False(paletteOpen);
    }

    private sealed class InMemoryClipboard : IEgoClipboard
    {
        private string _buf = string.Empty;
        public string GetText() => _buf;
        public void SetText(ReadOnlySpan<char> text) => _buf = text.IsEmpty ? string.Empty : text.ToString();
    }
}
