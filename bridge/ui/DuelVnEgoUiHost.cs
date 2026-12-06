using EgoGui.Core;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Lean <c>[Tool]</c> <see cref="Control"/> host for both Side Cut-ins and Full Interactive Gal/VN stage,
/// powered 100% by independent <c>C:\RiderProject\EgoGui</c> + pure <c>_Draw()</c> rendering.
/// </summary>
[Tool]
[GlobalClass]
public partial class DuelVnEgoUiHost : EgoGuiCanvasHost
{
	[Signal] public delegate void FavorChangedEventHandler(int totalFavor, int delta);
	[Signal] public delegate void VnActivityChangedEventHandler(bool active);

	private sealed record VnChoice(string Id, string Label);

	private const float CharsPerSec = 40f;

	private bool _editorPreviewSideCutin;
	private bool _editorPreviewFullVn;

	[Export]
	public bool EditorPreviewSideCutin
	{
		get => _editorPreviewSideCutin;
		set { _editorPreviewSideCutin = value; ApplyEditorPreview(); }
	}

	[Export]
	public bool EditorPreviewFullVn
	{
		get => _editorPreviewFullVn;
		set { _editorPreviewFullVn = value; ApplyEditorPreview(); }
	}

	private Script? _portraitCacheScript;

	// Side Cut-in state
	private bool _sideVisible;
	private float _sideTimer;
	private ulong _sideTexId;
	private string _sideSpeaker = "";
	private string _sideText = "";
	private string _sideFavorText = "";

	// Full Interactive VN state
	private bool _isVnActive;
	private bool _autoMode;
	private float _autoWaitTimer;
	private bool _typingActive;
	private float _typingElapsed;
	private string _speakerName = "艾莉娅";
	private string _fullText = "";
	private int _totalFavor = 50;
	private bool _awaitingChoice;
	private readonly List<VnChoice> _choices = [];
	private ulong _leftPortraitId;
	private ulong _rightPortraitId;
	private bool _leftActive = true;
	private bool _lastFrameHadContent;

	public override void _Ready()
	{
		if (!Engine.IsEditorHint())
			_portraitCacheScript = ResourceLoader.Load<Script>("res://frontend/vn/portrait_cache.gd");
		RenderCallback = RenderVnUi;
		if (Engine.IsEditorHint())
			ApplyEditorPreview();
		base._Ready();
	}

	private void ApplyEditorPreview()
	{
		if (!Engine.IsEditorHint()) return;
		_isVnActive = _editorPreviewFullVn;
		_sideVisible = !_editorPreviewFullVn && _editorPreviewSideCutin;
		_sideTimer = 999f;
		_sideSpeaker = "✦ 艾莉娅";
		_sideText = "编辑器实时预览：侧边角色口上演出框（EgoGui _Draw 渲染）";
		_sideFavorText = "♥ 50 (+5)";
		_speakerName = "艾莉娅";
		_fullText = "编辑器实时预览：全屏 Gal/VN 对话舞台，支持打字机、立绘切换与分支选项。";
		_typingActive = false;
		RequestEditorPreviewRefresh();
	}

	public bool is_vn_active() => _isVnActive;

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		if (_sideVisible)
		{
			_sideTimer -= dt;
			if (_sideTimer <= 0f) _sideVisible = false;
		}

		if (_isVnActive)
		{
			if (_typingActive)
			{
				_typingElapsed += dt;
				if ((int)(_typingElapsed * CharsPerSec) >= _fullText.Length)
				{
					_typingActive = false;
					_autoWaitTimer = 1.6f;
				}
			}
			else if (_autoMode && !_awaitingChoice)
			{
				_autoWaitTimer -= dt;
				if (_autoWaitTimer <= 0f)
					AdvanceOrFinishTyping();
			}
		}

		bool hasContent = _isVnActive || _sideVisible;
		if (!Engine.IsEditorHint() && !hasContent)
		{
			if (_lastFrameHadContent)
			{
				_lastFrameHadContent = false;
				base._Process(delta);
			}
			return;
		}

