using EgoGui.Core;
using EgoGui.Markup;
using EgoGui.Widgets;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Godot 4.7 <c>[Tool]</c> <see cref="Control"/>（继承 <see cref="CanvasItem"/>）根宿主，直连独立零 GC 引擎 <see cref="EgoUi"/>：
/// <para>
/// • 纯 <c>_Draw()</c> 最底层 GPU 三角合批渲染（<see cref="EgoGuiLowLevelDrawer"/> + <see cref="RenderingServer.CanvasItemAddTriangleArray"/>），
///   零子 <c>CanvasItem</c> RID、零每框 <c>ShaderMaterial</c> 开销、严格画家顺序；
/// • 启用 <c>[Tool]</c>，在 Godot 编辑器 2D 视口中实时可见真实 UI 画面，不再空白；
/// • 支持外部 <c>.egox</c>/<c>.html</c>/<c>.uxml</c> 文件监听热重载与稳定纹理注册表。
/// </para>
/// </summary>
[Tool]
[GlobalClass]
public partial class EgoGuiCanvasHost : Control, IEgoTextMeasurer
{
	private readonly EgoUi _ui;
	private readonly EgoGuiLowLevelDrawer _drawer = new();
	private readonly Dictionary<ulong, Texture2D> _textures = new(64);
	private readonly Dictionary<string, ulong> _textureKeyToId = new(StringComparer.Ordinal);
	private readonly LinkedList<string> _dynamicLruOrder = new();
	private readonly Dictionary<string, LinkedListNode<string>> _dynamicLruNodes = new(StringComparer.Ordinal);
	private ulong _nextTextureId = 1;

	private sealed class NativeLineEditSlot
	{
		public required LineEdit Control;
		public Action<string>? OnChanged;
		public Action<string>? OnSubmitted;
		public bool SuppressSignal;
		public bool TouchedThisFrame;
		public string LastText = "";
	}
	private readonly Dictionary<string, NativeLineEditSlot> _nativeLineEdits = new(StringComparer.Ordinal);

	private static SystemFont? _sharedRegularFont;
	private static SystemFont? _sharedBoldFont;
	private static SystemFont? _sharedMonoFont;
	private static SystemFont? _sharedMonoBoldFont;
	private static int _activeHostCount;
	private static readonly List<EgoGuiCanvasHost> s_activeHosts = [];
	private int _appliedThemeRevision = -1;

	private Font? _defaultFont;
	private Font? _boldFont;
	private Font? _monoFont;
	private Font? _monoBoldFont;
	private readonly TextParagraph _measurePara = new();
	private readonly Dictionary<long, Dictionary<string, EgoVec2>> _measureCacheBuckets = new(16);
	private int _measureCacheTotalCount;
	private EgoUiBlueprint? _loadedBlueprint;
	private DateTime _blueprintLastWriteUtc;
	private double _hotReloadTimer;
	private double _editorRefreshTimer;
	private Vector2 _lastViewportSize;
	private Vector2 _cachedSafeAreaHostSize = new(-1f, -1f);
	private float _cachedDpiScale = 1f;
	private double _displayMetricsRefreshTimer = 99.0;
	private bool _hasFrameData;

	private static readonly bool s_isMobilePlatform =
		OS.HasFeature("android") || OS.HasFeature("ios")
		|| string.Equals(OS.GetName(), "Android", StringComparison.OrdinalIgnoreCase)
		|| string.Equals(OS.GetName(), "iOS", StringComparison.OrdinalIgnoreCase);

	private float _uiFontScale = s_isMobilePlatform ? 1.08f : 1.26f;

	/// <summary>默认自适应字体缩放倍率（桌面 1600×900 逻辑画布默认 1.26x，移动端因已设 content_scale_factor 默认 1.08x）。</summary>
	public static float DefaultAutoFontScale => s_isMobilePlatform ? 1.08f : 1.26f;

	/// <summary>全局 UI 字体缩放倍率（测量与绘制统一缩放，Flexbox 自动扩展绝不裁字；传 0 恢复平台默认自适应）。</summary>
	public float UiFontScale
	{
		get => _uiFontScale;
		set
		{
			float next = value <= 0.05f ? DefaultAutoFontScale : Math.Clamp(value, 0.85f, 1.80f);
			if (MathF.Abs(next - _uiFontScale) < 0.005f)
				return;
			_uiFontScale = next;
			_drawer.FontScale = next;
			_measureCacheBuckets.Clear();
			_measureCacheTotalCount = 0;
			_drawer.ClearTextCaches();
			QueueRedraw();
		}
	}

	/// <summary>供 GDScript 动态调整全局字体缩放倍率（0 = 恢复平台默认自适应）。</summary>
	public virtual void set_ui_font_scale(float uiFontScale) => UiFontScale = uiFontScale;

	/// <summary>全局低特效降级模式：开启后跳过自定义 SDF 着色器，改用原生多边形圆角/圆弧合批绘制。</summary>
	public bool LowEffectsMode
	{
		get => _drawer.LowEffectsMode;
		set
		{
			if (_drawer.LowEffectsMode == value)
				return;
			_drawer.LowEffectsMode = value;
			QueueRedraw();
		}
	}

	/// <summary>
	/// 智能非线性字号缩放：对 10~16px 正文/按钮/标签按完整倍率放大（彻底告别小字看不清），
	/// 对 18~30px 超大标题平滑收束，避免 LP 大数字与胜利横幅撑爆容器。
	/// </summary>
	public static int ResolveScaledFontPx(float rawFontSize, float fontScale)
	{
		float s = Math.Clamp(fontScale, 0.85f, 1.80f);
		float effScale = rawFontSize <= 16f
			? s
			: (1f + (s - 1f) * Math.Clamp(16f / rawFontSize, 0.35f, 1f));
		return Math.Max(10, (int)MathF.Round(rawFontSize * effScale));
	}

	private Vector2 _mousePos = new(-9999f, -9999f);
	private Vector2 _prevMousePos = new(-9999f, -9999f);
	private Vector2 _scrollDelta;
	private bool _leftDown;
	private bool _leftPressed;
	private bool _leftReleased;
	private bool _rightDown;
	private bool _rightPressed;
	private bool _rightReleased;
	private EgoInputModality _activeModality = s_isMobilePlatform ? EgoInputModality.Touch : EgoInputModality.MouseKeyboard;
	private EgoNavDir _navDir;
	private bool _navAccept;
	private bool _navCancel;
	private sbyte _navPageDelta;
	private readonly EgoFocusNavigator _focusNavigator = new();
	private readonly EgoDirtyFrameGate _dirtyGate = new();
	private bool _reducedMotion;

	/// <summary>启用全局 2D 空间焦点环导航（键盘 Tab/方向键/Enter 与手柄 D-Pad/A/B + 弹窗焦点锁定）。</summary>
	public bool EnableAutoFocusNavigation { get; set; } = true;

	/// <summary>当前活动的 2D 空间焦点导航器（只读访问焦点 ID 与弹窗锁定层级）。</summary>
	public EgoFocusNavigator FocusNavigator => _focusNavigator;

