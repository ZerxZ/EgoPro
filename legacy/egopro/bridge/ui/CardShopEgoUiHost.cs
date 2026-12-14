using EgoGui.Core;
using EgoPro.Backend;
using Godot;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Godot 4.7.2 <c>[Tool]</c> Full-Screen <see cref="EgoGuiCanvasHost"/> host for EgoPro's <b>星辉旗舰卡店 (Player Card Shop &amp; Upgrade Stage)</b>.
/// <para>
/// Drives real-time <c>shop_tick</c> while visible so customer arrivals &amp; patience meters update live,
/// uses the shared UI palette, and binds directly to <see cref="PlayerCardShopService"/>,
/// <see cref="EraRpgWorldService"/> staff roster, and <see cref="AsyncCardArtLoader"/>.
/// </para>
/// </summary>
[Tool]
[GlobalClass]
public partial class CardShopEgoUiHost : EgoGuiCanvasHost
{
	[Signal] public delegate void ClosedEventHandler();
	[Signal] public delegate void PackOpenedEventHandler(string receiptId);
	[Signal] public delegate void LaunchCustomerDuelEventHandler(string customerId, string customerName);
	[Signal] public delegate void EquipShopBlueprintEventHandler(string blueprintId);

	private sealed class ShopDrawer : IEgoCustomDrawer
	{
		private readonly CardShopEgoUiHost _host;
		public ShopDrawer(CardShopEgoUiHost host) => _host = host;

		public void EmitDrawCommands(EgoDrawBuffer buffer, EgoRect rect, float opacity, int zIndex)
		{
			CardShopEgoUiViews.Render(_host.Ui, _host._state, in _host._callbacks);
		}
	}

	private readonly CardShopEgoUiState _state = new();
	private readonly ShopDrawer _drawer;
	private readonly Action<EgoUi> _cachedRenderCallback;
	private CardShopEgoUiViews.Callbacks _callbacks;
	private BackendBridge? _bridge;
	private AsyncCardArtLoader? _artLoader;
	private double _liveShopTickAccum;
	private string _lastCustomerBotDeckId = "";

	public CardShopEgoUiHost()
	{
		_drawer = new ShopDrawer(this);
		_cachedRenderCallback = RenderShopRoot;
		_callbacks = BuildCallbacks();
	}

	public override void _Ready()
	{
		RenderCallback = _cachedRenderCallback;
		ZIndex = 48;

		if (!Engine.IsEditorHint())
		{
			Visible = false;
			_bridge = GetNodeOrNull<BackendBridge>("/root/BackendBridge");
			if (_bridge is not null)
			{
				UiFontScale = _bridge.UserSettings.UiFontScale;
				LowEffectsMode = _bridge.GetLowEffectsMode();
				if (_bridge.Service is { } svc)
					_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);
			}
		}

