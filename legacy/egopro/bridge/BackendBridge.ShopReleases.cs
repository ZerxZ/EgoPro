using Godot.Collections;

public partial class BackendBridge
{
	public Dictionary shop_release_view(int year, string keyword, string selectedId, int page, int cardPage, bool refresh)
	{
		EnsureBackendInitialized();
		return ToGodotDict(_service!.ShopReleaseView(year, keyword, selectedId, page, cardPage, refresh));
	}
}