	/// <summary>脏帧省电闸门：空闲且无动画/无输入时跳过重复布局与 GPU 重绘（显著降低笔记本/手机待机功耗）。</summary>
	public bool EnableDirtyFrameGating
	{
		get => _dirtyGate.Enabled;
		set => _dirtyGate.Enabled = value;
	}

	/// <summary>累计跳过的空闲重绘帧数（用于性能观测与自动化测试）。</summary>
	public long SkippedIdleFrames => _dirtyGate.SkippedIdleFrames;

	/// <summary>子类可覆写以声明是否包含持续环境动画（如大厅流光/探索星环）；开启 ReducedMotion 或低配模式时自动静默省电。</summary>
	protected virtual bool NeedsContinuousRedraw => false;

	/// <summary>标记画布需要重绘，唤醒脏帧省电闸门。</summary>
	public void MarkDirty(int settleFrames = 2)
	{
		_dirtyGate.MarkDirty(settleFrames);
		base.QueueRedraw();
	}

	/// <summary>覆盖 Godot <see cref="CanvasItem.QueueRedraw"/>，确保所有子类重绘请求均同步唤醒脏帧省电闸门。</summary>
	public new void QueueRedraw()
	{
		_dirtyGate.MarkDirty(2);
		base.QueueRedraw();
	}

	/// <summary>无障碍与省电设置：减弱动态效果（关闭震屏、全屏闪白与弹跳位移动画，并在空闲帧启用零重绘省电）。</summary>
	public bool ReducedMotion
	{
		get => _reducedMotion;
		set
		{
			if (_reducedMotion == value)
				return;
			_reducedMotion = value;
			MarkDirty(2);
		}
	}
	private bool _middleDown;
	private bool _middlePressed;
	private bool _middleReleased;
	private bool _leftDoubleClicked;
	private ulong _lastLeftClickMs;
	private Vector2 _lastLeftClickPos = new(-9999f, -9999f);
	private EgoKey _pressedKey;
	private EgoKeyModifiers _modifiers;
	private char _typedChar;
	private Key _rawKeyPressed = Key.None;
	private bool _rawKeyCtrl;
	private bool _rawKeyShift;
	private bool _rawKeyAlt;

	// Per-frame snapshots readable inside RenderCallback
	public bool RightPressedThisFrame { get; private set; }
	public bool RightReleasedThisFrame { get; private set; }
	public bool MiddlePressedThisFrame { get; private set; }
	public bool MiddleReleasedThisFrame { get; private set; }
	public bool LeftDoubleClickedThisFrame { get; private set; }
	public bool LeftDownThisFrame { get; private set; }
	public bool LeftPressedThisFrame { get; private set; }
	public bool LeftReleasedThisFrame { get; private set; }
	public EgoVec2 PointerPosCanvas { get; private set; }
	public float RawScrollDeltaYThisFrame { get; private set; }
	public bool ScrollConsumedThisFrame { get; set; }
	public Key RawKeyPressedThisFrame { get; private set; }
	public bool RawKeyCtrlThisFrame { get; private set; }
	public bool RawKeyShiftThisFrame { get; private set; }
	public bool RawKeyAltThisFrame { get; private set; }
	public bool IsTouchActive => _activeTouchIndex >= 0;
	public static bool IsMobilePlatform => s_isMobilePlatform;

	public bool IsRightClicked(in EgoWidgetResult r) => r.Hovered && RightReleasedThisFrame;
	public bool IsMiddleClicked(in EgoWidgetResult r) => r.Hovered && MiddleReleasedThisFrame;
	public bool IsDoubleClicked(in EgoWidgetResult r) => r.Hovered && LeftDoubleClickedThisFrame;

	public bool ConsumeShortcut(Key key, bool ctrl = false, bool shift = false, bool alt = false, bool allowWhenLineEditFocused = false)
	{
		if (RawKeyPressedThisFrame != key)
			return false;
		if (!allowWhenLineEditFocused && HasAnyNativeLineEditFocus())
			return false;
		if (RawKeyCtrlThisFrame != ctrl || RawKeyShiftThisFrame != shift || RawKeyAltThisFrame != alt)
			return false;
		RawKeyPressedThisFrame = Key.None;
		return true;
	}

	public bool HasAnyNativeLineEditFocus()
	{
		foreach (NativeLineEditSlot slot in _nativeLineEdits.Values)
		{
			if (slot.Control.Visible && slot.Control.HasFocus())
				return true;
		}
		return false;
	}

	/// <summary>
	/// Clears any pending pointer edge flags (e.g. when opening a separate overlay host)
	/// so a click that opened the overlay can never carry over and self-close it on frame 1.
	/// </summary>
	protected void ClearPendingPointerInput()
	{
		_leftDown = false;
		_leftPressed = false;
		_leftReleased = false;
		_leftDoubleClicked = false;
		_rightDown = false;
		_rightPressed = false;
		_rightReleased = false;
		_middleDown = false;
		_middlePressed = false;
		_middleReleased = false;
		_touchPressedThisFrame = false;
		_pendingTouchRelease = false;
		_scrollDelta = Vector2.Zero;
		_rawKeyPressed = Key.None;
		_navAccept = false;
		_navCancel = false;
	}

	// Native touch tracking (guaranteed 2-frame tap state machine + smooth drag-to-scroll + stale-hover cleanup)
	private int _activeTouchIndex = -1;
	private Vector2 _touchStartPos;
	private bool _touchIsScrolling;
	private bool _touchPressedThisFrame;
	private bool _pendingTouchRelease;
	private Vector2 _pendingTouchReleasePos;
	private bool _clearTouchHoverNextFrame;
	private bool _touchCapturedByHud;

	/// <summary>Safe-area insets in canvas coordinates (X=Left, Y=Top, Z=Right, W=Bottom) for notched mobile displays.</summary>
	public Vector4 SafeAreaInsets { get; private set; } = Vector4.Zero;

	/// <summary>同步判断画布坐标是否命中当前已渲染的 HUD 面板/按钮/遮罩。</summary>
	public bool IsPointOverHud(Vector2 canvasPos) => _hasFrameData && _drawer.HitTestHud(canvasPos, _activeModality == EgoInputModality.Touch);

	private sealed class GodotClipboardBridge : IEgoClipboard
	{
		public string GetText() => Engine.IsEditorHint() ? string.Empty : (DisplayServer.ClipboardGet() ?? string.Empty);
		public void SetText(ReadOnlySpan<char> text)
		{
			if (!Engine.IsEditorHint())
				DisplayServer.ClipboardSet(text.IsEmpty ? string.Empty : text.ToString());
		}
	}

	public EgoGuiCanvasHost()
	{
		_ui = new EgoUi(this);
		_ui.DrawBuffer.EmitTessellatedMesh = false;
		_ui.Clipboard = new GodotClipboardBridge();
		SyncThemeToUi();
	}

	private void SyncThemeToUi()
	{
		_ui.Theme = EgoProThemes.ActiveThemeVars;
		_appliedThemeRevision = EgoProThemes.Revision;
		RefreshNativeLineEditThemes();
	}