		base._Ready();
	}

	public override void _ExitTree()
	{
		_artLoader?.Dispose();
		_artLoader = null;
		base._ExitTree();
	}

	public override void _Process(double delta)
	{
		if (!Engine.IsEditorHint() && IsVisibleInTree())
		{
			if (_artLoader?.PumpGpuUploads(this, IsMobilePlatform ? 2 : 4) == true)
				MarkDirty(2);

			// Live real-time customer simulation while Card Shop screen is open!
			_liveShopTickAccum += delta;
			if (_liveShopTickAccum >= 0.25)
			{
				float step = (float)_liveShopTickAccum;
				_liveShopTickAccum = 0.0;
				if (_bridge is not null && _state.IsOpen)
				{
					_bridge.shop_tick(step);
					refresh_from_bridge();
				}
			}
		}

		base._Process(delta);

		if (!Engine.IsEditorHint() && IsVisibleInTree())
		{
			if (ConsumeCancelAction(allowWhenLineEditFocused: true) ||
			    ConsumeShortcut(Key.K, allowWhenLineEditFocused: false))
			{
				close_panel();
				return;
			}
			int pageStep = ConsumePageStep();
			if (pageStep != 0)
			{
				_state.ActiveTab = (_state.ActiveTab + pageStep + 4) % 4;
				MarkDirty(2);
			}
			SyncRenameLineEdit();
		}
		else if (!Engine.IsEditorHint())
		{
			BeginNativeLineEditSync();
			EndNativeLineEditSync();
		}
	}

	// =========================================================================
	// GDScript-Accessible Public API
	// =========================================================================

	public void open_shop() => open_shop(-1);

	public void open_shop(int initialTab)
	{
		if (Engine.IsEditorHint()) return;
		_liveShopTickAccum = 0.0;
		_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		if (_bridge is not null)
		{
			UiFontScale = _bridge.UserSettings.UiFontScale;
			LowEffectsMode = _bridge.GetLowEffectsMode();
			ReducedMotion = EgoProThemes.GlobalReducedMotion;
			if (_bridge.Service is { } svc)
			{
				if (_artLoader is null)
					_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);
				else
					_artLoader.UpdateMount(svc.Mount);
				_state.ApplySnapshot(svc.CardShop.GetSnapshot());
				_state.ApplyStaffCandidates(svc.RpgWorld.GetExplorationSnapshot().AllRosterNpcs);
			}
		}

		if (initialTab is >= 0 and <= 3)
			_state.ActiveTab = initialTab;
		ClearPendingPointerInput();
		Visible = true;
		MarkDirty(3);
	}

	public void refresh_from_bridge()
	{
		if (Engine.IsEditorHint() || !Visible) return;
		_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		if (_bridge?.Service is { } svc)
		{
			_state.ApplySnapshot(svc.CardShop.GetSnapshot());
			_state.ApplyStaffCandidates(svc.RpgWorld.GetExplorationSnapshot().AllRosterNpcs);
			MarkDirty(2);
		}
	}

	public void refresh_settings_from_bridge()
	{
		if (Engine.IsEditorHint()) return;
		_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		if (_bridge is null) return;
		UiFontScale = _bridge.UserSettings.UiFontScale;
		LowEffectsMode = _bridge.GetLowEffectsMode();
		ReducedMotion = EgoProThemes.GlobalReducedMotion;
		if (_bridge.Service is { } svc)
			_artLoader?.UpdateMount(svc.Mount);
		MarkDirty(3);
	}

	public string get_last_customer_bot_deck_id() => _lastCustomerBotDeckId;

	public void buy_pack_direct(string packId, int count = 1) => OnBuyPackBatch(packId, count);

	public void close_panel()
	{
		if (!Visible) return;
		ReleaseAllNativeLineEditFocus();
		BeginNativeLineEditSync();
		EndNativeLineEditSync();
		Visible = false;
		EmitSignal(SignalName.Closed);
	}

	public bool is_shop_open() => Visible;

	public bool handle_back_action()
	{
		if (!Visible) return false;
		if (HasAnyNativeLineEditFocus())
		{
			ReleaseAllNativeLineEditFocus();
			return true;
		}
		close_panel();
		return true;
	}

	// =========================================================================
	// Rendering & Pure C# Backend Action Dispatch
	// =========================================================================

	private void RenderShopRoot(EgoUi ui)
	{
		EgoVec2 vp = ui.Input.ViewportSize;
		ui.CustomDraw("shop_canvas_root", _drawer).Size(vp.X, vp.Y).CapturePointer();
	}

	private void SyncRenameLineEdit()
	{
		BeginNativeLineEditSync();
		if (Visible && _state.ActiveTab == 3 && _state.RenameInputRect.Width > 30f)
		{
			SyncNativeLineEdit(
				"shop_rename_input",
				_state.RenameInputRect,
				_state.RenameDraft,
				ViewText.Get("ui.hosts.card_shop_ego_ui.sync_rename_line_edit.shop_rename_input"),
				onChanged: txt => { _state.RenameDraft = txt; MarkDirty(1); },
				onSubmitted: _ => OnRenameShop(),
				visible: true,
				fontSize: 13.0f);
		}
		EndNativeLineEditSync();
	}

	private CardShopEgoUiViews.Callbacks BuildCallbacks() => new()
	{
		ToggleOpen = OnToggleOpen,
		AutoStockShelves = OnAutoStockShelves,
		RemoveShelf = OnRemoveShelf,
		RepriceShelf = OnRepriceShelf,
		BuyPackBatch = OnBuyPackBatch,
		RestockBoxes = OnRestockBoxes,
		AdjustPackQuota = OnAdjustPackQuota,
		RecycleSurplus = OnRecycleSurplus,
		ListCard = OnListCard,
		ServeCustomer = OnServeCustomer,
		UpgradeTier = OnUpgradeTier,
		UpgradeFacility = OnUpgradeFacility,
		ToggleStaff = OnToggleStaff,
		RenameShop = OnRenameShop,
		ReturnToHomeShopDistrict = () => EmitSignal(SignalName.EquipShopBlueprint, "dist_home_shop"),
		Close = close_panel,
		ResolveCardArt = ResolveCardArtTexture,
	};

	private PlayerCardShopService? GetShopService()
	{
		_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		return _bridge?.Service?.CardShop;
	}

	private void ApplyActionResult(IReadOnlyDictionary<string, object?>? res)
	{
		if (res is null) return;
		res.TryGetValue("unlocked_spirits", out object? unlockedSpirits);
		if (res.TryGetValue("snapshot", out object? snapObj) && snapObj is IReadOnlyDictionary<string, object?> snap)
			_state.ApplySnapshot(snap);
		if (res.TryGetValue("pulled_cards", out object? pulled))
			_state.ApplyPulledCards(pulled, unlockedSpirits);
		if (_bridge?.Service is { } svc)
			_state.ApplyStaffCandidates(svc.RpgWorld.GetExplorationSnapshot().AllRosterNpcs);

		if (res.TryGetValue("message", out object? msgObj))
		{
			string msg = msgObj?.ToString() ?? "";
			if (!string.IsNullOrWhiteSpace(msg))
			{
				bool ok = !res.TryGetValue("success", out object? okObj) || okObj is not false;
				EgoProThemes.NotifyToast(_state.ShopName, msg, ok ? EgoStatusIntent.Info : EgoStatusIntent.Warning, 2.8f);
			}
		}
		MarkDirty(3);
	}

	private void OnToggleOpen() => ApplyActionResult(GetShopService()?.SetOpen(!_state.IsOpen));
	private void OnAutoStockShelves() => ApplyActionResult(GetShopService()?.AutoStockEmptyShelves());
	private void OnRemoveShelf(int slotIdx) => ApplyActionResult(GetShopService()?.RemoveShelfItem(slotIdx));
	private void OnRepriceShelf(int slotIdx, int newAskPrice) => ApplyActionResult(GetShopService()?.RepriceShelfItem(slotIdx, newAskPrice));
	private void OnBuyPackBatch(string packId, int count)
	{
		var result = GetShopService()?.BuyAndOpenPackBatch(packId, count);
		ApplyActionResult(result);
		if (result is not null && result.TryGetValue("receipt_id", out var id) && id is string receiptId)
			EmitSignal(SignalName.PackOpened, receiptId);
	}
	private void OnRestockBoxes() => ApplyActionResult(GetShopService()?.RestockAllBoxes());
	private void OnAdjustPackQuota(string packId, int delta) => ApplyActionResult(GetShopService()?.AdjustPackQuota(packId, delta));
	private void OnRecycleSurplus() => ApplyActionResult(GetShopService()?.RecycleSurplusCommonCards());
	private void OnUpgradeTier() => ApplyActionResult(GetShopService()?.UpgradeShopTier());
	private void OnUpgradeFacility(string facilityId) => ApplyActionResult(GetShopService()?.UpgradeFacility(facilityId));

	private void OnToggleStaff(string npcId)
	{
		if (string.IsNullOrWhiteSpace(npcId)) return;
		_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		if (_bridge is null) return;
		ExplorationActionOutcome res = _bridge.ExplorationToggleShopStaff(npcId);
		if (!string.IsNullOrWhiteSpace(res.Message))
			EgoProThemes.NotifyToast(_state.ShopName, res.Message, res.Success ? EgoStatusIntent.Info : EgoStatusIntent.Warning, 2.6f);
		refresh_from_bridge();
	}

	private void OnRenameShop()
	{
		if (string.IsNullOrWhiteSpace(_state.RenameDraft)) return;
		ApplyActionResult(GetShopService()?.RenameShop(_state.RenameDraft.Trim()));
	}

	private void OnListCard(int slotIdx, int cardCode, string rarityStr, int askPrice)
	{
		CardShopRarity rarity = Enum.TryParse<CardShopRarity>(rarityStr, true, out var parsed) ? parsed : CardShopRarity.N;
		ApplyActionResult(GetShopService()?.ListCardOnShelf(slotIdx, cardCode, rarity, askPrice));
	}

	private void OnServeCustomer(string customerId, string action, string customerName)
	{
		IReadOnlyDictionary<string, object?>? res = GetShopService()?.ServeCustomer(customerId, action);
		ApplyActionResult(res);
		if (res is not null && res.TryGetValue("launch_duel", out object? ld) && ld is bool launch && launch)
		{
			if (res.TryGetValue("bot_deck_id", out object? bdObj) && bdObj is string bd && !string.IsNullOrWhiteSpace(bd))
				_lastCustomerBotDeckId = bd;
			else
				_lastCustomerBotDeckId = MainLobbyViews.BotDeck;
			close_panel();
			EmitSignal(SignalName.LaunchCustomerDuel, customerId, customerName);
		}
	}

	private ulong ResolveCardArtTexture(int code, int cardType, int attribute)
	{
		if (code <= 0 || Engine.IsEditorHint())
			return 0UL;
		int alias = 0;
		if (_bridge?.Service?.NamedCards is { } repo && repo.TryGetCard(code, out NamedCard? nc) && nc is not null)
		{
			alias = nc.Alias;
			if (cardType == 0) cardType = nc.Type;
			if (attribute == 0) attribute = nc.Attribute;
		}
		if (_artLoader is null && _bridge?.Service is { } svc)
			_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);
		return _artLoader?.RequestOrGetTextureId(this, code, alias, cardType, attribute, highRes: false) ?? 0UL;
	}
}
