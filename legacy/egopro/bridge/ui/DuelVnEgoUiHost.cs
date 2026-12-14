using EgoGui.Core;
using EgoGui.Spine;
using EgoGui.Widgets;
using EgoPro.Backend;
using EgoPro.Backend.Spine;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Lean <c>[Tool]</c> <see cref="Control"/> host for both Side Cut-ins and Full Interactive Gal/VN stage,
/// powered by independent <c>EgoGui</c> + <c>EgoGui.Spine</c> 4-track dynamic portraits (Track 0 idle breathing,
/// Track 1 expression mix, Track 2 one-shot gesture, Track 3 typing lip-sync) with instant static portrait fallback.
/// </summary>
[Tool]
[GlobalClass]
public partial class DuelVnEgoUiHost : EgoGuiCanvasHost
{
	[Signal] public delegate void FavorChangedEventHandler(int totalFavor, int delta);
	[Signal] public delegate void VnActivityChangedEventHandler(bool active);
	[Signal] public delegate void VnSpineEventFiredEventHandler(string side, int trackIndex, string eventName, int intValue, float floatValue, string stringValue);

	private sealed record VnChoice(string Id, string Label);

	private sealed class VnPortraitSlot(string sideName)
	{
		public string SideName { get; } = sideName;
		public ulong StaticTexId;
		public string ActiveSpineKey = "";
		public int LoadGeneration;
		public readonly SpineVnPortraitController Director = new();
		public readonly EgoSpineDrawer Drawer = new();

		public string PendingBaseAnim = "";
		public string PendingExpression = "normal";
		public string PendingGesture = "";
		public string PendingSkin = "";
		public float PendingMix = 0.22f;

		public bool HasSpine => Director.Instance is not null;
		public bool HasAnyVisual => HasSpine || StaticTexId != 0UL;

		public void ClearSpine()
		{
			LoadGeneration++;
			ActiveSpineKey = "";
			Director.Detach();
			Drawer.Instance = null;
		}

		public void ClearAll()
		{
			ClearSpine();
			StaticTexId = 0UL;
		}
	}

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
	private BackendBridge? _bridge;

	// Unified Static + 4-Track Spine Portrait Slots
	private readonly VnPortraitSlot _sideSlot = new("side");
	private readonly VnPortraitSlot _leftSlot = new("left");
	private readonly VnPortraitSlot _rightSlot = new("right");

	// Side Cut-in state
	private bool _sideVisible;
	private float _sideTimer;
	private string _sideSpeaker = "";
	private string _sideText = "";
	private string _sideFavorText = "";

	// Full Interactive VN state
	private bool _isVnActive;
	protected override bool BlocksUnderlyingHostsWhenVisible => _isVnActive;
	private bool _autoMode;
	private float _autoWaitTimer;
	private bool _typingActive;
	private float _typingElapsed;
	private string _speakerName = "艾莉娅";
	private string _fullText = "";
	private int _totalFavor = 50;
	private bool _awaitingChoice;
	private readonly List<VnChoice> _choices = [];
	private bool _leftActive = true;
	private bool _lastFrameHadContent;
	private string _playtestBanner = "";
	private int _portraitCacheGeneration;

	public override void _Ready()
	{
		if (!Engine.IsEditorHint())
		{
			_portraitCacheScript = ResourceLoader.Load<Script>("res://frontend/vn/portrait_cache.gd");
			_bridge = GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		}
		HookSlotEvents(_sideSlot);
		HookSlotEvents(_leftSlot);
		HookSlotEvents(_rightSlot);

		RenderCallback = RenderVnUi;
		if (Engine.IsEditorHint())
			ApplyEditorPreview();
		base._Ready();
	}

	public override void _ExitTree()
	{
		_sideSlot.ClearAll();
		_leftSlot.ClearAll();
		_rightSlot.ClearAll();
		base._ExitTree();
	}

	private void HookSlotEvents(VnPortraitSlot slot)
	{
		slot.Director.SpineEvent += (track, ev) =>
		{
			if (!Engine.IsEditorHint())
				EmitSignal(SignalName.VnSpineEventFired, slot.SideName, track, ev.Name, ev.IntValue, ev.FloatValue, ev.StringValue);
		};
	}