	private void OnGlobalThemeChanged(EgoProThemePalette _)
	{
		SyncThemeToUi();
		MarkDirty(3);
	}

	private void OnGlobalReducedMotionChanged(bool enabled)
	{
		ReducedMotion = enabled;
	}

	private void RefreshNativeLineEditThemes()
	{
		if (_nativeLineEdits.Count == 0)
			return;
		foreach (NativeLineEditSlot slot in _nativeLineEdits.Values)
			ApplyThemeToLineEdit(slot.Control);
	}

	private static Color ToGodotColor(EgoColor c) => new(c.Rf, c.Gf, c.Bf, c.Af);

	protected static void ApplyThemeToLineEdit(LineEdit le)
	{
		var boxNormal = new StyleBoxFlat
		{
			BgColor = ToGodotColor(CyberTokens.BgInputDark),
			BorderColor = ToGodotColor(CyberTokens.CyanHairline),
			BorderWidthLeft = 2,
			BorderWidthTop = 2,
			BorderWidthRight = 2,
			BorderWidthBottom = 2,
			CornerRadiusTopLeft = 6,
			CornerRadiusTopRight = 6,
			CornerRadiusBottomRight = 6,
			CornerRadiusBottomLeft = 6,
			ContentMarginLeft = 8,
			ContentMarginRight = 8,
			ContentMarginTop = 3,
			ContentMarginBottom = 3,
		};
		var boxFocus = (StyleBoxFlat)boxNormal.Duplicate();
		boxFocus.BorderColor = ToGodotColor(CyberTokens.AccentBright);
		le.AddThemeStyleboxOverride("normal", boxNormal);
		le.AddThemeStyleboxOverride("focus", boxFocus);
		le.AddThemeColorOverride("font_color", ToGodotColor(CyberTokens.TextPrimary));
		le.AddThemeColorOverride("font_placeholder_color", ToGodotColor(CyberTokens.TextDim));
		le.AddThemeColorOverride("caret_color", ToGodotColor(CyberTokens.AccentBright));
	}

	[Export] public string ExternalBlueprintPath { get; set; } = string.Empty;
	[Export] public bool AutoFullRect { get; set; } = true;
	[Export] public bool RenderInEditor { get; set; } = true;

	public EgoUi Ui => _ui;
	public Action<EgoUi>? RenderCallback { get; set; }
	public IReadOnlyDictionary<string, object?>? BlueprintBindings { get; set; }
	public Action<string>? OnBlueprintEvent { get; set; }

	public bool WantCaptureMouse => _ui.WantCaptureMouse;
	public bool WantCaptureKeyboard => _ui.WantCaptureKeyboard;

	public override void _Ready()
	{
		if (AutoFullRect && !Engine.IsEditorHint())
			SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		_drawer.MobileLiteGeometry = s_isMobilePlatform && !Engine.IsEditorHint();
		MouseFilter = MouseFilterEnum.Ignore;
		EnsureFonts();
		TryReloadBlueprint(force: true);

		if (Engine.IsEditorHint() && RenderInEditor)
		{
			BuildUiFrame(0.016f);
			QueueRedraw();
		}
	}

	public override void _EnterTree()
	{
		base._EnterTree();
		_activeHostCount++;
		if (!s_activeHosts.Contains(this))
			s_activeHosts.Add(this);
		EgoProThemes.ThemeChanged += OnGlobalThemeChanged;
		EgoProThemes.ReducedMotionChanged += OnGlobalReducedMotionChanged;
		_reducedMotion = EgoProThemes.GlobalReducedMotion;
		SyncThemeToUi();
		_dirtyGate.MarkDirty(3);
	}

	public override void _ExitTree()
	{
		EgoProThemes.ThemeChanged -= OnGlobalThemeChanged;
		EgoProThemes.ReducedMotionChanged -= OnGlobalReducedMotionChanged;
		s_activeHosts.Remove(this);
		_drawer.DisposeCachedResources();
		_measureCacheBuckets.Clear();
		_measureCacheTotalCount = 0;
		_activeHostCount = Math.Max(0, _activeHostCount - 1);
		if (_activeHostCount == 0)
			CyberIcons.ClearCache();
		base._ExitTree();
	}

	public override void _Notification(int what)
	{
		base._Notification(what);
		if (what is (int)NotificationResized or (int)NotificationVisibilityChanged)
		{
			if (Engine.IsEditorHint() && RenderInEditor)
				BuildUiFrame(0.016f);
			QueueRedraw();
		}
	}

	public ulong RegisterTexture(string key, Texture2D? tex)
	{
		if (string.IsNullOrEmpty(key) || tex is null)
			return 0UL;

		if (!_textureKeyToId.TryGetValue(key, out var id))
		{
			id = _nextTextureId++;
			_textureKeyToId[key] = id;
		}
		_textures[id] = tex;
		return id;
	}

	public bool TryGetRegisteredTexture(ulong id, out Texture2D? tex)
	{
		if (id != 0UL && _textures.TryGetValue(id, out Texture2D? found) && found is not null)
		{
			tex = found;
			return true;
		}
		tex = null;
		return false;
	}

	public (Font? Regular, Font? Bold, Font? Mono) GetActiveFonts()
	{
		EnsureFonts();
		return (_defaultFont, _boldFont ?? _defaultFont, _monoFont ?? _defaultFont);
	}

	/// <summary>
	/// Register a dynamically streamed texture (e.g. card catalog thumbnails) under a bounded LRU eviction policy
	/// so scrolling through 15,000+ cards never leaks GPU VRAM while keeping persistent textures untouched.
	/// </summary>
	public ulong RegisterTextureLru(string key, Texture2D? tex, int maxDynamicEntries = 512)
	{
		if (string.IsNullOrEmpty(key) || tex is null)
			return 0UL;

		int cap = Math.Max(32, maxDynamicEntries);
		ulong id = RegisterTexture(key, tex);

		if (_dynamicLruNodes.TryGetValue(key, out LinkedListNode<string>? existing))
		{
			_dynamicLruOrder.Remove(existing);
			_dynamicLruOrder.AddLast(existing);
		}
		else
		{
			LinkedListNode<string> node = _dynamicLruOrder.AddLast(key);
			_dynamicLruNodes[key] = node;
		}

		while (_dynamicLruOrder.Count > cap && _dynamicLruOrder.First is { } oldest)
		{
			string evictKey = oldest.Value;
			_dynamicLruOrder.RemoveFirst();
			_dynamicLruNodes.Remove(evictKey);
			if (_textureKeyToId.Remove(evictKey, out ulong evictId))
				_textures.Remove(evictId);
		}

		return id;
	}

	public ulong TouchTextureLru(string key)
	{
		if (string.IsNullOrEmpty(key) || !_textureKeyToId.TryGetValue(key, out ulong id))
			return 0UL;
		if (_dynamicLruNodes.TryGetValue(key, out LinkedListNode<string>? node) && node != _dynamicLruOrder.Last)
		{
			_dynamicLruOrder.Remove(node);
			_dynamicLruOrder.AddLast(node);
		}
		return id;
	}

