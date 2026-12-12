using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	// =========================================================================
	// Open-World Player Card Shop Bridge (thin forwarding to pure C# backend)
	// =========================================================================

	public Godot.Collections.Dictionary get_card_shop_snapshot()
	{
		EnsureBackendInitialized();
		return ToGodotDict(_service!.CardShop.GetSnapshot());
	}

	public Godot.Collections.Dictionary housing_view(string buildingId, int floor)
	{
		EnsureBackendInitialized();
		return ToGodotDict(_service!.RpgWorld.GetHousingView(buildingId, floor));
	}

	public Godot.Collections.Dictionary housing_action(string action, string id, int slot, string target)
	{
		EnsureBackendInitialized();
		var outcome = DispatchExplorationOutcome(_service!.RpgWorld.ManageBuilding(action, id, slot, target));
		return new Godot.Collections.Dictionary { ["success"] = outcome.Success, ["message"] = outcome.Message };
	}

	public Godot.Collections.Dictionary shop_market_view()
	{
		EnsureBackendInitialized();
		var view = _service!.CardShop.GetMarketView();
		view["decks"] = _service.GetNpcDeckOptions().Select(d => new Dictionary<string, object?>
		{
			["id"] = d.Id, ["name"] = d.DisplayName, ["source"] = d.SourceKind
		}).ToArray();
		return ToGodotDict(view);
	}

	public Godot.Collections.Dictionary shop_trade(string action, string id)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.Trade(action, id));
	}

	public Godot.Collections.Dictionary shop_social(string action, string npc, string item)
	{
		EnsureBackendInitialized();
		var outcome = action switch
		{
			"gift" => DispatchExplorationOutcome(_service!.RpgWorld.GiveShopItem(npc, item)),
			"deck" => DispatchExplorationOutcome(_service!.AssignNpcDeck(npc, item)),
			"staff" => ExplorationToggleShopStaff(npc),
			_ => throw new ArgumentException(nameof(action))
		};
		return new Godot.Collections.Dictionary { ["success"] = outcome.Success, ["message"] = outcome.Message };
	}

	public Godot.Collections.Dictionary shop_set_open(bool isOpen)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.SetOpen(isOpen));
	}

	public Godot.Collections.Dictionary shop_rename(string newName)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.RenameShop(newName));
	}

	public Godot.Collections.Dictionary shop_buy_and_open_pack(string packId)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.BuyAndOpenPack(packId));
	}

	public Godot.Collections.Dictionary shop_buy_and_open_pack_batch(string packId, int count)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.BuyAndOpenPackBatch(packId, count));
	}

	public Godot.Collections.Dictionary shop_restock_boxes()
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.RestockAllBoxes(isDailyAutoRestock: false));
	}

	public Godot.Collections.Dictionary shop_adjust_pack_quota(string packId, int delta)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.AdjustPackQuota(packId, delta));
	}

	public Godot.Collections.Dictionary shop_list_card(int slotIndex, int cardCode, string rarity, int askPrice)
	{
		EnsureBackendInitialized();
		CardShopRarity parsedRarity = Enum.TryParse<CardShopRarity>(rarity, ignoreCase: true, out var r)
			? r
			: CardShopRarity.N;
		return EmitCardShopResult(_service!.CardShop.ListCardOnShelf(slotIndex, cardCode, parsedRarity, askPrice));
	}

	public Godot.Collections.Dictionary shop_reprice_shelf(int slotIndex, int newAskPrice)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.RepriceShelfItem(slotIndex, newAskPrice));
	}

	public Godot.Collections.Dictionary shop_recycle_surplus(int keepPerStack = -1)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.RecycleSurplusCommonCards(keepPerStack < 0 ? null : keepPerStack));
	}

	public Godot.Collections.Dictionary shop_auto_stock_shelves()
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.AutoStockEmptyShelves());
	}

	public Godot.Collections.Dictionary shop_remove_shelf(int slotIndex)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.RemoveShelfItem(slotIndex));
	}

	public Godot.Collections.Dictionary shop_serve_customer(string customerId, string action)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.ServeCustomer(customerId, action));
	}

	public Godot.Collections.Dictionary shop_upgrade_tier()
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.UpgradeShopTier());
	}

	public Godot.Collections.Dictionary shop_upgrade_facility(string facilityId)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.UpgradeFacility(facilityId));
	}

	public Godot.Collections.Dictionary shop_claim_duel_reward(string customerId = "")
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.ClaimDuelReward(customerId));
	}

	public void shop_tick(float deltaSeconds)
	{
		if (_service is null)
			return;
		if (_service.CardShop.TickWorld(deltaSeconds))
		{
			EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", ToGodotDict(_service.CardShop.GetSnapshot()));
			PushExplorationSnapshotIfReady();
		}
	}

	private Godot.Collections.Dictionary EmitCardShopResult(IReadOnlyDictionary<string, object?> result)
	{
		Godot.Collections.Dictionary gdRes = ToGodotDict(result);
		if (gdRes.TryGetValue("snapshot", out Variant snapVar) && snapVar.VariantType == Variant.Type.Dictionary)
			EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", snapVar.AsGodotDictionary());
		PushExplorationSnapshotIfReady();
		return gdRes;
	}
}