	private void ApplyEditorPreview()
	{
		if (!Engine.IsEditorHint()) return;
		_isVnActive = _editorPreviewFullVn;
		_sideVisible = !_editorPreviewFullVn && _editorPreviewSideCutin;
		_sideTimer = 999f;
		_sideSpeaker = ViewText.Get("ui.hosts.duel_vn_ego_ui.apply_editor_preview");
		_sideText = ViewText.Get("ui.hosts.duel_vn_ego_ui.apply_editor_preview.2");
		_sideFavorText = "♥ 50 (+5)";
		_speakerName = ViewText.Get("ui.hosts.duel_vn_ego_ui.apply_editor_preview.3");
		_fullText = ViewText.Get("ui.hosts.duel_vn_ego_ui.apply_editor_preview.4");
		_typingActive = false;
		RequestEditorPreviewRefresh();
	}

	public bool is_vn_active() => _isVnActive;

	public void set_playtest_banner(string label)
	{
		_playtestBanner = label?.Trim() ?? "";
		QueueRedraw();
	}

	public void invalidate_portrait_cache()
	{
		_portraitCacheGeneration++;
		ClearDynamicLruTextures();
		_leftSlot.StaticTexId = 0UL;
		_rightSlot.StaticTexId = 0UL;
		_sideSlot.StaticTexId = 0UL;
	}