	public void ClearDynamicLruTextures()
	{
		foreach (string key in _dynamicLruOrder)
		{
			if (_textureKeyToId.Remove(key, out ulong id))
				_textures.Remove(id);
		}
		_dynamicLruOrder.Clear();
		_dynamicLruNodes.Clear();
	}

	/// <summary>
	/// Synchronize a native Godot <see cref="LineEdit"/> overlay positioned over an EgoGui layout rect
	/// for full CJK IME + mobile virtual keyboard support. Call during frame sync; unused slots auto-hide.
	/// </summary>
	public void SyncNativeLineEdit(
		string slotId,
		EgoRect rect,
		string text,
		string placeholder,
		Action<string> onChanged,
		Action<string>? onSubmitted = null,
		bool visible = true,
		bool requestFocus = false,
		float fontSize = 14f,
		bool clearButton = true)
	{
		if (Engine.IsEditorHint() || string.IsNullOrWhiteSpace(slotId))
			return;

		if (!_nativeLineEdits.TryGetValue(slotId, out NativeLineEditSlot? slot))
		{
			var le = new LineEdit
			{
				Name = $"EgoLineEdit_{slotId}",
				Visible = false,
				ClearButtonEnabled = clearButton,
				ZIndex = 130,
			};
			ApplyThemeToLineEdit(le);
			le.AddThemeFontSizeOverride("font_size", ResolveScaledFontPx(fontSize, _uiFontScale));
			EnsureFonts();
			if (_defaultFont is not null)
				le.AddThemeFontOverride("font", _defaultFont);

			slot = new NativeLineEditSlot { Control = le };
			le.TextChanged += newText =>
			{
				if (slot.SuppressSignal) return;
				slot.LastText = newText ?? "";
				slot.OnChanged?.Invoke(slot.LastText);
			};
			le.TextSubmitted += submittedText =>
			{
				if (slot.SuppressSignal) return;
				slot.LastText = submittedText ?? "";
				slot.OnSubmitted?.Invoke(slot.LastText);
			};
			AddChild(le);
			_nativeLineEdits[slotId] = slot;
		}

		slot.OnChanged = onChanged;
		slot.OnSubmitted = onSubmitted;
		slot.TouchedThisFrame = true;

		bool shouldShow = visible && rect.Width > 16f && rect.Height > 12f;
		if (!shouldShow)
		{
			if (slot.Control.Visible)
			{
				if (slot.Control.HasFocus()) slot.Control.ReleaseFocus();
				slot.Control.Visible = false;
			}
			return;
		}

		slot.Control.Position = new Vector2(rect.X, rect.Y);
		slot.Control.Size = new Vector2(rect.Width, rect.Height);
		slot.Control.PlaceholderText = placeholder ?? "";
		slot.Control.AddThemeFontSizeOverride("font_size", ResolveScaledFontPx(fontSize, _uiFontScale));

		string targetText = text ?? "";
		if (!slot.Control.HasFocus() && !string.Equals(slot.Control.Text, targetText, StringComparison.Ordinal))
		{
			slot.SuppressSignal = true;
			slot.Control.Text = targetText;
			slot.LastText = targetText;
			slot.SuppressSignal = false;
		}
		else if (slot.Control.HasFocus() && !string.Equals(slot.LastText, targetText, StringComparison.Ordinal))
		{
			// External programmatic reset (e.g. "Reset Filters" button)
			slot.SuppressSignal = true;
			slot.Control.Text = targetText;
			slot.LastText = targetText;
			slot.Control.CaretColumn = targetText.Length;
			slot.SuppressSignal = false;
		}

		if (!slot.Control.Visible)
			slot.Control.Visible = true;
		if (requestFocus && !slot.Control.HasFocus())
		{
			slot.Control.GrabFocus();
			slot.Control.CaretColumn = slot.Control.Text.Length;
		}
	}

	public void BeginNativeLineEditSync()
	{
		foreach (NativeLineEditSlot slot in _nativeLineEdits.Values)
			slot.TouchedThisFrame = false;
	}

	public void EndNativeLineEditSync()
	{
		foreach (NativeLineEditSlot slot in _nativeLineEdits.Values)
		{
			if (!slot.TouchedThisFrame && slot.Control.Visible)
			{
				if (slot.Control.HasFocus()) slot.Control.ReleaseFocus();
				slot.Control.Visible = false;
			}
		}
	}

	public void ReleaseAllNativeLineEditFocus()
	{
		foreach (NativeLineEditSlot slot in _nativeLineEdits.Values)
		{
			if (slot.Control.HasFocus())
				slot.Control.ReleaseFocus();
		}
	}

	public ulong GetTextureId(string key) =>
		!string.IsNullOrEmpty(key) && _textureKeyToId.TryGetValue(key, out var id) ? id : 0UL;

	public float GetTextureAspect(ulong texId)
	{
		if (texId == 0UL || !_textures.TryGetValue(texId, out Texture2D? tex) || tex is null)
			return 1f;
		Vector2 sz = tex.GetSize();
		return sz.Y > 0.5f ? (sz.X / sz.Y) : 1f;
	}

	private void EnsureFonts()
	{
		if (_sharedRegularFont is null)
		{
			string[] families =
			[
				"Microsoft YaHei UI",
				"Microsoft YaHei",
				"PingFang SC",
				"Hiragino Sans GB",
				"Noto Sans CJK SC",
				"Noto Sans SC",
				"Source Han Sans SC",
				"WenQuanYi Micro Hei",
				"HarmonyOS Sans SC",
				"MiSans",
				"Droid Sans Fallback",
				"SimHei",
				"Sans-Serif",
			];
			_sharedRegularFont = new SystemFont
			{
				FontNames = families,
				FontWeight = 400,
				Antialiasing = TextServer.FontAntialiasing.Gray,
				Hinting = TextServer.Hinting.Light,
				SubpixelPositioning = TextServer.SubpixelPositioning.Auto,
			};
			_sharedBoldFont = new SystemFont
			{
				FontNames = families,
				FontWeight = 700,
				Antialiasing = TextServer.FontAntialiasing.Gray,
				Hinting = TextServer.Hinting.Light,
				SubpixelPositioning = TextServer.SubpixelPositioning.Auto,
			};

			string[] monoFamilies =
			[
				"Cascadia Mono",
				"JetBrains Mono",
				"Consolas",
				"Sarasa Mono SC",
				"Fira Code",
				"SF Mono",
				"DejaVu Sans Mono",
				"Liberation Mono",
				"Microsoft YaHei UI",
				"Noto Sans CJK SC",
				"Monospace",
			];
			_sharedMonoFont = new SystemFont
			{
				FontNames = monoFamilies,
				FontWeight = 400,
				Antialiasing = TextServer.FontAntialiasing.Gray,
				Hinting = TextServer.Hinting.Light,
				SubpixelPositioning = TextServer.SubpixelPositioning.Auto,
			};
			_sharedMonoBoldFont = new SystemFont
			{
				FontNames = monoFamilies,
				FontWeight = 700,
				Antialiasing = TextServer.FontAntialiasing.Gray,
				Hinting = TextServer.Hinting.Light,
				SubpixelPositioning = TextServer.SubpixelPositioning.Auto,
			};
		}

		// Optional bundled open-source CJK font for stripped Android ROMs (drop any TTF/OTF at res://assets/fonts/egopro_cjk.ttf)
		if (_defaultFont is null)
		{
			Font? bundled = TryLoadBundledCjkFont();
			_defaultFont = bundled ?? _sharedRegularFont ?? ThemeDB.FallbackFont;
			_boldFont = bundled ?? _sharedBoldFont ?? _defaultFont;
		}
		else
		{
			_boldFont ??= _sharedBoldFont ?? _defaultFont;
		}
		_monoFont ??= _sharedMonoFont ?? _defaultFont;
		_monoBoldFont ??= _sharedMonoBoldFont ?? _monoFont;
	}

