using System.Globalization;

namespace EgoPro.Backend.ShopReleases;

public sealed partial class ShopReleaseCatalog
{
	private const int FilePageSize = 24;
	private const int CardPageSize = 40;

	/// <summary>筛选时只读取加载好的快照。年为 0 表示全部，负值默认定位到最早年份。</summary>
	public IReadOnlyDictionary<string, object?> GetView(int year, string keyword, string selectedId, int page, int cardPage)
	{
		if (year != 0 && !_years.Contains(year)) year = _years.FirstOrDefault();
		string query = keyword.Trim();
		var results = _files.Where(file => (year == 0 || file.Year == year) && Matches(file, query)).ToArray();
		int pages = PageCount(results.Length, FilePageSize);
		page = Math.Clamp(page, 0, pages - 1);
		var rows = results.Skip(page * FilePageSize).Take(FilePageSize).ToArray();
		var selected = rows.FirstOrDefault(f => f.Id == selectedId) ?? rows.FirstOrDefault();
		return new Dictionary<string, object?>
		{
			["status"] = _files.Length == 0 ? "empty" : "ready",
			["total"] = _files.Length, ["entries"] = _entries, ["unique"] = _names.Count,
			["skipped"] = _skipped, ["limited"] = _limited,
			["year"] = year, ["years"] = _years.ToArray(), ["matches"] = results.Length,
			["page"] = page, ["pages"] = pages, ["products"] = rows.Select(Summary).ToArray(),
			["detail"] = selected is null ? new Dictionary<string, object?>() : Detail(selected, cardPage, query)
		};
	}

	private bool Matches(ReleaseFile file, string keyword) => keyword.Length == 0 ||
		file.FileName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
		file.Codes.Any(code => MatchesCard(code, keyword));

	private bool MatchesCard(int code, string keyword) => keyword.Length != 0 &&
		(_names[code].Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
		code.ToString(CultureInfo.InvariantCulture).Contains(keyword, StringComparison.Ordinal));

	private static int PageCount(int items, int size) => Math.Max(1, (items + size - 1) / size);

	private static Dictionary<string, object?> Summary(ReleaseFile file) => new()
	{
		["id"] = file.Id, ["title"] = file.Title, ["date"] = file.DateLabel,
		["annual"] = file.Day is null, ["source"] = file.Source, ["count"] = file.Codes.Length,
		["english_hint"] = file.Title.Contains("-EN", StringComparison.OrdinalIgnoreCase)
	};

	private Dictionary<string, object?> Detail(ReleaseFile file, int page, string keyword)
	{
		var info = Summary(file);
		info["filename"] = file.FileName;
		int pages = PageCount(file.Codes.Length, CardPageSize);
		if (page < 0 && keyword.Length > 0 && !file.FileName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
			page = Array.FindIndex(file.Codes, code => MatchesCard(code, keyword)) / CardPageSize;
		page = Math.Clamp(page, 0, pages - 1);
		info["page"] = page;
		info["pages"] = pages;
		int offset = page * CardPageSize;
		info["cards"] = file.Codes.Skip(offset).Take(CardPageSize).Select((code, index) =>
			new Dictionary<string, object?>
			{
				["number"] = offset + index + 1, ["code"] = code, ["name"] = _names[code],
				["matched"] = MatchesCard(code, keyword)
			}).ToArray();
		return info;
	}
}
