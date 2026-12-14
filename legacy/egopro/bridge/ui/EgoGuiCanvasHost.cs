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
	private CardSkinAssets? _cardSkin;
	internal CardSkinAssets CardSkin => _cardSkin ??= new CardSkinAssets(this);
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
	private bool _nativeMouseDown;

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
	private readonly Dictionary<(Font Font, int Size, int Width), Dictionary<string, EgoVec2>> _measureCacheBuckets = new(16);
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

	/// <summary>无障碍最大字体缩放上限（遵循 $game-ui-ux / XAG 101 200% 文本可缩放标准）。</summary>
	public const float MaxAccessibleFontScale = 2.00f;

	/// <summary>全局 UI 字体缩放倍率（测量与绘制统一缩放，Flexbox 自动扩展绝不裁字；传 0 恢复平台默认自适应）。</summary>
	public float UiFontScale
	{
		get => _uiFontScale;
		set
		{
			float next = value <= 0.05f ? DefaultAutoFontScale : Math.Clamp(value, 0.85f, MaxAccessibleFontScale);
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
	/// 智能非线性字号缩放：对 10~16px 正文/按钮/标签按完整倍率放大（支持无障碍 200% 大字阅读），
	/// 对 18~30px 超大标题平滑收束，避免 LP 大数字与胜利横幅撑爆容器。
	/// </summary>
	public static int ResolveScaledFontPx(float rawFontSize, float fontScale)
	{
		float s = Math.Clamp(fontScale, 0.85f, MaxAccessibleFontScale);
		float effScale = rawFontSize <= 16f
			? s
			: (1f + (s - 1f) * Math.Clamp(16f / rawFontSize, 0.35f, 1f));
		return Math.Max(10, (int)MathF.Round(rawFontSize * effScale));
	}

	private Vector2 _mousePos = new(-9999f, -9999f);
	private Vector2 _prevMousePos = new(-9999f, -9999f);
	private Vector2 _scrollDelta;
	private Vector2 _smoothScrollRemaining;
	private readonly EgoTouchScroll _touchScroll = new();
	private List<EgoRect> _lastScrollAreas = new(6);
	private List<EgoRect> _currentScrollAreas = new(6);
	private bool _directTouchDrag;
	private bool _touchScrollFrame;
	private const float TouchWheelUnit = 44f;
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
	private bool _navMenu;
	private sbyte _navPageDelta;
	private float _joyStickX;
	private float _joyStickY;
	private EgoNavDir _joyHeldDir;
	private float _joyRepeatTimer;
	private Vector2 _lastGamepadGuardMousePos = new(-9999f, -9999f);
	private const float AnalogStickDeadzone = 0.45f;
	private const float AnalogStickInitialRepeatSec = 0.28f;
	private const float AnalogStickRepeatIntervalSec = 0.11f;
	private readonly EgoFocusNavigator _focusNavigator = new();
	private readonly EgoDirtyFrameGate _dirtyGate = new();
	private bool _reducedMotion;

	/// <summary>启用全局 2D 空间焦点环导航（键盘 Tab/方向键/Enter 与手柄 D-Pad/左摇杆/A/B + 弹窗焦点锁定）。</summary>
	public bool EnableAutoFocusNavigation { get; set; } = true;

	/// <summary>当前活动的 2D 空间焦点导航器（只读访问焦点 ID 与弹窗锁定层级）。</summary>
	public EgoFocusNavigator FocusNavigator => _focusNavigator;

	/// <summary>当前激活的输入模态（MouseKeyboard / Touch / Gamepad）。</summary>
	public EgoInputModality ActiveInputModality => _activeModality;

	/// <summary>
	/// 当此宿主处于可见状态时，是否阻断下层兄弟 <see cref="EgoGuiCanvasHost"/> 接收键盘/手柄/鼠标输入（默认 true；仅非模态侧边切入特写覆写为 false）。
	/// </summary>
	protected virtual bool BlocksUnderlyingHostsWhenVisible => true;

	/// <summary>请求在下一帧恢复或定位键盘/手柄焦点到指定控件 ID（若目标不存在则自动回退到当前层首推按钮）。</summary>
	public void RequestFocus(EgoId targetId, bool showRing = true)
	{
		_focusNavigator.RequestFocus(targetId, showRing);
		MarkDirty(2);
	}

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
	public EgoNavDir NavDirThisFrame { get; private set; }
	public bool NavAcceptThisFrame { get; private set; }
	public bool NavCancelThisFrame { get; private set; }
	public bool NavMenuThisFrame { get; private set; }
	public sbyte NavPageDeltaThisFrame { get; private set; }
	public bool IsTouchActive => _activeTouchIndex >= 0;
	internal bool IsTouchScrolling => _touchScroll.Active;
	internal ulong RenderSerial { get; private set; }
	public static bool IsMobilePlatform => s_isMobilePlatform;

	/// <summary>同一帧只允许一个列表响应。触摸位移使用画布像素，滚轮按列表的步长换算。</summary>
	public float ConsumeVerticalScroll(EgoRect viewport, float wheelStepPx, bool acceptGlobalWheel = false)
	{
		if (!viewport.IsEmpty) _currentScrollAreas.Add(viewport);
		if (ScrollConsumedThisFrame || _ui.WheelConsumedThisFrame || RawScrollDeltaYThisFrame == 0f)
			return 0f;
		if (viewport.IsEmpty || !viewport.Contains(PointerPosCanvas))
		{
			if (_touchScrollFrame || !acceptGlobalWheel) return 0f;
			// 左侧详情先于右侧卡池绘制。只有指针不在其他列表内时才转发全局滚轮。
			foreach (EgoRect area in _lastScrollAreas)
				if (area.Contains(PointerPosCanvas)) return 0f;
		}
		ScrollConsumedThisFrame = true;
		_ui.ConsumeScrollWheel();
		return RawScrollDeltaYThisFrame * (_touchScrollFrame ? TouchWheelUnit : wheelStepPx);
	}

	internal void CaptureScrollbarThumb()
	{
		if (IsTouchActive) _directTouchDrag = true;
	}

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

	/// <summary>
	/// 统一消费本帧「返回 / 取消」意图（键盘 Escape 或手柄 B / Back 键），确保不会跨层重复弹出。
	/// </summary>
	public bool ConsumeCancelAction(bool allowWhenLineEditFocused = true)
	{
		if (!allowWhenLineEditFocused && HasAnyNativeLineEditFocus())
			return false;

		bool matched = false;
		if (RawKeyPressedThisFrame == Key.Escape && !RawKeyCtrlThisFrame && !RawKeyShiftThisFrame && !RawKeyAltThisFrame)
		{
			RawKeyPressedThisFrame = Key.None;
			matched = true;
		}
		if (NavCancelThisFrame)
		{
			NavCancelThisFrame = false;
			matched = true;
		}
		return matched;
	}

	/// <summary>
	/// 统一消费本帧「分页 / 肩键切页」意图（手柄 LB/RB 或键盘 PageUp/PageDown，返回 -1 / 0 / +1）。
	/// </summary>
	public int ConsumePageStep(bool allowWhenLineEditFocused = false)
	{
		if (NavPageDeltaThisFrame == 0)
			return 0;
		if (!allowWhenLineEditFocused && HasAnyNativeLineEditFocus())
			return 0;
		int step = NavPageDeltaThisFrame;
		NavPageDeltaThisFrame = 0;
		return step;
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
		_nativeMouseDown = false;
		_activeTouchIndex = -1;
		_touchCapturedByHud = false;
		_suppressSyntheticRelease = false;
		_directTouchDrag = false;
		_touchScrollFrame = false;
		_clearTouchHoverNextFrame = false;
		_typedChar = '\0';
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
		_smoothScrollRemaining = Vector2.Zero;
		_touchScroll.Cancel();
		_pressedKey = EgoKey.None;
		_rawKeyPressed = Key.None;
		_navDir = EgoNavDir.None;
		_navAccept = false;
		_navCancel = false;
		_navMenu = false;
		_navPageDelta = 0;
		_joyStickX = 0f;
		_joyStickY = 0f;
		_joyHeldDir = EgoNavDir.None;
		_joyRepeatTimer = 0f;
		ResetPerFrameSnapshots();
	}

	private void ResetPerFrameSnapshots()
	{
		RightPressedThisFrame = false;
		RightReleasedThisFrame = false;
		MiddlePressedThisFrame = false;
		MiddleReleasedThisFrame = false;
		LeftDoubleClickedThisFrame = false;
		LeftDownThisFrame = _leftDown;
		LeftPressedThisFrame = false;
		LeftReleasedThisFrame = false;
		RawScrollDeltaYThisFrame = 0f;
		ScrollConsumedThisFrame = false;
		RawKeyPressedThisFrame = Key.None;
		RawKeyCtrlThisFrame = false;
		RawKeyShiftThisFrame = false;
		RawKeyAltThisFrame = false;
		NavDirThisFrame = EgoNavDir.None;
		NavAcceptThisFrame = false;
		NavCancelThisFrame = false;
		NavMenuThisFrame = false;
		NavPageDeltaThisFrame = 0;
	}

	// Native touch tracking (guaranteed 2-frame tap state machine + smooth drag-to-scroll + stale-hover cleanup)
	private int _activeTouchIndex = -1;
	private Vector2 _touchStartPos;
	private bool _touchPressedThisFrame;
	private bool _pendingTouchRelease;
	private Vector2 _pendingTouchReleasePos;
	private bool _clearTouchHoverNextFrame;
	private bool _touchCapturedByHud;
	private bool _suppressSyntheticRelease;

	/// <summary>Safe-area insets in canvas coordinates (X=Left, Y=Top, Z=Right, W=Bottom) for notched mobile displays.</summary>
	public Vector4 SafeAreaInsets { get; private set; } = Vector4.Zero;

	/// <summary>
	/// Optional desktop/headless safe-area simulation override (X=Left, Y=Top, Z=Right, W=Bottom in logical canvas pixels)
	/// for deterministic testing of notched phones (1080×2340), landscape camera cutouts, and TV overscan.
	/// </summary>
	public static Vector4? SimulatedSafeAreaInsets { get; set; }

	public void set_simulated_safe_area_for_test(float left, float top, float right, float bottom)
	{
		SimulatedSafeAreaInsets = new Vector4(MathF.Max(0f, left), MathF.Max(0f, top), MathF.Max(0f, right), MathF.Max(0f, bottom));
		_cachedSafeAreaHostSize = new Vector2(-1f, -1f);
		SafeAreaInsets = ComputeSafeAreaInsets(ResolveHostViewportSize());
		MarkDirty(3);
	}

	public void clear_simulated_safe_area_for_test()
	{
		SimulatedSafeAreaInsets = null;
		_cachedSafeAreaHostSize = new Vector2(-1f, -1f);
		SafeAreaInsets = ComputeSafeAreaInsets(ResolveHostViewportSize());
		MarkDirty(3);
	}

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
		_cardSkin?.Dispose();
		_cardSkin = null;
		ClearDynamicLruTextures();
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
		if (what is (int)NotificationApplicationFocusOut or (int)NotificationWMWindowFocusOut ||
			(what == (int)NotificationResized && (IsTouchActive || _touchScroll.Active)))
			ClearPendingPointerInput();
		if (what is (int)NotificationResized or (int)NotificationVisibilityChanged)
		{
			if (what == (int)NotificationVisibilityChanged && !IsVisibleInTree())
			{
				ClearPendingPointerInput();
				ReleaseAllNativeLineEditFocus();
			}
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
	/// Transfers ownership of a streamed texture to the LRU. Shared assets use RegisterTexture instead.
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
			ReleaseDynamicTexture(evictKey);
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
			ReleaseDynamicTexture(key);
		_dynamicLruOrder.Clear();
		_dynamicLruNodes.Clear();
	}

	private void ReleaseDynamicTexture(string key)
	{
		if (_textureKeyToId.Remove(key, out ulong id) && _textures.Remove(id, out var texture))
			texture.Dispose();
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
				VirtualKeyboardEnabled = true,
				VirtualKeyboardShowOnFocus = true,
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
				MarkDirty();
			};
			le.TextSubmitted += submittedText =>
			{
				if (slot.SuppressSignal) return;
				slot.LastText = submittedText ?? "";
				slot.OnSubmitted?.Invoke(slot.LastText);
				MarkDirty();
			};
			AddChild(le);
			_nativeLineEdits[slotId] = slot;
		}

		slot.OnChanged = onChanged;
		slot.OnSubmitted = onSubmitted;
		slot.TouchedThisFrame = true;

		bool shouldShow = visible && rect.Width > 16f && rect.Height > 12f && !IsInputBlockedByHigherHost();
		if (!shouldShow)
		{
			if (slot.Control.Visible)
			{
				if (slot.Control.HasFocus()) slot.Control.ReleaseFocus();
				slot.Control.Visible = false;
			}
			return;
		}

		slot.Control.Size = new Vector2(rect.Width, rect.Height);
		float y = rect.Y;
		int keyboardHeight = s_isMobilePlatform && slot.Control.IsEditing() ? DisplayServer.VirtualKeyboardGetHeight() : 0;
		if (keyboardHeight > 0)
		{
			// 键盘高度是窗口像素。仅在遮住当前输入框时上移，收起后恢复布局位置。
			float keyboardTop = Size.Y * (1f - keyboardHeight / (float)Math.Max(1, DisplayServer.WindowGetSize().Y));
			y = MathF.Max(SafeAreaInsets.Y, MathF.Min(y, keyboardTop - slot.Control.Size.Y - 8f));
		}
		slot.Control.Position = new Vector2(rect.X, y);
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
			slot.Control.Edit();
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

	private LineEdit? HitNativeEdit(Vector2 localPosition)
	{
		foreach (NativeLineEditSlot slot in _nativeLineEdits.Values)
		{
			LineEdit edit = slot.Control;
			if (edit.Visible && edit.Editable && edit.GetRect().HasPoint(localPosition))
				return edit;
		}
		return null;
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

	private static FontFile? _sharedMobileCjkFallback;
	private static bool _probedMobileCjkFallback;

	private void EnsureFonts()
	{
		if (_sharedRegularFont is null)
		{
			var fallbacks = new Godot.Collections.Array<Font>();
			if (s_isMobilePlatform)
			{
				FontFile? mobileCjk = TryLoadMobileSystemCjkFont();
				if (mobileCjk is not null)
					fallbacks.Add(mobileCjk);
			}
			if (ThemeDB.FallbackFont is { } engineFallback)
				fallbacks.Add(engineFallback);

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
				"sans-serif",
				"Roboto",
				"Sans-Serif",
			];
			_sharedRegularFont = new SystemFont
			{
				FontNames = families,
				FontWeight = 400,
				Antialiasing = TextServer.FontAntialiasing.Gray,
				Hinting = TextServer.Hinting.Light,
				SubpixelPositioning = TextServer.SubpixelPositioning.Auto,
				Fallbacks = fallbacks,
			};
			_sharedBoldFont = new SystemFont
			{
				FontNames = families,
				FontWeight = 700,
				Antialiasing = TextServer.FontAntialiasing.Gray,
				Hinting = TextServer.Hinting.Light,
				SubpixelPositioning = TextServer.SubpixelPositioning.Auto,
				Fallbacks = fallbacks,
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
				"Droid Sans Mono",
				"Microsoft YaHei UI",
				"Noto Sans CJK SC",
				"monospace",
				"Monospace",
			];
			_sharedMonoFont = new SystemFont
			{
				FontNames = monoFamilies,
				FontWeight = 400,
				Antialiasing = TextServer.FontAntialiasing.Gray,
				Hinting = TextServer.Hinting.Light,
				SubpixelPositioning = TextServer.SubpixelPositioning.Auto,
				Fallbacks = fallbacks,
			};
			_sharedMonoBoldFont = new SystemFont
			{
				FontNames = monoFamilies,
				FontWeight = 700,
				Antialiasing = TextServer.FontAntialiasing.Gray,
				Hinting = TextServer.Hinting.Light,
				SubpixelPositioning = TextServer.SubpixelPositioning.Auto,
				Fallbacks = fallbacks,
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

	private static FontFile? TryLoadMobileSystemCjkFont()
	{
		if (_probedMobileCjkFallback)
			return _sharedMobileCjkFallback;
		_probedMobileCjkFallback = true;

		// Android /etc/fonts.xml registers CJK under unnamed <family lang="zh-Hans"> entries so SystemFont.FontNames
		// cannot match them by family string on many ROMs; probing the standard read-only /system/fonts CJK files directly
		// guarantees 100% crisp Chinese/Japanese/Symbol rendering across AOSP, Xiaomi, Huawei, Samsung, OPPO, and vivo.
		string[] systemFontPaths =
		[
			"/system/fonts/NotoSansCJK-Regular.ttc",
			"/system/fonts/NotoSansSC-Regular.otf",
			"/system/fonts/MiSansVF.ttf",
			"/system/fonts/HwChinese-Regular.ttf",
			"/system/fonts/DroidSansFallbackFull.ttf",
			"/system/fonts/DroidSansFallback.ttf",
		];

		foreach (string path in systemFontPaths)
		{
			try
			{
				if (!File.Exists(path))
					continue;
				var ff = new FontFile();
				if (ff.LoadDynamicFont(path) == Error.Ok)
				{
					_sharedMobileCjkFallback = ff;
					return ff;
				}
				ff.Dispose();
			}
			catch
			{
			}
		}

		return null;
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

	// 可拖放的宿主可以在滚动接管前认领当前手势。默认保持普通列表的滚动行为。
	protected virtual bool CaptureTouchDrag(Vector2 offset) => false;

	public override void _Input(InputEvent @event)
	{
		if (Engine.IsEditorHint() || !IsVisibleInTree())
			return;

		// Multi-host modal isolation ($game-ui-ux §3–4): when a higher overlay EgoGuiCanvasHost is active above us,
		// strictly block pointer, keyboard, and gamepad input from leaking into background stages!
		if (IsInputBlockedByHigherHost())
		{
			if (_nativeMouseDown || IsTouchActive || _touchScroll.Active || _smoothScrollRemaining != Vector2.Zero ||
				_pendingTouchRelease || _leftDown || _rightDown || _middleDown || _joyHeldDir != EgoNavDir.None)
				ClearPendingPointerInput();
			if (HasAnyNativeLineEditFocus())
				ReleaseAllNativeLineEditFocus();
			return;
		}

		switch (@event)
		{
			case InputEventScreenTouch or InputEventScreenDrag or InputEventPanGesture or InputEventMouseMotion or InputEventMouseButton or InputEventKey or InputEventJoypadButton:
				_dirtyGate.MarkDirty(4);
				break;
			case InputEventJoypadMotion jm when jm.Axis is JoyAxis.LeftX or JoyAxis.LeftY && MathF.Abs(jm.AxisValue) >= AnalogStickDeadzone * 0.65f:
				_dirtyGate.MarkDirty(4);
				break;
		}

		switch (@event)
		{
			case InputEventScreenTouch { Canceled: true } canceled:
				// 系统收回触点时没有点击或投放，其他手指的取消不能中断主手势。
				if (_activeTouchIndex == canceled.Index)
				{
					bool captured = _touchCapturedByHud;
					ClearPendingPointerInput();
					if (captured) GetViewport()?.SetInputAsHandled();
				}
				return;
			case InputEventScreenTouch st:
			{
				if (IsTouchActive && _activeTouchIndex != st.Index)
				{
					if (_touchCapturedByHud) GetViewport()?.SetInputAsHandled();
					return;
				}
				_activeModality = EgoInputModality.Touch;
				Vector2 pos = GetGlobalTransformWithCanvas().AffineInverse() * st.Position;
				if (st.Pressed)
				{
					_suppressSyntheticRelease = false;
					// _Input 先于 Godot GUI。原生输入框独占本次触摸，不创建 EgoGui 点击或滚动。
					// 没有模拟鼠标事件的设备也需要进入编辑态，单独 GrabFocus 不会开始输入。
					if (HitNativeEdit(pos) is { } edit)
					{
						_touchScroll.Cancel();
						_smoothScrollRemaining = _scrollDelta = Vector2.Zero;
						_ui.FocusRingVisible = false;
						if (!edit.IsEditing())
							edit.Edit();
						return;
					}
					if (_activeTouchIndex < 0 || _activeTouchIndex == st.Index)
					{
						ReleaseAllNativeLineEditFocus();
						_activeTouchIndex = st.Index;
						_touchStartPos = pos;
						_directTouchDrag = false;
						_touchScroll.Begin(new EgoVec2(pos.X, pos.Y), Time.GetTicksMsec());
						_smoothScrollRemaining = _scrollDelta = Vector2.Zero;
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
					if (!_touchScroll.Dragging)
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
						_touchScroll.End(Time.GetTicksMsec());
					}

					if (_touchCapturedByHud)
						GetViewport()?.SetInputAsHandled();
					_activeTouchIndex = -1;
					_directTouchDrag = false;
					_suppressSyntheticRelease = _touchCapturedByHud;
					_touchCapturedByHud = false;
				}
				break;
			}
			case InputEventScreenDrag sd when sd.Index == _activeTouchIndex:
			{
				Vector2 pos = GetGlobalTransformWithCanvas().AffineInverse() * sd.Position;
				_mousePos = pos;
				if (!_directTouchDrag && !_touchScroll.Dragging && pos.DistanceSquaredTo(_touchStartPos) >= 14f * 14f)
				{
					_directTouchDrag = CaptureTouchDrag(pos - _touchStartPos);
					if (!_directTouchDrag)
					{
						// 同帧按下再滑动也不能先激活卡片或按钮。
						_leftDown = _leftPressed = _leftReleased = _touchPressedThisFrame = false;
					}
				}
				if (!_directTouchDrag && !_leftDown)
					_touchScroll.Move(new EgoVec2(pos.X, pos.Y), Time.GetTicksMsec());
				if (_touchCapturedByHud)
					GetViewport()?.SetInputAsHandled();
				break;
			}
			case InputEventScreenDrag when _touchCapturedByHud:
				GetViewport()?.SetInputAsHandled();
				break;
			case InputEventPanGesture pan:
			{
				if (IsTouchActive)
				{
					if (_touchCapturedByHud) GetViewport()?.SetInputAsHandled();
					return;
				}
				_activeModality = EgoInputModality.MouseKeyboard;
				_clearTouchHoverNextFrame = false;
				_mousePos = GetGlobalTransformWithCanvas().AffineInverse() * pan.Position;
				// Native precision touchpad two-finger smooth pan (1:1 controlled speed)
				_smoothScrollRemaining = Vector2.Zero;
				_touchScroll.Cancel();
				_scrollDelta += new Vector2(-pan.Delta.X, -pan.Delta.Y) * 0.45f;
				break;
			}
			case InputEventMouseMotion mm:
			{
				// Ignore synthetic mouse events emulated from touch (Device == -1) since we handle ScreenTouch/ScreenDrag natively
				if (mm.Device == -1)
				{
					if (_touchCapturedByHud) GetViewport()?.SetInputAsHandled();
					break;
				}
				Vector2 nextMousePos = GetGlobalTransformWithCanvas().AffineInverse() * mm.Position;
				// Prevent desk micro-vibrations (< 4px) from stealing Gamepad focus modality
				if (_activeModality == EgoInputModality.Gamepad)
				{
					if (_lastGamepadGuardMousePos.X < -9000f)
						_lastGamepadGuardMousePos = nextMousePos;
					if (nextMousePos.DistanceTo(_lastGamepadGuardMousePos) < 4f)
						break;
				}
				_activeModality = EgoInputModality.MouseKeyboard;
				_clearTouchHoverNextFrame = false;
				_mousePos = nextMousePos;
				_lastGamepadGuardMousePos = nextMousePos;
				break;
			}
			case InputEventMouseButton mb:
				Vector2 mpos = GetGlobalTransformWithCanvas().AffineInverse() * mb.Position;
				if (mb.ButtonIndex == MouseButton.Left)
				{
					// 让 LineEdit 收到完整的按下/释放序列（包括触摸模拟的鼠标），保留光标、选择和清空按钮。
					if (mb.Pressed)
						_nativeMouseDown = HitNativeEdit(mpos) is not null;
					if (_nativeMouseDown)
					{
						if (!mb.Pressed) _nativeMouseDown = false;
						return;
					}
					if (mb.Pressed && mb.Device != -1)
						ReleaseAllNativeLineEditFocus();
				}
				if (mb.Device == -1)
				{
					// 当触摸命中 HUD 时同步吞掉系统模拟的鼠标事件，避免穿透到 3D 棋盘或误关闭操作菜单
					if (_touchCapturedByHud || (!mb.Pressed && _suppressSyntheticRelease) || IsPointOverHud(mpos))
						GetViewport()?.SetInputAsHandled();
					if (!mb.Pressed) _suppressSyntheticRelease = false;
					break;
				}
				if (IsTouchActive) return;
				_activeModality = EgoInputModality.MouseKeyboard;
				_touchScroll.Cancel();
				_clearTouchHoverNextFrame = false;
				_mousePos = mpos;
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
					QueueSmoothWheelImpulse(0f, ResolveWheelFactor(mb.Factor));
				}
				else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown)
				{
					QueueSmoothWheelImpulse(0f, -ResolveWheelFactor(mb.Factor));
				}
				else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelLeft)
				{
					QueueSmoothWheelImpulse(ResolveWheelFactor(mb.Factor), 0f);
				}
				else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelRight)
				{
					QueueSmoothWheelImpulse(-ResolveWheelFactor(mb.Factor), 0f);
				}
				break;
			case InputEventKey key when key.Pressed && !key.CtrlPressed && !key.MetaPressed
				&& key.Keycode is not (Key.Escape or Key.F5) && HasAnyNativeLineEditFocus():
				// 输入法候选确认、空格及方向键只交给 LineEdit，不能同时激活背景控件。
				return;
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
				_lastGamepadGuardMousePos = _mousePos;
				switch (jb.ButtonIndex)
				{
					case JoyButton.DpadUp: _navDir = EgoNavDir.Up; break;
					case JoyButton.DpadDown: _navDir = EgoNavDir.Down; break;
					case JoyButton.DpadLeft: _navDir = EgoNavDir.Left; break;
					case JoyButton.DpadRight: _navDir = EgoNavDir.Right; break;
					case JoyButton.A: _navAccept = true; break;
					case JoyButton.B or JoyButton.Back: _navCancel = true; break;
					case JoyButton.Start: _navMenu = true; break;
					case JoyButton.LeftShoulder: _navPageDelta = -1; break;
					case JoyButton.RightShoulder: _navPageDelta = 1; break;
				}
				break;
			case InputEventJoypadMotion jm when jm.Axis is JoyAxis.LeftX or JoyAxis.LeftY:
			{
				if (jm.Axis == JoyAxis.LeftX)
					_joyStickX = jm.AxisValue;
				else
					_joyStickY = jm.AxisValue;

				EgoNavDir stickDir = ResolveAnalogStickDir(_joyStickX, _joyStickY);
				if (stickDir != EgoNavDir.None)
				{
					_activeModality = EgoInputModality.Gamepad;
					_lastGamepadGuardMousePos = _mousePos;
					if (stickDir != _joyHeldDir)
					{
						_joyHeldDir = stickDir;
						_joyRepeatTimer = AnalogStickInitialRepeatSec;
						_navDir = stickDir;
						_dirtyGate.MarkDirty(4);
					}
				}
				else
				{
					_joyHeldDir = EgoNavDir.None;
					_joyRepeatTimer = 0f;
				}
				break;
			}
		}
	}

	private static float ResolveWheelFactor(float factor) =>
		factor > 0.001f ? Math.Clamp(factor, 0.05f, 2.2f) : 1f;

	private void QueueSmoothWheelImpulse(float dx, float dy)
	{
		const float WheelImpulseScale = 0.68f;
		const float MaxWheelBacklog = 3.5f;

		float sx = dx * WheelImpulseScale;
		float sy = dy * WheelImpulseScale;
		_touchScroll.Cancel();

		if (sx != 0f)
		{
			if (_smoothScrollRemaining.X * sx < 0f)
				_smoothScrollRemaining.X = 0f;
			_smoothScrollRemaining.X = Math.Clamp(_smoothScrollRemaining.X + sx, -MaxWheelBacklog, MaxWheelBacklog);
		}
		if (sy != 0f)
		{
			if (_smoothScrollRemaining.Y * sy < 0f)
				_smoothScrollRemaining.Y = 0f;
			_smoothScrollRemaining.Y = Math.Clamp(_smoothScrollRemaining.Y + sy, -MaxWheelBacklog, MaxWheelBacklog);
		}
	}

	private Vector2 ConsumeSmoothScrollForFrame(float dt)
	{
		float safeDt = Math.Clamp(dt, 0.001f, 0.05f);
		Vector2 frame = _scrollDelta;

		if (_smoothScrollRemaining != Vector2.Zero)
		{
			// Even under ReducedMotion (which disables decorative shakes/flashes), keep brisk smooth wheel easing
			// so scrolling never feels like a jarring single-frame jump.
			float wheelRate = ReducedMotion ? 22.0f : 15.5f;
			float alpha = 1f - MathF.Exp(-wheelRate * safeDt);
			Vector2 slice = _smoothScrollRemaining * alpha;
			_smoothScrollRemaining -= slice;
			if (MathF.Abs(_smoothScrollRemaining.X) < 0.003f)
			{
				slice.X += _smoothScrollRemaining.X;
				_smoothScrollRemaining.X = 0f;
			}
			if (MathF.Abs(_smoothScrollRemaining.Y) < 0.003f)
			{
				slice.Y += _smoothScrollRemaining.Y;
				_smoothScrollRemaining.Y = 0f;
			}
			frame += slice;
		}

		_touchScrollFrame = _touchScroll.Active;
		if (_touchScrollFrame)
		{
			EgoVec2 pixels = _touchScroll.Consume(safeDt, ReducedMotion);
			frame += new Vector2(pixels.X, pixels.Y) / TouchWheelUnit;
		}

		return frame;
	}

	private static EgoNavDir ResolveAnalogStickDir(float x, float y)
	{
		float ax = MathF.Abs(x);
		float ay = MathF.Abs(y);
		if (MathF.Max(ax, ay) < AnalogStickDeadzone)
			return EgoNavDir.None;
		if (ax >= ay)
			return x < 0f ? EgoNavDir.Left : EgoNavDir.Right;
		return y < 0f ? EgoNavDir.Up : EgoNavDir.Down;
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
		if (SimulatedSafeAreaInsets is { } sim)
		{
			return new Vector4(
				Math.Clamp(sim.X, 0f, MathF.Max(0f, canvasSize.X * 0.25f)),
				Math.Clamp(sim.Y, 0f, MathF.Max(0f, canvasSize.Y * 0.25f)),
				Math.Clamp(sim.Z, 0f, MathF.Max(0f, canvasSize.X * 0.25f)),
				Math.Clamp(sim.W, 0f, MathF.Max(0f, canvasSize.Y * 0.25f)));
		}

		if (Engine.IsEditorHint() || !s_isMobilePlatform)
			return Vector4.Zero;

		Vector2I winSize = DisplayServer.WindowGetSize();
		if (winSize.X <= 0 || winSize.Y <= 0)
			return Vector4.Zero;

		Rect2I safe = DisplayServer.GetDisplaySafeArea();
		if (safe.Size.X <= 0 || safe.Size.Y <= 0)
			return Vector4.Zero;

		// Intersect display safe area with the actual window bounds ($game-ui-ux Pattern #3)
		Vector2I winPos = DisplayServer.WindowGetPosition();
		Rect2I winRect = new(winPos, winSize);
		Rect2I clipped = winRect.Intersection(safe);
		if (clipped.Size.X <= 0 || clipped.Size.Y <= 0)
			return Vector4.Zero;

		float sx = canvasSize.X / winSize.X;
		float sy = canvasSize.Y / winSize.Y;
		float left = Math.Clamp((clipped.Position.X - winRect.Position.X) * sx, 0f, 96f);
		float top = Math.Clamp((clipped.Position.Y - winRect.Position.Y) * sy, 0f, 76f);
		float right = Math.Clamp((winRect.End.X - clipped.End.X) * sx, 0f, 96f);
		float bottom = Math.Clamp((winRect.End.Y - clipped.End.Y) * sy, 0f, 76f);
		return new Vector4(left, top, right, bottom);
	}

	public override void _Process(double delta)
	{
		_cardSkin?.Pump();
		if (!IsVisibleInTree())
		{
			ResetPerFrameSnapshots();
			return;
		}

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

		if (IsInputBlockedByHigherHost())
		{
			if (IsTouchActive || _touchScroll.Active || _smoothScrollRemaining != Vector2.Zero ||
				_pendingTouchRelease || _leftDown || _rightDown || _middleDown || _joyHeldDir != EgoNavDir.None ||
			    RawKeyPressedThisFrame != Key.None || NavCancelThisFrame || NavAcceptThisFrame || NavPageDeltaThisFrame != 0)
			{
				ClearPendingPointerInput();
			}
			else
			{
				ResetPerFrameSnapshots();
			}
			return;
		}

		float clampedDt = (float)Math.Clamp(delta, 0.0001, 0.05);
		if (_joyHeldDir != EgoNavDir.None)
		{
			_joyRepeatTimer -= clampedDt;
			if (_joyRepeatTimer <= 0f)
			{
				_joyRepeatTimer = AnalogStickRepeatIntervalSec;
				_navDir = _joyHeldDir;
				_dirtyGate.MarkDirty(2);
			}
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
		{
			ResetPerFrameSnapshots();
			return;
		}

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
			_navDir != EgoNavDir.None || _navAccept || _navCancel || _navMenu || _navPageDelta != 0 ||
			(EgoProThemes.GlobalToasts.Count > 0 && IsTopMostVisibleToastHost());

		bool hasActiveScrollGlide =
			_smoothScrollRemaining != Vector2.Zero ||
			_touchScroll.Active;

		if (!_dirtyGate.ShouldRenderFrame(
			hasExternalEvent: hasExternalEvent,
			hasHostAnimation: hasActiveScrollGlide,
			continuousMode: NeedsContinuousRedraw,
			lastUiStatus: _ui.LastFrameStatus))
		{
			ResetPerFrameSnapshots();
			return;
		}

		BuildUiFrame(clampedDt);
		base.QueueRedraw();
	}

	public override void _Draw()
	{
		if (Engine.IsEditorHint() && !RenderInEditor)
			return;

		EnsureFonts();
		if (!_hasFrameData && (RenderCallback is not null || _loadedBlueprint is not null))
			BuildUiFrame(0.016f);

		// 无头环境仍生成完整布局和输入帧，Dummy 渲染器没有可提交的材质。
		if (!_hasFrameData || DisplayServer.GetName() == "headless")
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

	public EgoVec2 MeasureText(ReadOnlySpan<char> text, float fontSize, bool bold, float maxWidth, bool monospace) =>
		MeasureRun(text, fontSize, bold, maxWidth, monospace, EgoFontRole.Default);

	public EgoVec2 MeasureStyledText(ReadOnlySpan<char> text, float fontSize, bool bold, float maxWidth, EgoFontRole role) =>
		MeasureRun(text, fontSize, bold, maxWidth, false, role);

	public float MeasureStyledLineHeight(ReadOnlySpan<char> text, float fontSize, bool bold, EgoFontRole role)
	{
		EnsureFonts();
		Font? font = ResolveTypeface(role, text, (bold ? _boldFont : _defaultFont) ?? ThemeDB.FallbackFont);
		int size = ResolveScaledFontPx(fontSize, _uiFontScale);
		return MathF.Ceiling(MathF.Max(size * 1.32f, font?.GetHeight(size) ?? 0));
	}

	internal Font? ResolveTypeface(EgoFontRole role, ReadOnlySpan<char> text, Font? fallback) => role switch
	{
		EgoFontRole.Default => fallback,
		EgoFontRole.Display => EgoGuiDisplayFont.Resolve(text, fallback),
		_ => CardSkin.Fonts.Resolve(role, text, fallback)
	};

	private EgoVec2 MeasureRun(ReadOnlySpan<char> text, float fontSize, bool bold, float maxWidth, bool monospace, EgoFontRole role)
	{
		if (text.IsEmpty)
			return new EgoVec2(0f, fontSize * 1.32f);
		EnsureFonts();
		Font? font = monospace
			? ((bold ? _monoBoldFont : _monoFont) ?? _defaultFont ?? ThemeDB.FallbackFont)
			: ((bold ? _boldFont : _defaultFont) ?? ThemeDB.FallbackFont);
		font = ResolveTypeface(role, text, font);
		if (font is null)
			return DefaultTextMeasurer.Instance.MeasureText(text, fontSize, bold, maxWidth);

		int fsize = ResolveScaledFontPx(fontSize, _uiFontScale);
		bool bounded = float.IsFinite(maxWidth) && maxWidth > 1f && maxWidth < 100_000f;
		int widthKey = bounded ? Math.Max(8, (int)MathF.Round(maxWidth)) : 0;
		// 以实际字库为键。外部字体异步就绪、切换语言后不能复用旧字形的宽度。
		var bucketKey = (font, fsize, widthKey);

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
			else if (_clearTouchHoverNextFrame && !_leftDown && !_leftPressed && !_leftReleased && !_pendingTouchRelease
				&& !_touchScroll.Active && _smoothScrollRemaining == Vector2.Zero)
			{
				// 触摸抬起并结束惯性滑行后立即归零悬停点，防止 WantCaptureMouse 永久锁死导致 3D 棋盘点不到
				_mousePos = new Vector2(-9999f, -9999f);
				_prevMousePos = _mousePos;
				_clearTouchHoverNextFrame = false;
			}
		}

		Vector2 emittedScroll = isEditor ? Vector2.Zero : ConsumeSmoothScrollForFrame(dt);
		// 列表跟随最初按下的区域。跨栏和松手后的惯性均不能驱动相邻区域。
		Vector2 pointer = _touchScrollFrame ? _touchStartPos : _mousePos;
		Vector2 mouseDelta = isEditor || _prevMousePos.X < -9000f ? Vector2.Zero : pointer - _prevMousePos;
		if (!isEditor) _prevMousePos = pointer;
		PointerPosCanvas = isEditor ? new EgoVec2(-9999f, -9999f) : new EgoVec2(pointer.X, pointer.Y);

		var input = new EgoInputFrame
		{
			ViewportSize = new EgoVec2(MathF.Max(1f, hostSize.X), MathF.Max(1f, hostSize.Y)),
			DeltaTime = dt,
			DpiScale = _cachedDpiScale,
			SafeArea = new EgoEdges(SafeAreaInsets.Y, SafeAreaInsets.Z, SafeAreaInsets.W, SafeAreaInsets.X),
			Modality = _activeModality,
			PointerPos = PointerPosCanvas,
			PointerDelta = new EgoVec2(mouseDelta.X, mouseDelta.Y),
			ScrollDelta = new EgoVec2(emittedScroll.X, emittedScroll.Y),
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
		RawScrollDeltaYThisFrame = emittedScroll.Y;
		ScrollConsumedThisFrame = false;
		RawKeyPressedThisFrame = isEditor ? Key.None : _rawKeyPressed;
		RawKeyCtrlThisFrame = !isEditor && _rawKeyCtrl;
		RawKeyShiftThisFrame = !isEditor && _rawKeyShift;
		RawKeyAltThisFrame = !isEditor && _rawKeyAlt;
		NavDirThisFrame = isEditor ? EgoNavDir.None : _navDir;
		NavAcceptThisFrame = !isEditor && _navAccept;
		NavCancelThisFrame = !isEditor && _navCancel;
		NavMenuThisFrame = !isEditor && _navMenu;
		NavPageDeltaThisFrame = isEditor ? (sbyte)0 : _navPageDelta;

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
		_navMenu = false;
		_navPageDelta = 0;
		_typedChar = '\0';
		_rawKeyPressed = Key.None;
		_rawKeyCtrl = false;
		_rawKeyShift = false;
		_rawKeyAlt = false;

		if (_appliedThemeRevision != EgoProThemes.Revision)
			SyncThemeToUi();

		(_lastScrollAreas, _currentScrollAreas) = (_currentScrollAreas, _lastScrollAreas);
		_currentScrollAreas.Clear();
		RenderSerial++;
		_ui.BeginFrame(input);
		if (RenderCallback is not null)
			RenderCallback(_ui);
		else if (_loadedBlueprint is not null)
			EgoBlueprintRunner.Render(_ui, _loadedBlueprint, BlueprintBindings, OnBlueprintEvent);

		if (!isEditor && IsTopMostVisibleToastHost())
			EgoToastHost.Render(_ui, EgoProThemes.GlobalToasts, ToastPlacement, width: 360f, zIndex: 1200, edgeOffset: ToastEdgeOffset);

		_ui.EndFrame();
		if (!isEditor && EnableAutoFocusNavigation && !HasAnyNativeLineEditFocus())
			_focusNavigator.Update(_ui);
		_hasFrameData = true;
	}

	/// <summary>Toast overlay anchor placement; TopEnd keeps notifications clear of center character portraits.</summary>
	protected virtual EgoPlacement ToastPlacement => EgoPlacement.TopEnd;

	/// <summary>Vertical distance from top/bottom safe area to the toast stack.</summary>
	protected virtual float ToastEdgeOffset => 60f;

	/// <summary>
	/// Returns true when another visible, input-blocking <see cref="EgoGuiCanvasHost"/> in the same viewport paints strictly above this host.
	/// </summary>
	public bool IsInputBlockedByHigherHost()
	{
		if (Engine.IsEditorHint() || !IsInsideTree() || !IsVisibleInTree())
			return false;

		Viewport? myVp = GetViewport();
		for (int i = 0; i < s_activeHosts.Count; i++)
		{
			EgoGuiCanvasHost other = s_activeHosts[i];
			if (ReferenceEquals(other, this))
				continue;
			if (!GodotObject.IsInstanceValid(other) || !other.IsInsideTree() || !other.IsVisibleInTree())
				continue;
			if (!other.BlocksUnderlyingHostsWhenVisible)
				continue;
			if (myVp is not null && other.GetViewport() != myVp)
				continue;
			if (CompareHostPaintOrder(other, this) > 0)
				return true;
		}
		return false;
	}

	protected virtual bool SuppressToasts => false;

	private bool IsTopMostVisibleToastHost()
	{
		if (SuppressToasts) return false;
		Viewport? myVp = IsInsideTree() ? GetViewport() : null;
		EgoGuiCanvasHost? top = null;
		for (int i = 0; i < s_activeHosts.Count; i++)
		{
			EgoGuiCanvasHost h = s_activeHosts[i];
			if (!GodotObject.IsInstanceValid(h) || !h.IsInsideTree() || !h.IsVisibleInTree())
				continue;
			if (myVp is not null && h.GetViewport() != myVp)
				continue;
			if (top is null || CompareHostPaintOrder(h, top) >= 0)
				top = h;
		}
		return ReferenceEquals(top, this);
	}

	private static int CompareHostPaintOrder(EgoGuiCanvasHost a, EgoGuiCanvasHost b)
	{
		if (ReferenceEquals(a, b))
			return 0;

		int layerCmp = ResolveCanvasLayerOrder(a).CompareTo(ResolveCanvasLayerOrder(b));
		if (layerCmp != 0)
			return layerCmp;

		int zCmp = ResolveEffectiveCanvasZ(a).CompareTo(ResolveEffectiveCanvasZ(b));
		if (zCmp != 0)
			return zCmp;

		return CompareSceneTreeOrder(a, b);
	}

	private static int ResolveCanvasLayerOrder(Node n)
	{
		Node? cur = n.GetParent();
		while (cur is not null)
		{
			if (cur is CanvasLayer cl)
				return cl.Layer;
			cur = cur.GetParent();
		}
		return 0;
	}

	private static int ResolveEffectiveCanvasZ(CanvasItem item)
	{
		int z = item.ZIndex;
		if (!item.ZAsRelative)
			return z;
		Node? cur = item.GetParent();
		while (cur is CanvasItem parentCi)
		{
			z += parentCi.ZIndex;
			if (!parentCi.ZAsRelative)
				break;
			cur = parentCi.GetParent();
		}
		return z;
	}

	private static int CompareSceneTreeOrder(Node a, Node b)
	{
		int depthA = 0;
		for (Node? p = a; p is not null; p = p.GetParent()) depthA++;
		int depthB = 0;
		for (Node? p = b; p is not null; p = p.GetParent()) depthB++;

		Node curA = a;
		Node curB = b;
		while (depthA > depthB && curA.GetParent() is { } pa) { curA = pa; depthA--; }
		while (depthB > depthA && curB.GetParent() is { } pb) { curB = pb; depthB--; }

		if (ReferenceEquals(curA, curB))
			return a == curA ? -1 : 1;

		while (curA.GetParent() is { } pa2 && curB.GetParent() is { } pb2 && !ReferenceEquals(pa2, pb2))
		{
			curA = pa2;
			curB = pb2;
		}
		return curA.GetIndex().CompareTo(curB.GetIndex());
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