	private static Font? TryLoadBundledCjkFont()
	{
		string[] candidates =
		[
			"res://assets/fonts/egopro_cjk.ttf",
			"res://assets/fonts/egopro_cjk.otf",
			"res://assets/fonts/NotoSansSC-Regular.ttf",
		];
		foreach (string path in candidates)
		{
			if (ResourceLoader.Exists(path))
			{
				if (ResourceLoader.Load<Font>(path) is Font f)
					return f;
			}
		}
		return null;
	}

	public override void _Input(InputEvent @event)
	{
		if (Engine.IsEditorHint() || !IsVisibleInTree())
			return;

		switch (@event)
		{
			case InputEventScreenTouch or InputEventScreenDrag or InputEventMouseMotion or InputEventMouseButton or InputEventKey or InputEventJoypadButton:
				_dirtyGate.MarkDirty(4);
				break;
		}

		switch (@event)
		{
			case InputEventScreenTouch st:
			{
				_activeModality = EgoInputModality.Touch;
				Vector2 pos = GetGlobalTransformWithCanvas().AffineInverse() * st.Position;
				if (st.Pressed)
				{
					if (_activeTouchIndex < 0 || _activeTouchIndex == st.Index)
					{
						_activeTouchIndex = st.Index;
						_touchStartPos = pos;
						_touchIsScrolling = false;
						_mousePos = pos;
						_leftDown = true;
						_leftPressed = true;
						_touchPressedThisFrame = true;
						_pendingTouchRelease = false;
						_clearTouchHoverNextFrame = false;
						_touchCapturedByHud = IsPointOverHud(pos);
						if (_touchCapturedByHud)
							GetViewport()?.SetInputAsHandled();
					}
				}
				else if (_activeTouchIndex == st.Index)
				{
					if (!_touchIsScrolling)
					{
						if (_touchPressedThisFrame)
						{
							// 关键修复：Android 快速轻触常在同一帧内收到 Down + Up；
							// 保留本帧 PointerPressed 建立 ActiveId/HoveredId，下一帧再提交 PointerReleased 触发 Clicked()！
							_pendingTouchRelease = true;
							_pendingTouchReleasePos = pos;
						}
						else
						{
							_mousePos = pos;
							_leftDown = false;
							_leftReleased = true;
							_clearTouchHoverNextFrame = true;
						}
					}
					else
					{
						_leftDown = false;
						_clearTouchHoverNextFrame = true;
					}

					if (_touchCapturedByHud)
						GetViewport()?.SetInputAsHandled();
					_activeTouchIndex = -1;
					_touchIsScrolling = false;
					_touchCapturedByHud = false;
				}
				break;
			}
			case InputEventScreenDrag sd when sd.Index == _activeTouchIndex:
			{
				Vector2 pos = GetGlobalTransformWithCanvas().AffineInverse() * sd.Position;
				_mousePos = pos;
				// 移动端放宽至 28px 防抖阈值，避免手指按按钮时微小位移误判为滚动而吞掉点击
				if (!_touchIsScrolling && pos.DistanceTo(_touchStartPos) > 28f)
				{
					_touchIsScrolling = true;
					_leftDown = false;
				}
				if (_touchIsScrolling)
				{
					// Natural touch scroll direction: dragging finger upward scrolls list downward
					_scrollDelta.Y += sd.Relative.Y / 22f;
				}
				if (_touchCapturedByHud)
					GetViewport()?.SetInputAsHandled();
				break;
			}
			case InputEventMouseMotion mm:
				// Ignore synthetic mouse events emulated from touch (Device == -1) since we handle ScreenTouch/ScreenDrag natively
				if (mm.Device == -1) break;
				_activeModality = EgoInputModality.MouseKeyboard;
				_clearTouchHoverNextFrame = false;
				_mousePos = GetGlobalTransformWithCanvas().AffineInverse() * mm.Position;
				break;
			case InputEventMouseButton mb:
				if (mb.Device == -1)
				{
					// 当触摸命中 HUD 时同步吞掉系统模拟的鼠标事件，避免穿透到 3D 棋盘或误关闭操作菜单
					Vector2 mpos = GetGlobalTransformWithCanvas().AffineInverse() * mb.Position;
					if (_touchCapturedByHud || IsPointOverHud(mpos))
						GetViewport()?.SetInputAsHandled();
					break;
				}
				_clearTouchHoverNextFrame = false;
				_mousePos = GetGlobalTransformWithCanvas().AffineInverse() * mb.Position;
				if (mb.ButtonIndex == MouseButton.Left)
				{
					_leftDown = mb.Pressed;
					if (mb.Pressed)
					{
						_leftPressed = true;
						ulong nowMs = Time.GetTicksMsec();
						if (mb.DoubleClick || (nowMs - _lastLeftClickMs <= 320UL && _mousePos.DistanceTo(_lastLeftClickPos) <= 10f))
						{
							_leftDoubleClicked = true;
							_lastLeftClickMs = 0UL;
						}
						else
						{
							_lastLeftClickMs = nowMs;
							_lastLeftClickPos = _mousePos;
						}
					}
					else
					{
						_leftReleased = true;
					}
				}
				else if (mb.ButtonIndex == MouseButton.Right)
				{
					_rightDown = mb.Pressed;
					if (mb.Pressed) _rightPressed = true;
					else _rightReleased = true;
				}
				else if (mb.ButtonIndex == MouseButton.Middle)
				{
					_middleDown = mb.Pressed;
					if (mb.Pressed) _middlePressed = true;
					else _middleReleased = true;
				}
				else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp)
				{
					_scrollDelta.Y += 1f;
				}
				else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown)
				{
					_scrollDelta.Y -= 1f;
				}
				else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelLeft)
				{
					_scrollDelta.X += 1f;
				}
				else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelRight)
				{
					_scrollDelta.X -= 1f;
				}
				break;
			case InputEventKey key when key.Pressed && !key.Echo:
				_activeModality = EgoInputModality.MouseKeyboard;
				_modifiers = MapModifiers(key);
				_pressedKey = MapKey(key.Keycode);
				_rawKeyPressed = key.Keycode;
				_rawKeyCtrl = key.CtrlPressed;
				_rawKeyShift = key.ShiftPressed;
				_rawKeyAlt = key.AltPressed;
				MapKeyboardNavIntent(_pressedKey);
				if (!key.CtrlPressed && !key.MetaPressed && !key.AltPressed && key.Unicode >= 32 && key.Unicode <= char.MaxValue)
					_typedChar = (char)key.Unicode;
				break;
			case InputEventKey key when key.Pressed && key.Echo:
				_activeModality = EgoInputModality.MouseKeyboard;
				_modifiers = MapModifiers(key);
				_pressedKey = MapKey(key.Keycode);
				MapKeyboardNavIntent(_pressedKey);
				if (!key.CtrlPressed && !key.MetaPressed && !key.AltPressed && key.Unicode >= 32 && key.Unicode <= char.MaxValue)
					_typedChar = (char)key.Unicode;
				break;
			case InputEventJoypadButton jb when jb.Pressed:
				_activeModality = EgoInputModality.Gamepad;
				switch (jb.ButtonIndex)
				{
					case JoyButton.DpadUp: _navDir = EgoNavDir.Up; break;
					case JoyButton.DpadDown: _navDir = EgoNavDir.Down; break;
					case JoyButton.DpadLeft: _navDir = EgoNavDir.Left; break;
					case JoyButton.DpadRight: _navDir = EgoNavDir.Right; break;
					case JoyButton.A: _navAccept = true; break;
					case JoyButton.B: _navCancel = true; break;
					case JoyButton.LeftShoulder: _navPageDelta = -1; break;
					case JoyButton.RightShoulder: _navPageDelta = 1; break;
				}
				break;
		}
	}

	private void MapKeyboardNavIntent(EgoKey key)
	{
		switch (key)
		{
			case EgoKey.Up: _navDir = EgoNavDir.Up; break;
			case EgoKey.Down: _navDir = EgoNavDir.Down; break;
			case EgoKey.Left: _navDir = EgoNavDir.Left; break;
			case EgoKey.Right: _navDir = EgoNavDir.Right; break;
			case EgoKey.Enter or EgoKey.Space: _navAccept = true; break;
			case EgoKey.Escape: _navCancel = true; break;
			case EgoKey.PageUp: _navPageDelta = -1; break;
			case EgoKey.PageDown: _navPageDelta = 1; break;
		}
	}

	private Vector4 ComputeSafeAreaInsets(Vector2 canvasSize)
	{
		if (Engine.IsEditorHint() || !s_isMobilePlatform)
			return Vector4.Zero;

		Vector2I winSize = DisplayServer.WindowGetSize();
		if (winSize.X <= 0 || winSize.Y <= 0)
			return Vector4.Zero;

		Rect2I safe = DisplayServer.GetDisplaySafeArea();
		if (safe.Size.X <= 0 || safe.Size.Y <= 0)
			return Vector4.Zero;

		float sx = canvasSize.X / winSize.X;
		float sy = canvasSize.Y / winSize.Y;
		float left = Math.Clamp(safe.Position.X * sx, 0f, 84f);
		float top = Math.Clamp(safe.Position.Y * sy, 0f, 64f);
		float right = Math.Clamp((winSize.X - (safe.Position.X + safe.Size.X)) * sx, 0f, 84f);
		float bottom = Math.Clamp((winSize.Y - (safe.Position.Y + safe.Size.Y)) * sy, 0f, 64f);
		return new Vector4(left, top, right, bottom);
	}

	public override void _Process(double delta)
	{
		if (!IsVisibleInTree())
			return;

		if (Engine.IsEditorHint())
		{
			if (!RenderInEditor) return;
			_editorRefreshTimer += delta;
			Vector2 curSize = ResolveHostViewportSize();
			if (_editorRefreshTimer >= 0.25 || curSize != _lastViewportSize || !_hasFrameData)
			{
				_editorRefreshTimer = 0.0;
				TryReloadBlueprint(force: false);
				BuildUiFrame(0.016f);
				QueueRedraw();
			}
			return;
		}

		if (!string.IsNullOrWhiteSpace(ExternalBlueprintPath))
		{
			_hotReloadTimer += delta;
			if (_hotReloadTimer >= 0.35)
			{
				_hotReloadTimer = 0.0;
				TryReloadBlueprint(force: false);
			}
		}

		if (RenderCallback is null && _loadedBlueprint is null)
			return;

		Vector2 curVp = ResolveHostViewportSize();
		bool hasExternalEvent =
			curVp != _lastViewportSize ||
			_appliedThemeRevision != EgoProThemes.Revision ||
			_leftDown || _rightDown || _middleDown ||
			_leftPressed || _leftReleased || _rightPressed || _rightReleased ||
			_middlePressed || _middleReleased || _leftDoubleClicked ||
			_pendingTouchRelease || _clearTouchHoverNextFrame ||
			_scrollDelta != Vector2.Zero ||
			_pressedKey != EgoKey.None || _rawKeyPressed != Key.None || _typedChar != '\0' ||
			_navDir != EgoNavDir.None || _navAccept || _navCancel || _navPageDelta != 0 ||
			(EgoProThemes.GlobalToasts.Count > 0 && IsTopMostVisibleToastHost());

		if (!_dirtyGate.ShouldRenderFrame(
			hasExternalEvent: hasExternalEvent,
			hasHostAnimation: false,
			continuousMode: NeedsContinuousRedraw,
			lastUiStatus: _ui.LastFrameStatus))
		{
			return;
		}

		BuildUiFrame((float)Math.Clamp(delta, 0.0001, 0.05));
		base.QueueRedraw();
	}

	public override void _Draw()
	{
		if (Engine.IsEditorHint() && !RenderInEditor)
			return;

		EnsureFonts();
		if (!_hasFrameData && (RenderCallback is not null || _loadedBlueprint is not null))
			BuildUiFrame(0.016f);

		if (!_hasFrameData)
			return;

		Vector2 vp = ResolveHostViewportSize();
		_drawer.FontScale = _uiFontScale;
		_drawer.Execute(this, _ui, _defaultFont, _boldFont, _textures, new EgoVec2(vp.X, vp.Y), _monoFont, _monoBoldFont);
	}

	protected void RequestEditorPreviewRefresh()
	{
		if (!Engine.IsEditorHint()) return;
		_hasFrameData = false;
		QueueRedraw();
	}

	protected void ClearRegisteredTextures()
	{
		_textures.Clear();
		_textureKeyToId.Clear();
		_dynamicLruOrder.Clear();
		_dynamicLruNodes.Clear();
	}

	public EgoVec2 MeasureText(ReadOnlySpan<char> text, float fontSize, bool bold, float maxWidth = float.PositiveInfinity) =>
		MeasureText(text, fontSize, bold, maxWidth, monospace: false);

	public EgoVec2 MeasureText(ReadOnlySpan<char> text, float fontSize, bool bold, float maxWidth, bool monospace)
	{
		if (text.IsEmpty)
			return new EgoVec2(0f, fontSize * 1.32f);
		EnsureFonts();
		Font? font = monospace
			? ((bold ? _monoBoldFont : _monoFont) ?? _defaultFont ?? ThemeDB.FallbackFont)
			: ((bold ? _boldFont : _defaultFont) ?? ThemeDB.FallbackFont);
		if (font is null)
			return DefaultTextMeasurer.Instance.MeasureText(text, fontSize, bold, maxWidth);

		int fsize = ResolveScaledFontPx(fontSize, _uiFontScale);
		bool bounded = float.IsFinite(maxWidth) && maxWidth > 1f && maxWidth < 100_000f;
		int widthKey = bounded ? Math.Max(8, (int)MathF.Round(maxWidth)) : 0;
		long bucketKey = ((long)fsize << 33) | ((monospace ? 1L : 0L) << 32) | ((bold ? 1L : 0L) << 31) | (uint)widthKey;

		// .NET 10 零分配 ReadOnlySpan<char> 缓存查找：彻底消除每帧 50~150 次 HarfBuzz CJK 排版与 string 堆分配！
		if (_measureCacheBuckets.TryGetValue(bucketKey, out Dictionary<string, EgoVec2>? bucket))
		{
			var lookup = bucket.GetAlternateLookup<ReadOnlySpan<char>>();
			if (lookup.TryGetValue(text, out EgoVec2 cached))
				return cached;
		}
		else
		{
			bucket = new Dictionary<string, EgoVec2>(32, StringComparer.Ordinal);
			_measureCacheBuckets[bucketKey] = bucket;
		}

		if (_measureCacheTotalCount >= 2048)
		{
			_measureCacheBuckets.Clear();
			_measureCacheTotalCount = 0;
			bucket = new Dictionary<string, EgoVec2>(32, StringComparer.Ordinal);
			_measureCacheBuckets[bucketKey] = bucket;
		}

		string str = text.ToString();
		EgoVec2 measured;
		if (!bounded && !text.Contains('\n'))
		{
			Vector2 sz = font.GetStringSize(str, HorizontalAlignment.Left, -1f, fsize);
			measured = new EgoVec2(MathF.Ceiling(sz.X + 2f), MathF.Ceiling(MathF.Max(sz.Y, fsize * 1.32f)));
		}
		else
		{
			_measurePara.Clear();
			_measurePara.BreakFlags = EgoGuiLowLevelDrawer.CjkBreakFlags;
			_measurePara.JustificationFlags = TextServer.JustificationFlag.None;
			_measurePara.Width = bounded ? MathF.Max(8f, maxWidth) : -1f;
			_measurePara.AddString(str, font, fsize);

			int lineCount = _measurePara.GetLineCount();
			if (lineCount <= 0)
			{
				measured = new EgoVec2(0f, MathF.Ceiling(fsize * 1.32f));
			}
			else
			{
				float maxLineW = 0f;
				float totalH = 0f;
				for (int i = 0; i < lineCount; i++)
				{
					Vector2 ls = _measurePara.GetLineSize(i);
					if (ls.X > maxLineW) maxLineW = ls.X;
					totalH += ls.Y;
					if (i + 1 < lineCount) totalH += EgoGuiLowLevelDrawer.LineGapPx;
				}
				measured = new EgoVec2(MathF.Ceiling(maxLineW + 2f), MathF.Ceiling(MathF.Max(totalH, fsize * 1.32f)));
			}
		}

		bucket[str] = measured;
		_measureCacheTotalCount++;
		return measured;
	}

	private void BuildUiFrame(float dt)
	{
		if (RenderCallback is null && _loadedBlueprint is null)
			return;

		EnsureFonts();
		Vector2 hostSize = ResolveHostViewportSize();
		_lastViewportSize = hostSize;

		bool isEditor = Engine.IsEditorHint();
		_displayMetricsRefreshTimer += dt;
		if (hostSize != _cachedSafeAreaHostSize || _displayMetricsRefreshTimer >= 2.0)
		{
			_cachedSafeAreaHostSize = hostSize;
			_displayMetricsRefreshTimer = 0.0;
			SafeAreaInsets = ComputeSafeAreaInsets(hostSize);
			_cachedDpiScale = isEditor ? 1f : DisplayServer.ScreenGetScale();
		}
		if (!isEditor)
		{
			if (_pendingTouchRelease && !_touchPressedThisFrame)
			{
				// 第二帧提交被延迟的快速点击释放，确保 EgoUi.EvaluateResult(active && hovered && PointerReleased) 100% 命中
				_mousePos = _pendingTouchReleasePos;
				_leftDown = false;
				_leftReleased = true;
				_pendingTouchRelease = false;
				_clearTouchHoverNextFrame = true;
			}
			else if (_clearTouchHoverNextFrame && !_leftDown && !_leftPressed && !_leftReleased && !_pendingTouchRelease)
			{
				// 触摸抬起后的下一帧立即归零悬停点，防止 WantCaptureMouse 永久锁死导致 3D 棋盘点不到
				_mousePos = new Vector2(-9999f, -9999f);
				_prevMousePos = _mousePos;
				_clearTouchHoverNextFrame = false;
			}
		}

		Vector2 mouseDelta = isEditor || _prevMousePos.X < -9000f ? Vector2.Zero : _mousePos - _prevMousePos;
		if (!isEditor) _prevMousePos = _mousePos;

		var input = new EgoInputFrame
		{
			ViewportSize = new EgoVec2(MathF.Max(1f, hostSize.X), MathF.Max(1f, hostSize.Y)),
			DeltaTime = dt,
			DpiScale = _cachedDpiScale,
			SafeArea = new EgoEdges(SafeAreaInsets.Y, SafeAreaInsets.Z, SafeAreaInsets.W, SafeAreaInsets.X),
			Modality = _activeModality,
			PointerPos = isEditor ? new EgoVec2(-9999f, -9999f) : new EgoVec2(_mousePos.X, _mousePos.Y),
			PointerDelta = new EgoVec2(mouseDelta.X, mouseDelta.Y),
			ScrollDelta = isEditor ? EgoVec2.Zero : new EgoVec2(_scrollDelta.X, _scrollDelta.Y),
			PointerDown = !isEditor && _leftDown,
			PointerPressed = !isEditor && _leftPressed,
			PointerReleased = !isEditor && _leftReleased,
			DoubleClicked = !isEditor && _leftDoubleClicked,
			RightPointerDown = !isEditor && _rightDown,
			RightPointerPressed = !isEditor && _rightPressed,
			RightPointerReleased = !isEditor && _rightReleased,
			MiddlePointerPressed = !isEditor && _middlePressed,
			MiddlePointerReleased = !isEditor && _middleReleased,
			PressedKey = isEditor ? EgoKey.None : _pressedKey,
			Modifiers = isEditor ? EgoKeyModifiers.None : _modifiers,
			NavDir = isEditor ? EgoNavDir.None : _navDir,
			NavAccept = !isEditor && _navAccept,
			NavCancel = !isEditor && _navCancel,
			NavPageDelta = isEditor ? (sbyte)0 : _navPageDelta,
			ReducedMotion = ReducedMotion,
			TypedChar = isEditor ? '\0' : _typedChar,
		};

		RightPressedThisFrame = !isEditor && _rightPressed;
		RightReleasedThisFrame = !isEditor && _rightReleased;
		MiddlePressedThisFrame = !isEditor && _middlePressed;
		MiddleReleasedThisFrame = !isEditor && _middleReleased;
		LeftDoubleClickedThisFrame = !isEditor && _leftDoubleClicked;
		LeftDownThisFrame = !isEditor && _leftDown;
		LeftPressedThisFrame = !isEditor && _leftPressed;
		LeftReleasedThisFrame = !isEditor && _leftReleased;
		PointerPosCanvas = isEditor ? new EgoVec2(-9999f, -9999f) : new EgoVec2(_mousePos.X, _mousePos.Y);
		RawScrollDeltaYThisFrame = isEditor ? 0f : _scrollDelta.Y;
		ScrollConsumedThisFrame = false;
		RawKeyPressedThisFrame = isEditor ? Key.None : _rawKeyPressed;
		RawKeyCtrlThisFrame = !isEditor && _rawKeyCtrl;
		RawKeyShiftThisFrame = !isEditor && _rawKeyShift;
		RawKeyAltThisFrame = !isEditor && _rawKeyAlt;

		_touchPressedThisFrame = false;
		_leftPressed = false;
		_leftReleased = false;
		_leftDoubleClicked = false;
		_rightPressed = false;
		_rightReleased = false;
		_middlePressed = false;
		_middleReleased = false;
		_scrollDelta = Vector2.Zero;
		_pressedKey = EgoKey.None;
		_navDir = EgoNavDir.None;
		_navAccept = false;
		_navCancel = false;
		_navPageDelta = 0;
		_typedChar = '\0';
		_rawKeyPressed = Key.None;
		_rawKeyCtrl = false;
		_rawKeyShift = false;
		_rawKeyAlt = false;

		if (_appliedThemeRevision != EgoProThemes.Revision)
			SyncThemeToUi();

		_ui.BeginFrame(input);
		if (RenderCallback is not null)
			RenderCallback(_ui);
		else if (_loadedBlueprint is not null)
			EgoBlueprintRunner.Render(_ui, _loadedBlueprint, BlueprintBindings, OnBlueprintEvent);

		if (!isEditor && IsTopMostVisibleToastHost())
			EgoToastHost.Render(_ui, EgoProThemes.GlobalToasts, EgoPlacement.Top, width: 380f, zIndex: 1200, edgeOffset: 68f);

		_ui.EndFrame();
		if (!isEditor && EnableAutoFocusNavigation && !HasAnyNativeLineEditFocus())
			_focusNavigator.Update(_ui);
		_hasFrameData = true;
	}

	private bool IsTopMostVisibleToastHost()
	{
		EgoGuiCanvasHost? top = null;
		for (int i = 0; i < s_activeHosts.Count; i++)
		{
			EgoGuiCanvasHost h = s_activeHosts[i];
			if (!GodotObject.IsInstanceValid(h) || !h.IsInsideTree() || !h.IsVisibleInTree())
				continue;
			if (top is null || h.ZIndex >= top.ZIndex)
				top = h;
		}
		return ReferenceEquals(top, this);
	}

	private Vector2 ResolveHostViewportSize()
	{
		Vector2 s = Size;
		if (s.X >= 32f && s.Y >= 32f)
			return s;

		if (!Engine.IsEditorHint())
		{
			Vector2 vp = GetViewportRect().Size;
			if (vp.X >= 32f && vp.Y >= 32f)
				return vp;
		}

		// In Godot Editor when a standalone Control scene has unset Size, use project viewport dimensions for crisp WYSIWYG preview.
		float pw = ProjectSettings.HasSetting("display/window/size/viewport_width")
			? (float)ProjectSettings.GetSetting("display/window/size/viewport_width").AsDouble()
			: 1600f;
		float ph = ProjectSettings.HasSetting("display/window/size/viewport_height")
			? (float)ProjectSettings.GetSetting("display/window/size/viewport_height").AsDouble()
			: 900f;
		return new Vector2(MathF.Max(320f, pw), MathF.Max(240f, ph));
	}

	private void TryReloadBlueprint(bool force)
	{
		if (string.IsNullOrWhiteSpace(ExternalBlueprintPath))
			return;

		string resolved = ExternalBlueprintPath.StartsWith("res://", StringComparison.OrdinalIgnoreCase)
			? ProjectSettings.GlobalizePath(ExternalBlueprintPath)
			: ExternalBlueprintPath;

		if (!File.Exists(resolved))
			return;

		DateTime writeUtc = File.GetLastWriteTimeUtc(resolved);
		if (!force && writeUtc == _blueprintLastWriteUtc)
			return;

		try
		{
			string text = File.ReadAllText(resolved);
			_loadedBlueprint = EgoMarkupParser.ParseEgox(text, Path.GetFileNameWithoutExtension(resolved));
			_blueprintLastWriteUtc = writeUtc;
		}
		catch (Exception ex)
		{
			GD.PushWarning($"[EgoGuiCanvasHost] Failed to hot-reload '{resolved}': {ex.Message}");
		}
	}

	private static EgoKeyModifiers MapModifiers(InputEventKey k)
	{
		var m = EgoKeyModifiers.None;
		if (k.ShiftPressed) m |= EgoKeyModifiers.Shift;
		if (k.CtrlPressed) m |= EgoKeyModifiers.Ctrl;
		if (k.AltPressed) m |= EgoKeyModifiers.Alt;
		if (k.MetaPressed) m |= EgoKeyModifiers.Super;
		return m;
	}

	private static EgoKey MapKey(Key code) => code switch
	{
		Key.Tab => EgoKey.Tab,
		Key.Enter or Key.KpEnter => EgoKey.Enter,
		Key.Escape => EgoKey.Escape,
		Key.Backspace => EgoKey.Backspace,
		Key.Delete => EgoKey.Delete,
		Key.Space => EgoKey.Space,
		Key.Left => EgoKey.Left,
		Key.Right => EgoKey.Right,
		Key.Up => EgoKey.Up,
		Key.Down => EgoKey.Down,
		Key.Home => EgoKey.Home,
		Key.End => EgoKey.End,
		Key.Pageup => EgoKey.PageUp,
		Key.Pagedown => EgoKey.PageDown,
		Key.A => EgoKey.A,
		Key.C => EgoKey.C,
		Key.D => EgoKey.D,
		Key.F => EgoKey.F,
		Key.G => EgoKey.G,
		Key.H => EgoKey.H,
		Key.S => EgoKey.S,
		Key.V => EgoKey.V,
		Key.X => EgoKey.X,
		Key.Y => EgoKey.Y,
		Key.Z => EgoKey.Z,
		Key.Slash or Key.KpDivide => EgoKey.Slash,
		Key.Bracketleft => EgoKey.BracketLeft,
		Key.Bracketright => EgoKey.BracketRight,
		Key.Equal => EgoKey.Equal,
		Key.Minus => EgoKey.Minus,
		Key.F3 => EgoKey.F3,
		_ => EgoKey.None,
	};
}