	public override void _Process(double delta)
	{
		float dt = (float)Math.Clamp(delta, 0.0, 0.05);
		bool anySpineAnimated = false;

		if (_sideVisible)
		{
			_sideTimer -= dt;
			if (_sideTimer <= 0f)
			{
				_sideVisible = false;
			}
			else if (_sideSlot.HasSpine)
			{
				_sideSlot.Director.SetSpeakingState(isTypingSpeech: true, isFocusedSpeaker: true);
				_sideSlot.Director.Update(dt);
				anySpineAnimated = true;
			}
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

			if (_leftSlot.HasSpine)
			{
				_leftSlot.Director.SetSpeakingState(_typingActive, _leftActive);
				_leftSlot.Director.Update(dt);
				anySpineAnimated = true;
			}
			if (_rightSlot.HasSpine)
			{
				_rightSlot.Director.SetSpeakingState(_typingActive, !_leftActive);
				_rightSlot.Director.Update(dt);
				anySpineAnimated = true;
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
		if (anySpineAnimated)
			QueueRedraw();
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
		string sname = ReadStr(payload, "speaker_name", ViewText.Get("ui.hosts.duel_vn_ego_ui.show_side_cutin.speaker_name"));
		string expr = ReadStr(payload, "expression", "normal");
		string txt = ReadStr(payload, "text", "");
		string spineKey = ReadStr(payload, "spine_key", "");
		string baseAnim = ReadStr(payload, "spine_anim", "");
		string gesture = ReadStr(payload, "spine_gesture", "");
		string skin = ReadStr(payload, "spine_skin", "");
		int cardCode = ReadInt(payload, "card_code", 0);
		int deltaF = ReadInt(payload, "favor_delta", 0);
		int totalF = ReadInt(payload, "aria_favor", _totalFavor);

		_totalFavor = totalF;
		BindSlotPortrait(_sideSlot, sk, expr, spineKey, cardCode, baseAnim, gesture, skin, mixDuration: 0.16f);
		_sideSpeaker = $"✦ {sname}";
		_sideText = txt;
		_sideFavorText = deltaF > 0 ? $"♥ {totalF} (+{deltaF})" : $"♥ {totalF}";
		_sideVisible = true;
		_sideTimer = 4.6f;

		if (deltaF != 0)
			EmitSignal(SignalName.FavorChanged, totalF, deltaF);
	}

	/// <summary>
	/// Direct GDScript / EraScript entry point to drive multi-track Spine portrait cues on the <c>"left"</c>,
	/// <c>"right"</c>, or <c>"side"</c> VN slot (Track 0 idle, Track 1 expression, Track 2 gesture, skin).
	/// </summary>
	public void set_vn_spine_cue(
		string side,
		string spineKey = "",
		string baseAnim = "",
		string expression = "",
		string gestureAnim = "",
		string skinName = "",
		float mixDuration = 0.22f)
	{
		VnPortraitSlot slot = side.Trim().ToLowerInvariant() switch
		{
			"right" => _rightSlot,
			"side" => _sideSlot,
			_ => _leftSlot,
		};

		if (!string.IsNullOrWhiteSpace(spineKey) &&
			!string.Equals(spineKey, slot.ActiveSpineKey, StringComparison.OrdinalIgnoreCase))
		{
			BindSlotPortrait(slot, speakerKey: spineKey, expression: expression, explicitSpineKey: spineKey,
				cardCode: 0, baseAnim: baseAnim, gestureAnim: gestureAnim, skinName: skinName, mixDuration: mixDuration);
			return;
		}

		if (slot.HasSpine)
		{
			slot.Director.ApplyCue(
				string.IsNullOrWhiteSpace(baseAnim) ? null : baseAnim,
				string.IsNullOrWhiteSpace(expression) ? null : expression,
				string.IsNullOrWhiteSpace(gestureAnim) ? null : gestureAnim,
				string.IsNullOrWhiteSpace(skinName) ? null : skinName,
				mixDuration);
			QueueRedraw();
		}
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
			{
				_speakerName = ReadStr(payload, "speaker_name", ViewText.Get("ui.hosts.duel_vn_ego_ui.handle_era_view_event.speaker_name"));
				_fullText = ReadStr(payload, "text", "");
				_typingActive = true;
				_typingElapsed = 0f;
				_awaitingChoice = false;
				_choices.Clear();

				string sk = ReadStr(payload, "speaker_key", "aria");
				string expr = ReadStr(payload, "expression", "normal");
				string spineKey = ReadStr(payload, "spine_key", "");
				string baseAnim = ReadStr(payload, "spine_anim", "");
				string gesture = ReadStr(payload, "spine_gesture", "");
				string skin = ReadStr(payload, "spine_skin", "");
				float mix = ReadFloat(payload, "spine_mix", 0.22f);
				int cardCode = ReadInt(payload, "card_code", 0);
				bool isRight = string.Equals(ReadStr(payload, "side", "left"), "right", StringComparison.OrdinalIgnoreCase);

				VnPortraitSlot targetSlot = isRight ? _rightSlot : _leftSlot;
				_leftActive = !isRight;
				BindSlotPortrait(targetSlot, sk, expr, spineKey, cardCode, baseAnim, gesture, skin, mix);

				int totalF = ReadInt(payload, "aria_favor", _totalFavor);
				int deltaF = ReadInt(payload, "favor_delta", 0);
				_totalFavor = totalF;
				if (deltaF != 0)
					EmitSignal(SignalName.FavorChanged, totalF, deltaF);
				break;
			}

			case "era_vn_spine_cue":
			{
				string side = ReadStr(payload, "side", "left");
				string spineKey = ReadStr(payload, "spine_key", "");
				string baseAnim = ReadStr(payload, "base_anim", "");
				string expr = ReadStr(payload, "expression", "");
				string gesture = ReadStr(payload, "gesture", "");
				string skin = ReadStr(payload, "skin", "");
				float mix = ReadFloat(payload, "mix", 0.22f);
				set_vn_spine_cue(side, spineKey, baseAnim, expr, gesture, skin, mix);
				break;
			}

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
				_leftSlot.ClearSpine();
				_rightSlot.ClearSpine();
				EmitSignal(SignalName.VnActivityChanged, false);
				break;
		}
	}

	private void BindSlotPortrait(
		VnPortraitSlot slot,
		string speakerKey,
		string expression,
		string explicitSpineKey,
		int cardCode,
		string baseAnim,
		string gestureAnim,
		string skinName,
		float mixDuration)
	{
		// 1. Always resolve static PNG/WebP portrait immediately as zero-flicker baseline & fallback
		slot.StaticTexId = ResolvePortraitId(speakerKey, expression);

		if (Engine.IsEditorHint())
			return;

		_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		var spineSvc = _bridge?.SpineService;
		if (spineSvc is null || spineSvc.Catalog.Count == 0)
		{
			slot.ClearSpine();
			return;
		}

		// 2. Resolve Spine asset: explicit spine_key -> character key -> character's bound PrimaryCardCode -> payload card_code
		SpineAssetDescriptor? desc = null;
		if (!string.IsNullOrWhiteSpace(explicitSpineKey))
			spineSvc.Catalog.TryGetByKey(explicitSpineKey, out desc);

		if (desc is null)
		{
			int resolvedCardId = cardCode;
			if (resolvedCardId <= 0 && _bridge?.Service?.CharacterWorkspace is { } ws)
			{
				ErcCharacterRecord? charRec = ws.FindByKey(speakerKey);
				if (charRec is not null && charRec.PrimaryCardCode > 0)
					resolvedCardId = charRec.PrimaryCardCode;
			}
			spineSvc.Catalog.TryGetByCharacterKey(speakerKey, resolvedCardId, out desc);
		}

		if (desc is null)
		{
			slot.ClearSpine();
			return;
		}

		slot.PendingBaseAnim = string.IsNullOrWhiteSpace(baseAnim) ? (desc.PreferredAnimation ?? "") : baseAnim;
		slot.PendingExpression = string.IsNullOrWhiteSpace(expression) ? "normal" : expression;
		slot.PendingGesture = gestureAnim;
		slot.PendingSkin = string.IsNullOrWhiteSpace(skinName) ? (desc.PreferredSkin ?? "") : skinName;
		slot.PendingMix = MathF.Max(0f, mixDuration);

		// Same skeleton already attached? Smooth multi-track crossfade with zero reload!
		if (slot.HasSpine && string.Equals(slot.ActiveSpineKey, desc.Key, StringComparison.OrdinalIgnoreCase))
		{
			slot.Director.ApplyCue(
				string.IsNullOrWhiteSpace(slot.PendingBaseAnim) ? null : slot.PendingBaseAnim,
				slot.PendingExpression,
				string.IsNullOrWhiteSpace(slot.PendingGesture) ? null : slot.PendingGesture,
				string.IsNullOrWhiteSpace(slot.PendingSkin) ? null : slot.PendingSkin,
				slot.PendingMix);
			QueueRedraw();
			return;
		}

		// Request new skeleton asynchronously with monotonic generation guard
		int gen = ++slot.LoadGeneration;
		string targetKey = desc.Key;

		void AttachLoaded(ISpineSkeletonAsset? asset, string? _)
		{
			if (slot.LoadGeneration != gen || asset is null)
				return;

			ISpineSkeletonInstance inst = asset.CreateInstance();
			slot.ActiveSpineKey = targetKey;
			slot.Director.Attach(
				inst,
				initialBaseAnim: string.IsNullOrWhiteSpace(slot.PendingBaseAnim) ? null : slot.PendingBaseAnim,
				initialExpression: slot.PendingExpression,
				initialSkin: string.IsNullOrWhiteSpace(slot.PendingSkin) ? null : slot.PendingSkin,
				fadeInFrom: 0.0f);

			if (!string.IsNullOrWhiteSpace(slot.PendingGesture))
				slot.Director.ApplyCue(null, slot.PendingExpression, slot.PendingGesture, null, slot.PendingMix);

			slot.Drawer.Instance = inst;
			QueueRedraw();
		}

		if (spineSvc.TryGetCachedByKey(desc.Key, out var cached) && cached is not null)
			AttachLoaded(cached, null);
		else
			spineSvc.RequestDescriptor(desc, gen, AttachLoaded);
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
		float bw = MathF.Min(1080f, vpW - 80f);
		const float bh = 196f;

		// Fullscreen translucent dimmer + Dual Standing Portrait Stage (Left & Right)
		using (ui.Div("vn_backdrop")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(120)
			.Bg(CyberTokens.BackdropDim).CapturePointer())
		{
			float portraitH = Math.Clamp(vpH - bh + 54f, 320f, 620f);
			float portraitW = Math.Clamp(vpW * 0.36f, 260f, 480f);
			float stageTop = MathF.Max(12f, vpH - bh - portraitH + 46f);
			float leftX = MathF.Max(16f, (vpW - bw) * 0.5f - 10f);
			float rightX = MathF.Min(vpW - portraitW - 16f, (vpW + bw) * 0.5f - portraitW + 10f);

			RenderStandingPortrait(ui, "left", _leftSlot, leftX, stageTop, portraitW, portraitH, isFocused: _leftActive);
			RenderStandingPortrait(ui, "right", _rightSlot, rightX, stageTop, portraitW, portraitH, isFocused: !_leftActive);

			// Studio Live Story Playtest Overlay Bar (only visible during Studio real-mode playtest!)
			if (!string.IsNullOrWhiteSpace(_playtestBanner))
			{
				using (ui.Row("vn_pt_bar").Position(EgoPosition.Fixed).Inset(14f, 20f).Size(vpW - 40f, 40f).ZIndex(135)
					.Pad(0f, 14f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
					.Bg(CyberTokens.BgHeaderBar.WithAlpha(0.94f)).Border(1.2f, CyberTokens.LimeBright).Radius(8f))
				{
					using (ui.Row("vn_pt_l").Gap(8f).Align(EgoAlign.Center))
					{
						CyberIcons.Render(ui, "vn_pt_ic", CyberIcon.Sparkles, 16f, CyberTokens.LimeBright);
						ui.Label("vn_pt_t", ViewText.Format("ui.hosts.duel_vn_ego_ui.vn_ui.vn_pt_t", ("playtest_banner", _playtestBanner))).Bold().FontSize(13f).Color(CyberTokens.LimeBright);
					}
					if (CyberPrimitives.OvalPillButton(ui, "vn_pt_back", ViewText.Get("ui.hosts.duel_vn_ego_ui.vn_ui.vn_pt_back"), 172f, 28f, borderOverride: CyberTokens.CyanBright, fontSize: 11.8f))
						SkipVn();
				}
			}
		}

		// Choice list (above dialogue box — styled with shared CyberPrimitives.SubmenuRow!)
		if (_awaitingChoice && _choices.Count > 0)
		{
			float cw = MathF.Min(580f, vpW - 100f);
			using (ui.Column("vn_choices")
				.Position(EgoPosition.Fixed).Inset(vpH * 0.30f, (vpW - cw) * 0.5f).Width(cw).Gap(10f).ZIndex(130))
			{
				for (int i = 0; i < _choices.Count; i++)
				{
					var ch = _choices[i];
					using (ui.Key(ch.Id))
					{
						if (CyberPrimitives.SubmenuRow(ui, "choice", $"{i + 1}. {ch.Label}", cw, 52f, rightHint: $"[{i + 1}]"))
							PickChoice(ch.Id);
					}
				}
			}
		}

		// Dialogue box (bottom — unified CyberTokens + CyanGlowDivider + ChamferSlashButton + RichText!)
		VnPortraitSlot activeSlot = _leftActive ? _leftSlot : _rightSlot;
		using (ui.Column("vn_dialogue_box")
			.Position(EgoPosition.Fixed).Inset(vpH - bh - 20f, (vpW - bw) * 0.5f).Size(bw, bh).Pad(0f).Gap(0f).ZIndex(125)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.5f, CyberTokens.SilverBorder).Chamfer(14f, 14f, 14f, 14f)
			.Shadow(0f, 14f, 32f, EgoColor.FromRgba(0, 0, 0, 225)).CapturePointer())
		{
			using (ui.Row("vn_hdr").Width(bw).Pad(9f, 20f).Gap(10f).Shrink(0f).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgHeaderBar))
			{
				CyberIcons.Render(ui, "vn_spk_ic", CyberIcon.Sparkles, 18f, CyberTokens.LimeBright);
				ui.Label("speaker", _speakerName).Bold().FontSize(19f).Color(CyberTokens.LimeBright).Grow(1f);

				if (activeSlot.HasSpine)
				{
					string trackTag = activeSlot.Director.ActiveExpressionAnimation is { } ex
						? $"SPINE · {ex}"
						: "SPINE · LIVE";
					using (ui.Row("vn_sp_bdg").Height(22f).Pad(0f, 8f).Align(EgoAlign.Center)
						.Bg(CyberTokens.CyanRule.WithAlpha(0.18f)).Border(1f, CyberTokens.CyanBright).Radius(999f))
					{
						ui.Label("vn_sp_t", trackTag).Bold().FontSize(10.6f).Color(CyberTokens.CyanBright).NoWrap();
					}
				}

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
				bool useRichText = !_typingActive && LooksLikeRichMarkup(_fullText);

				if (useRichText)
				{
					using (ui.Div("vn_rt_wrap").Width(bw - 44f).Grow(1f).Overflow(EgoOverflow.Hidden))
					{
						EgoRichText.Render(ui, "vn_rich_text", shown, bw - 44f, out _, baseFontSize: 17f, defaultColor: CyberTokens.TextPrimary);
					}
				}
				else
				{
					ui.Label("vn_text", shown).Width(bw - 44f).FontSize(17.5f).Color(CyberTokens.TextPrimary).Grow(1f);
				}

				if (!_awaitingChoice)
				{
					using (ui.Row("vn_next_row").Width(bw - 44f).Justify(EgoJustify.End).Shrink(0f))
					{
						if (CyberPrimitives.ChamferSlashButton(ui, "vn_next", _typingActive ? ViewText.Get("ui.hosts.duel_vn_ego_ui.vn_ui.vn_next") : ViewText.Get("ui.hosts.duel_vn_ego_ui.vn_ui.vn_next.2"), 136f, 36f, primary: !_typingActive, fontSize: 14f))
							AdvanceOrFinishTyping();
					}
				}
			}
		}
	}