		_lastFrameHadContent = hasContent;
		base._Process(delta);
	}

	public override void _Input(InputEvent @event)
	{
		if (_isVnActive && @event is InputEventKey key && key.Pressed && !key.Echo)
		{
			if (key.Keycode == Key.Escape)
			{
				SkipVn();
				GetViewport().SetInputAsHandled();
				return;
			}
			if (_awaitingChoice)
			{
				int idx = key.Keycode switch
				{
					Key.Key1 => 0,
					Key.Key2 => 1,
					Key.Key3 => 2,
					Key.Key4 => 3,
					_ => -1,
				};
				if (idx >= 0 && idx < _choices.Count)
				{
					PickChoice(_choices[idx].Id);
					GetViewport().SetInputAsHandled();
					return;
				}
			}
			else if (key.Keycode is Key.Space or Key.Enter or Key.KpEnter)
			{
				AdvanceOrFinishTyping();
				GetViewport().SetInputAsHandled();
				return;
			}
		}

		base._Input(@event);
	}

	public void show_side_cutin(Godot.Collections.Dictionary payload)
	{
		string sk = ReadStr(payload, "speaker_key", "aria");
		string sname = ReadStr(payload, "speaker_name", "艾莉娅");
		string expr = ReadStr(payload, "expression", "normal");
		string txt = ReadStr(payload, "text", "");
		int deltaF = ReadInt(payload, "favor_delta", 0);
		int totalF = ReadInt(payload, "aria_favor", _totalFavor);

		_totalFavor = totalF;
		_sideTexId = ResolvePortraitId(sk, expr);
		_sideSpeaker = $"✦ {sname}";
		_sideText = txt;
		_sideFavorText = deltaF > 0 ? $"♥ {totalF} (+{deltaF})" : $"♥ {totalF}";
		_sideVisible = true;
		_sideTimer = 4.6f;

		if (deltaF != 0)
			EmitSignal(SignalName.FavorChanged, totalF, deltaF);
	}

	public void handle_era_view_event(string eventType, Godot.Collections.Dictionary payload)
	{
		switch (eventType)
		{
			case "era_vn_open":
				_isVnActive = true;
				_awaitingChoice = false;
				_choices.Clear();
				_sideVisible = false;
				EmitSignal(SignalName.VnActivityChanged, true);
				break;
			case "era_vn_line":
				_speakerName = ReadStr(payload, "speaker_name", "艾莉娅");
				_fullText = ReadStr(payload, "text", "");
				_typingActive = true;
				_typingElapsed = 0f;
				_awaitingChoice = false;
				_choices.Clear();
				string sk = ReadStr(payload, "speaker_key", "aria");
				string expr = ReadStr(payload, "expression", "normal");
				ulong pid = ResolvePortraitId(sk, expr);
				bool isRight = string.Equals(ReadStr(payload, "side", "left"), "right", StringComparison.OrdinalIgnoreCase);
				if (isRight) { _rightPortraitId = pid; _leftActive = false; }
				else { _leftPortraitId = pid; _leftActive = true; }
				int totalF = ReadInt(payload, "aria_favor", _totalFavor);
				int deltaF = ReadInt(payload, "favor_delta", 0);
				_totalFavor = totalF;
				if (deltaF != 0) EmitSignal(SignalName.FavorChanged, totalF, deltaF);
				break;
			case "era_vn_choice":
				_awaitingChoice = true;
				_choices.Clear();
				if (payload.ContainsKey("options") && payload["options"].VariantType == Variant.Type.Array)
				{
					foreach (Variant v in payload["options"].AsGodotArray())
					{
						if (v.VariantType != Variant.Type.Dictionary) continue;
						var d = v.AsGodotDictionary();
						if (d.ContainsKey("locked") && d["locked"].AsBool()) continue;
						_choices.Add(new VnChoice(ReadStr(d, "id", ""), ReadStr(d, "label", "")));
					}
				}
				break;
			case "era_vn_close":
				_isVnActive = false;
				_awaitingChoice = false;
				_choices.Clear();
				EmitSignal(SignalName.VnActivityChanged, false);
				break;
		}
	}

	private void RenderVnUi(EgoUi ui)
	{
		if (!_isVnActive)
		{
			if (_sideVisible) RenderSideCutin(ui);
			return;
		}

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;

		// Fullscreen translucent dimmer
		using (ui.Div("vn_backdrop")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(120)
			.Bg(EgoColor.FromRgba(6, 10, 18, 175)).CapturePointer())
		{
			if (_leftPortraitId != 0)
				ui.Image("left_portrait", _leftPortraitId).Size(320f, 440f);
			if (_rightPortraitId != 0 && !_leftActive)
				ui.Image("right_portrait", _rightPortraitId).Size(320f, 440f);
		}

		// Choice list (above dialogue box — styled with shared CyberPrimitives.SubmenuRow!)
		if (_awaitingChoice && _choices.Count > 0)
		{
			float cw = MathF.Min(580f, vpW - 100f);
			using (ui.Column("vn_choices")
				.Position(EgoPosition.Fixed).Inset(vpH * 0.32f, (vpW - cw) * 0.5f).Width(cw).Gap(10f).ZIndex(130))
			{
				for (int i = 0; i < _choices.Count; i++)
				{
					var ch = _choices[i];
					using (ui.Key(ch.Id))
					{
						if (CyberPrimitives.SubmenuRow(ui, "choice", $"{i + 1}. {ch.Label}", cw, 52f, rightHint: $"[{i + 1}]"))
						{
							PickChoice(ch.Id);
						}
					}
				}
			}
		}

		// Dialogue box (bottom — unified CyberTokens + CyanGlowDivider + TechCornerBrackets + ChamferSlashButton!)
		float bw = MathF.Min(1080f, vpW - 80f);
		const float bh = 196f;
		using (ui.Column("vn_dialogue_box")
			.Position(EgoPosition.Fixed).Inset(vpH - bh - 20f, (vpW - bw) * 0.5f).Size(bw, bh).Pad(0f).Gap(0f).ZIndex(125)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.5f, CyberTokens.SilverBorder).Chamfer(14f, 14f, 14f, 14f)
			.Shadow(0f, 14f, 32f, EgoColor.FromRgba(0, 0, 0, 225)).CapturePointer())
		{
			using (ui.Row("vn_hdr").Width(bw).Pad(9f, 20f).Gap(10f).Shrink(0f).Align(EgoAlign.Center)
				.Bg(EgoColor.FromRgba(5, 10, 18, 240)))
			{
				CyberIcons.Render(ui, "vn_spk_ic", CyberIcon.Sparkles, 18f, CyberTokens.LimeBright);
				ui.Label("speaker", _speakerName).Bold().FontSize(19f).Color(CyberTokens.LimeBright).Grow(1f);
				using (ui.Row("vn_fav_r").Gap(4f).Align(EgoAlign.Center))
				{
					CyberIcons.Render(ui, "vn_fav_ic", CyberIcon.Heart, 15f, CyberTokens.Gold);
					ui.Label("favor", _totalFavor.ToString()).Bold().FontSize(14.5f).Color(CyberTokens.Gold);
				}
				if (CyberPrimitives.OvalPillButton(ui, "auto", _autoMode ? "AUTO ON" : "AUTO", 88f, 30f, activeLime: _autoMode, fontSize: 12.5f))
					_autoMode = !_autoMode;
				if (CyberPrimitives.OvalPillButton(ui, "skip", "SKIP", 72f, 30f, borderOverride: CyberTokens.CyanRule, fontSize: 12.5f))
					SkipVn();
			}
			CyberPrimitives.CyanGlowDivider(ui, "vn_div", bw);

			using (ui.Column("vn_body").Grow(1f).Pad(14f, 22f).Gap(8f))
			{
				int visibleChars = _typingActive ? Math.Clamp((int)(_typingElapsed * CharsPerSec), 0, _fullText.Length) : _fullText.Length;
				string shown = visibleChars < _fullText.Length ? _fullText[..visibleChars] : _fullText;
				ui.Label("vn_text", shown).Width(bw - 44f).FontSize(17.5f).Color(CyberTokens.TextPrimary).Grow(1f);

				if (!_awaitingChoice)
				{
					using (ui.Row("vn_next_row").Width(bw - 44f).Justify(EgoJustify.End).Shrink(0f))
					{
						if (CyberPrimitives.ChamferSlashButton(ui, "vn_next", _typingActive ? "显示全文" : "继续 ▸", 136f, 36f, primary: !_typingActive, fontSize: 14f))
							AdvanceOrFinishTyping();
					}
				}
			}
		}
	}

	private void RenderSideCutin(EgoUi ui)
	{
		const float sw = 372f;
		using (ui.Row("side_cutin")
			.Position(EgoPosition.Fixed).Inset(78f, 16f).Width(sw).Pad(10f, 12f).Gap(10f).ZIndex(55)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.4f, CyberTokens.SilverBorder).Chamfer(10f, 10f, 10f, 10f)
			.Shadow(0f, 10f, 24f, EgoColor.FromRgba(0, 0, 0, 210)))
		{
			// Acid-Lime left accent bar (Signature Cyber UI motif!)
			using (ui.Div("side_bar").Position(EgoPosition.Absolute).Inset(6f, 0f).Size(3.5f, 84f).Bg(CyberTokens.LimeBright)) { }

			if (_sideTexId != 0)
			{
				using (ui.Div("side_art_fr").Size(68f, 88f).Pad(2f).Shrink(0f)
					.Bg(CyberTokens.BgBlackBtn).Border(1.3f, CyberTokens.CyanRule).Radius(4f))
				{
					ui.Image("side_art", _sideTexId).Size(64f, 84f);
				}
			}

			using (ui.Column("side_body").Grow(1f).Gap(4f))
			{
				using (ui.Row("side_top").Gap(6f).Align(EgoAlign.Center))
				{
					ui.Label("sp", _sideSpeaker).Bold().FontSize(14.5f).Color(CyberTokens.LimeBright).Grow(1f);
					ui.Label("fv", _sideFavorText).Bold().FontSize(12.5f).Color(CyberTokens.Gold);
				}
				ui.Label("tx", _sideText).Width(sw - (_sideTexId != 0 ? 110f : 32f)).FontSize(13.8f).Color(CyberTokens.TextPrimary);
			}
		}
	}

	private void AdvanceOrFinishTyping()
	{
		if (_typingActive) { _typingActive = false; return; }
		GetNodeOrNull("/root/BackendBridge")?.Call("advance_era_vn");
	}

	private void PickChoice(string choiceId)
	{
		_awaitingChoice = false;
		_choices.Clear();
		GetNodeOrNull("/root/BackendBridge")?.Call("submit_era_vn_choice", choiceId);
	}

	private void SkipVn()
	{
		GetNodeOrNull("/root/BackendBridge")?.Call("skip_era_vn");
	}

	private ulong ResolvePortraitId(string speakerKey, string expr)
	{
		string key = $"portrait:{speakerKey}:{expr}";
		ulong existing = GetTextureId(key);
		if (existing != 0UL) return existing;
		if (_portraitCacheScript is null) return 0UL;

		Variant res = _portraitCacheScript.Call("get_portrait", speakerKey, expr);
		return res.Obj is Texture2D tex ? RegisterTexture(key, tex) : 0UL;
	}

	private static string ReadStr(Godot.Collections.Dictionary d, string key, string fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsString() : fallback;

	private static int ReadInt(Godot.Collections.Dictionary d, string key, int fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsInt32() : fallback;
}
