using System.IO.Compression;
using System.Text;
using YGOProSharp.Core;

namespace EgoPro.Backend;

/// <summary>
/// 多源 <c>strings.conf</c> 系列字段目录（合并外部根目录、<c>conf/</c>、<c>Data/locales/&lt;locale&gt;/</c>、<c>expansions/*.conf</c>
/// 及 <c>.ypk/.zip</c> 扩展包内嵌 <c>strings.conf</c>），供卡片详情标签展示与 <c>@系列</c> 极速检索使用。
/// </summary>
public sealed class SetcodeCatalog
{
	private readonly Dictionary<int, string> _setnames = new();
	private readonly Dictionary<int, string> _counters = new();

	public static SetcodeCatalog Empty { get; } = new();

	public int SetnameCount => _setnames.Count;
	public int CounterCount => _counters.Count;
	public IReadOnlyDictionary<int, string> Setnames => _setnames;
	public IReadOnlyDictionary<int, string> Counters => _counters;

	public static SetcodeCatalog LoadFromMount(ExternalDataMount mount, string? extraStringsConfPath = null)
	{
		var catalog = new SetcodeCatalog();
		var filesToLoad = new List<string>();
		var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		void AddFile(string? path)
		{
			if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
				return;
			string full = Path.GetFullPath(path);
			if (seenPaths.Add(full))
				filesToLoad.Add(full);
		}

		AddFile(mount.StringsConfPath);
		if (!string.IsNullOrWhiteSpace(mount.MountedRoot) && Directory.Exists(mount.MountedRoot))
		{
			string root = mount.MountedRoot;
			AddFile(Path.Combine(root, "strings.conf"));
			AddFile(Path.Combine(root, "conf", "strings.conf"));
			AddFile(Path.Combine(root, "Data", "locales", mount.Locale, "strings.conf"));
			AddFile(Path.Combine(root, "Data", "locales", "zh-CN", "strings.conf"));

			foreach (string expName in new[] { "expansions", "Expansions" })
			{
				string expDir = Path.Combine(root, expName);
				if (!Directory.Exists(expDir))
					continue;
				try
				{
					foreach (string conf in Directory.EnumerateFiles(expDir, "*.conf", SearchOption.TopDirectoryOnly)
						.OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
					{
						if (!Path.GetFileName(conf).Equals("lflist.conf", StringComparison.OrdinalIgnoreCase))
							AddFile(conf);
					}
				}
				catch
				{
				}
			}
		}

		AddFile(extraStringsConfPath);

		foreach (string file in filesToLoad)
		{
			try
			{
				catalog.MergeText(File.ReadAllText(file, Encoding.UTF8));
			}
			catch
			{
			}
		}

		foreach (string archivePath in mount.ScriptArchives)
		{
			if (string.IsNullOrWhiteSpace(archivePath) || !File.Exists(archivePath))
				continue;
			try
			{
				using ZipArchive zip = ZipFile.OpenRead(archivePath);
				foreach (ZipArchiveEntry entry in zip.Entries)
				{
					if (!entry.Name.Equals("strings.conf", StringComparison.OrdinalIgnoreCase))
						continue;
					using StreamReader sr = new(entry.Open(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
					catalog.MergeText(sr.ReadToEnd());
				}
			}
			catch
			{
			}
		}

		return catalog;
	}

	public static SetcodeCatalog FromText(string stringsConfText)
	{
		var catalog = new SetcodeCatalog();
		catalog.MergeText(stringsConfText ?? "");
		return catalog;
	}

	public void MergeText(string text)
	{
		if (string.IsNullOrWhiteSpace(text))
			return;

		StringsConfSummary parsed = DiyPackageManager.ParseStringsConf(text);
		foreach (StringsConfEntry entry in parsed.Setnames)
		{
			if (TryParseHexOrDecCode(entry.CodeHex, out int code) && code > 0 && !string.IsNullOrWhiteSpace(entry.Name))
				_setnames[code] = entry.Name.Trim();
		}
		foreach (StringsConfEntry entry in parsed.Counters)
		{
			if (TryParseHexOrDecCode(entry.CodeHex, out int code) && code > 0 && !string.IsNullOrWhiteSpace(entry.Name))
				_counters[code] = entry.Name.Trim();
		}
	}

	private static bool TryParseHexOrDecCode(string? raw, out int code)
	{
		code = 0;
		if (string.IsNullOrWhiteSpace(raw))
			return false;
		string t = raw.Trim();
		if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
			return int.TryParse(t[2..], System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out code);
		return int.TryParse(t, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out code);
	}

	/// <summary>
	/// 解析 64 位打包 <c>card.Setcode</c>（最多 4 个 16 位字段槽位），优先命中完整 16 位子系列，未命中或为子系列时补充 12 位基础系列名。
	/// </summary>
	public IReadOnlyList<string> ResolveSetcodeNames(long packedSetcode)
	{
		if (packedSetcode == 0 || _setnames.Count == 0)
			return [];

		var names = new List<string>(4);
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		ulong raw = unchecked((ulong)packedSetcode);

		for (int slot = 0; slot < 4; slot++)
		{
			int code = (int)((raw >> (slot * 16)) & 0xFFFFUL);
			if (code == 0)
				continue;

			if (_setnames.TryGetValue(code, out string? exact) && seen.Add(exact))
				names.Add(exact);

			int baseCode = code & 0x0FFF;
			if (baseCode != code && _setnames.TryGetValue(baseCode, out string? parent) && seen.Add(parent))
				names.Add(parent);
		}

		return names;
	}

	public string FormatSearchableSetcodes(long packedSetcode)
	{
		IReadOnlyList<string> names = ResolveSetcodeNames(packedSetcode);
		return names.Count == 0 ? "" : string.Join('|', names);
	}
}