	private static void RenderStandingPortrait(
		EgoUi ui,
		string prefix,
		VnPortraitSlot slot,
		float x,
		float y,
		float width,
		float height,
		bool isFocused)
	{
		if (!slot.HasAnyVisual)
			return;

		float focusYOffset = isFocused ? -8f : 6f;

		if (slot.HasSpine)
		{
			slot.Drawer.Options = EgoSpineDrawOptions.Default with
			{
				FitMode = EgoSpineFitMode.Contain,
				FillRatio = isFocused ? 0.96f : 0.90f,
				Tint = slot.Director.ComputeFocusTint(),
			};
			using (ui.Div($"{prefix}_sp_host")
				.Position(EgoPosition.Absolute).Inset(y + focusYOffset, x).Size(width, height)
				.Opacity(slot.Director.Opacity))
			{
				ui.CustomDraw($"{prefix}_spine", slot.Drawer).Size(width, height);
			}
		}
		else if (slot.StaticTexId != 0UL)
		{
			float imgW = MathF.Min(width * 0.82f, 340f);
			float imgH = MathF.Min(height * 0.90f, 460f);
			float ox = x + (width - imgW) * 0.5f;
			float oy = y + height - imgH + focusYOffset;
			using (ui.Div($"{prefix}_st_host")
				.Position(EgoPosition.Absolute).Inset(oy, ox).Size(imgW, imgH)
				.Opacity(isFocused ? 1.0f : 0.56f))
			{
				ui.Image($"{prefix}_portrait", slot.StaticTexId).Size(imgW, imgH);
			}
		}
	}

