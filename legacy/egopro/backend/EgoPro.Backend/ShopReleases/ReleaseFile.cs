using System.Globalization;
using System.Text;

namespace EgoPro.Backend.ShopReleases;

/// <summary>仅表示一个来源文件。年度杂项没有可推断的月日。</summary>
internal sealed record ReleaseFile(int Source, string FileName, int Year, DateOnly? Day, string Title, int[] Codes)
{
	internal string Id => $"{Source}:{FileName}";
	internal string DateLabel => Day?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
		?? Year.ToString("D4", CultureInfo.InvariantCulture);

	private const int MaxFileBytes = 256 * 1024;
	private const int MaxEntries = 4096;

	internal static ReleaseFile? Read(FileInfo file, int source)
	{
		string stem = Path.GetFileNameWithoutExtension(file.Name);
		if (!TryParseName(stem, out int year, out var day, out string title)) return null;
		if (file.Length is <= 0 or > MaxFileBytes || file.Attributes.HasFlag(FileAttributes.ReparsePoint)) return null;
		using var stream = file.Open(FileMode.Open, FileAccess.Read, FileShare.Read);
		using var reader = new StreamReader(stream, new UTF8Encoding(false, true));
		var codes = new List<int>();
		while (reader.ReadLine() is { } raw)
		{
			string line = raw.Trim();
			// 明确带有对战牌组分区的文件不能作为发行清单。
			if (line.Equals("#main", StringComparison.OrdinalIgnoreCase) ||
				line.Equals("#extra", StringComparison.OrdinalIgnoreCase) ||
				line.Equals("!side", StringComparison.OrdinalIgnoreCase)) return null;
			if (line.Length == 0 || line[0] == '#') continue;
			if (codes.Count >= MaxEntries ||
				!int.TryParse(line, NumberStyles.None, CultureInfo.InvariantCulture, out var code) || code <= 0)
				return null;
			codes.Add(code);
		}
		return codes.Count == 0 ? null : new ReleaseFile(source, file.Name, year, day, title, codes.ToArray());
	}

	private static bool TryParseName(string stem, out int year, out DateOnly? day, out string title)
	{
		year = 0;
		day = null;
		title = stem;
		if (stem.Length == 9 && stem.EndsWith("-misc", StringComparison.OrdinalIgnoreCase))
			return int.TryParse(stem.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out year) && year > 0;
		if (stem.Length < 12 || stem[10] is not (' ' or '_' or '-') ||
			!DateOnly.TryParseExact(stem.AsSpan(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture,
				DateTimeStyles.None, out var date)) return false;
		year = date.Year;
		day = date;
		title = stem[11..].Trim();
		return title.Length > 0;
	}
}
