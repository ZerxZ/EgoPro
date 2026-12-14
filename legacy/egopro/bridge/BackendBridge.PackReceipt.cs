using Godot.Collections;

public partial class BackendBridge
{
	public Dictionary shop_pack_quote(string productId, int count)
	{
		EnsureBackendInitialized();
		return ToGodotDict(_service!.CardShop.QuotePackPurchase(productId, count));
	}

	public Dictionary shop_pack_confirm(string token)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.ConfirmPackPurchase(token));
	}

	public void shop_pack_cancel(string token)
	{
		_service?.CardShop.CancelPackPurchase(token);
	}

	public Dictionary shop_pack_receipt(string receiptId)
	{
		EnsureBackendInitialized();
		return ToGodotDict(_service!.CardShop.GetPackReceipt(receiptId));
	}

	public Dictionary shop_pack_card(string receiptId, int index)
	{
		EnsureBackendInitialized();
		return ToGodotDict(_service!.CardShop.InspectPackCard(receiptId, index));
	}
}