	private void RenderSideCutin(EgoUi ui)
	{
		const float sw = 386f;
		bool hasVisual = _sideSlot.HasAnyVisual;

		using (ui.Row("side_cutin")
			.Position(EgoPosition.Fixed).Inset(78f, 16f).Width(sw).Pad(10f, 12f).Gap(10f).ZIndex(55)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.4f, CyberTokens.SilverBorder).Chamfer(10f, 10f, 10f, 10f)
			.Shadow(0f, 10f, 24f, EgoColor.FromRgba(0, 0, 0, 210)))
		{
			// Acid-Lime left accent bar (Signature Cyber UI motif!)
			using (ui.Div("side_bar").Position(EgoPosition.Absolute).Inset(6f, 0f).Size(3.5f, 84f).Bg(CyberTokens.LimeBright)) { }

			if (hasVisual)
			{
				using (ui.Div("side_art_fr").Size(72f, 92f).Pad(2f).Shrink(0f)
					.Bg(CyberTokens.BgBlackBtn)
					.Border(1.3f, _sideSlot.HasSpine ? CyberTokens.LimeBright : CyberTokens.CyanRule)
					.Radius(4f).Overflow(EgoOverflow.Hidden))
				{
					if (_sideSlot.HasSpine)
					{
						_sideSlot.Drawer.Options = EgoSpineDrawOptions.Default with
						{
							FitMode = EgoSpineFitMode.Contain,
							FillRatio = 0.94f,
							Tint = _sideSlot.Director.ComputeFocusTint(),
						};
						ui.CustomDraw("side_spine", _sideSlot.Drawer).Size(68f, 88f).Opacity(_sideSlot.Director.Opacity);
					}
					else if (_sideSlot.StaticTexId != 0UL)
					{
						ui.Image("side_art", _sideSlot.StaticTexId).Size(68f, 88f);
					}
				}
			}

			using (ui.Column("side_body").Grow(1f).Gap(4f))
			{
				using (ui.Row("side_top").Gap(6f).Align(EgoAlign.Center))
				{
					ui.Label("sp", _sideSpeaker).Bold().FontSize(14.5f).Color(CyberTokens.LimeBright).Grow(1f);
					ui.Label("fv", _sideFavorText).Bold().FontSize(12.5f).Color(CyberTokens.Gold);
				}
				ui.Label("tx", _sideText).Width(sw - (hasVisual ? 114f : 32f)).FontSize(13.8f).Color(CyberTokens.TextPrimary);
			}
		}
	}

	private static bool LooksLikeRichMarkup(string text)
		=> !string.IsNullOrEmpty(text) &&
		   (text.Contains("[color=", StringComparison.OrdinalIgnoreCase) ||
			text.Contains("[tag=", StringComparison.OrdinalIgnoreCase) ||
			text.Contains("[mark]", StringComparison.OrdinalIgnoreCase) ||
			text.Contains("[b]", StringComparison.OrdinalIgnoreCase) ||
			text.Contains("**", StringComparison.Ordinal) ||
			text.Contains('`'));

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
		string cleanSpeaker = (speakerKey ?? "").Trim();
		string cleanExpr = string.IsNullOrWhiteSpace(expr) ? "normal" : expr.Trim();
		string key = $"portrait:{_portraitCacheGeneration}:{cleanSpeaker}:{cleanExpr}";
		ulong existing = GetTextureId(key);
		if (existing != 0UL) return existing;

		// 1. Priority: Custom per-expression portrait bound on .erc character (ExpressionPortraits -> PortraitPath -> AvatarPath)
		if (!Engine.IsEditorHint() && !string.IsNullOrWhiteSpace(cleanSpeaker))
		{
			_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
			if (_bridge?.Service?.CharacterWorkspace is { } ws)
			{
				ErcCharacterRecord? rec = ws.FindByKey(cleanSpeaker)
					?? ws.GetAllCharacters().FirstOrDefault(c =>
						string.Equals(c.Name, cleanSpeaker, StringComparison.OrdinalIgnoreCase) ||
						string.Equals(c.CallName, cleanSpeaker, StringComparison.OrdinalIgnoreCase) ||
						c.Key.EndsWith("_" + cleanSpeaker, StringComparison.OrdinalIgnoreCase));

				if (rec is not null)
				{
					string relOrAbs = rec.ResolvePortraitPathForExpression(cleanExpr);
					if (!string.IsNullOrWhiteSpace(relOrAbs))
					{
						string? resolved = TryResolveCharacterImageFile(relOrAbs, _bridge.Workspace?.GameRoot, ws.WritableDataRoot);
						if (!string.IsNullOrWhiteSpace(resolved))
						{
							try
							{
								var img = Image.LoadFromFile(resolved);
								if (img is not null && !img.IsEmpty())
								{
									var tex = ImageTexture.CreateFromImage(img);
									return RegisterTexture(key, tex);
								}
							}
							catch
							{
							}
						}
					}
				}
			}
		}

		// 2. Fallback: Procedural HD-2D PortraitCache
		if (_portraitCacheScript is null) return 0UL;
		Variant res = _portraitCacheScript.Call("get_portrait", cleanSpeaker, cleanExpr);
		return res.Obj is Texture2D fallbackTex ? RegisterTexture(key, fallbackTex) : 0UL;
	}

	private static string? TryResolveCharacterImageFile(string rawPath, string? gameRoot, string? dataRoot)
	{
		string clean = rawPath.Trim();
		if (System.IO.Path.IsPathRooted(clean))
			return System.IO.File.Exists(clean) ? clean : null;

		if (!string.IsNullOrWhiteSpace(gameRoot))
		{
			string p1 = System.IO.Path.Combine(gameRoot, clean);
			if (System.IO.File.Exists(p1)) return p1;
		}
		if (!string.IsNullOrWhiteSpace(dataRoot))
		{
			string p2 = System.IO.Path.Combine(dataRoot, clean);
			if (System.IO.File.Exists(p2)) return p2;
		}
		return null;
	}

	private static string ReadStr(Godot.Collections.Dictionary d, string key, string fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsString() : fallback;

	private static int ReadInt(Godot.Collections.Dictionary d, string key, int fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsInt32() : fallback;

	private static float ReadFloat(Godot.Collections.Dictionary d, string key, float fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsSingle() : fallback;
}
