using EgoPro.Backend.ShopReleases;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	private readonly object _releaseSync = new();
	private Task<ShopReleaseCatalog>? _releaseScan;

	/// <summary>首次打开和手动刷新时后台扫描，视图查询只返回当前页。工作区切换会换一份服务。</summary>
	public IReadOnlyDictionary<string, object?> ShopReleaseView(
		int year, string keyword, string selectedId, int page, int cardPage, bool refresh)
	{
		Task<ShopReleaseCatalog> scan;
		lock (_releaseSync)
		{
			if (_releaseScan is null || (refresh && _releaseScan.IsCompleted))
			{
				var roots = _mount.MountedRoots.ToArray();
				var root = _workspace?.GameRoot;
				var cards = _namedCards;
				_releaseScan = Task.Run(() => ShopReleaseCatalog.Read(root, roots, cards));
			}
			scan = _releaseScan;
		}

		if (!scan.IsCompleted) return new Dictionary<string, object?> { ["status"] = "loading" };
		if (!scan.IsCompletedSuccessfully)
		{
			_ = scan.Exception;
			return new Dictionary<string, object?> { ["status"] = "error" };
		}
		return scan.Result.GetView(year, keyword, selectedId, page, cardPage);
	}
}
