using System.IO.Compression;
using System.Text;
using YGOProSharp.Core;

namespace EgoPro.Backend;

public sealed record BanlistSummary(
	string Id,
	string Name,
	uint Hash,
	bool IsWhitelist,
	bool IsUnrestricted,
	int BannedCount,
	int LimitedCount,
	int SemiLimitedCount);

/// <summary>
/// 实例级多源禁限卡表目录（纯 C# 零 Godot 依赖，绝不污染静态 <see cref="BanlistManager"/>）：
/// 按顺序合并外部 <c>lflist.conf</c>、扩展包 <c>.ypk/.zip</c> 内嵌 <c>lflist.conf</c> 与工作区自定义禁限表，
/// 并自动附带 <c>N/A（无限制）</c> 方案；异画与别名规则严格取较严配额，杜绝异画绕过。
/// </summary>
public sealed class BanlistCatalog
{
	public const string UnrestrictedId = "__na__";

	private readonly List<BanlistEntry> _entries = [];
	private readonly Dictionary<string, BanlistEntry> _byId = new(StringComparer.OrdinalIgnoreCase);

	private sealed record BanlistEntry(BanlistSummary Summary, Banlist? Banlist);

	public BanlistCatalog()
	{
		AddUnrestrictedEntry();
	}

	public IReadOnlyList<BanlistSummary> Summaries => _entries.Select(static e => e.Summary).ToArray();

	public string DefaultBanlistId => _entries.Count > 1 ? _entries[0].Summary.Id : UnrestrictedId;

	public static BanlistCatalog LoadFromSources(
		IEnumerable<string>? filePaths = null,
		IEnumerable<string>? archivePaths = null)
	{
		var catalog = new BanlistCatalog();
		catalog._entries.Clear();
		catalog._byId.Clear();

		var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		void AppendParsed(List<Banlist> parsed)
		{
			foreach (Banlist bl in parsed)
			{
				if (string.IsNullOrWhiteSpace(bl.Name))
					continue;
				string name = bl.Name.Trim();
				if (name.Equals("N/A", StringComparison.OrdinalIgnoreCase))
					continue;
				if (!seenNames.Add(name))
					continue;

				string id = $"lf:{catalog._entries.Count}:{name}";
				var summary = new BanlistSummary(
					id,
					name,
					bl.Hash,
					bl.WhitelistOnly,
					IsUnrestricted: false,
					bl.BannedIds.Count,
					bl.LimitedIds.Count,
					bl.SemiLimitedIds.Count);
				var entry = new BanlistEntry(summary, bl);
				catalog._entries.Add(entry);
				catalog._byId[id] = entry;
				catalog._byId.TryAdd(name, entry);
			}
		}

		if (filePaths is not null)
		{
			foreach (string path in filePaths)
			{
				if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
					continue;
				try
				{
					string text = File.ReadAllText(path, Encoding.UTF8);
					AppendParsed(BanlistManager.ParseText(text));
				}
				catch
				{
				}
			}
		}

		if (archivePaths is not null)
		{
			foreach (string archivePath in archivePaths)
			{
				if (string.IsNullOrWhiteSpace(archivePath) || !File.Exists(archivePath))
					continue;
				try
				{
					using ZipArchive zip = ZipFile.OpenRead(archivePath);
					foreach (ZipArchiveEntry ze in zip.Entries)
					{
						if (!ze.Name.Equals("lflist.conf", StringComparison.OrdinalIgnoreCase))
							continue;
						using StreamReader sr = new(ze.Open(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
						AppendParsed(BanlistManager.ParseText(sr.ReadToEnd()));
					}
				}
				catch
				{
				}
			}
		}

		catalog.AddUnrestrictedEntry();
		return catalog;
	}

	public static BanlistCatalog FromText(string lflistText)
	{
		var catalog = new BanlistCatalog();
		catalog._entries.Clear();
		catalog._byId.Clear();

		int idx = 0;
		foreach (Banlist bl in BanlistManager.ParseText(lflistText ?? ""))
		{
			if (string.IsNullOrWhiteSpace(bl.Name) || bl.Name.Equals("N/A", StringComparison.OrdinalIgnoreCase))
				continue;
			string name = bl.Name.Trim();
			string id = $"lf:{idx++}:{name}";
			var summary = new BanlistSummary(
				id,
				name,
				bl.Hash,
				bl.WhitelistOnly,
				IsUnrestricted: false,
				bl.BannedIds.Count,
				bl.LimitedIds.Count,
				bl.SemiLimitedIds.Count);
			var entry = new BanlistEntry(summary, bl);
			catalog._entries.Add(entry);
			catalog._byId[id] = entry;
			catalog._byId.TryAdd(name, entry);
		}

		catalog.AddUnrestrictedEntry();
		return catalog;
	}

	private void AddUnrestrictedEntry()
	{
		var summary = new BanlistSummary(
			UnrestrictedId,
			"N/A (无限制)",
			0U,
			IsWhitelist: false,
			IsUnrestricted: true,
			0, 0, 0);
		var entry = new BanlistEntry(summary, null);
		_entries.Add(entry);
		_byId[UnrestrictedId] = entry;
		_byId.TryAdd("N/A", entry);
	}

	public Banlist? ResolveBanlist(string? idOrName)
	{
		if (string.IsNullOrWhiteSpace(idOrName))
			return _entries[0].Banlist;
		if (_byId.TryGetValue(idOrName.Trim(), out BanlistEntry? entry))
			return entry.Banlist;
		return _entries[0].Banlist;
	}

	public BanlistSummary ResolveSummary(string? idOrName)
	{
		if (!string.IsNullOrWhiteSpace(idOrName) && _byId.TryGetValue(idOrName.Trim(), out BanlistEntry? entry))
			return entry.Summary;
		return _entries[0].Summary;
	}

	/// <summary>
	/// 严密计算卡片在指定禁限表下的可投入上限（0/1/2/3）：
	/// - 若为 <c>N/A</c>（null），所有卡均为 3；
	/// - 非白名单模式下同时检查 <paramref name="cardId"/> 与 <paramref name="alias"/>，取两者更严格（较小）配额，防止异画卡绕过；
	/// - <c>$whitelist</c> 模式下委托 <see cref="Banlist.GetQuantity(int, int)"/>，仅允许同卡异画区间继承配额。
	/// </summary>
	public static int GetStrictQuantity(Banlist? banlist, int cardId, int alias)
	{
		if (banlist is null)
			return 3;

		if (banlist.WhitelistOnly)
			return banlist.GetQuantity(cardId, alias);

		int direct = banlist.GetQuantity(cardId);
		if (alias > 0 && alias != cardId)
		{
			int aliasQty = banlist.GetQuantity(alias);
			return Math.Min(direct, aliasQty);
		}
		return direct;
	}
}
