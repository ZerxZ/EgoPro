using System.Text;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.ShopReleases;

/// <summary>按项目和已挂载目录读取发行线索，不跟随链接，不读取其他层级或写入存档。</summary>
public sealed partial class ShopReleaseCatalog
{
	private const int MaxFiles = 4096;
	private const int MaxTotalEntries = 250_000;
	private readonly ReleaseFile[] _files;
	private readonly Dictionary<int, string> _names;
	private readonly int[] _years;
	private readonly int _skipped;
	private readonly int _entries;
	private readonly bool _limited;

	private ShopReleaseCatalog(List<ReleaseFile> files, INamedCardRepository cards, int skipped, bool limited)
	{
		_skipped = skipped;
		_limited = limited;
		_files = files.OrderBy(f => f.Year).ThenBy(f => f.Day ?? DateOnly.MaxValue)
			.ThenBy(f => f.Title, StringComparer.OrdinalIgnoreCase).ThenBy(f => f.Source).ToArray();
		_years = _files.Select(f => f.Year).Distinct().ToArray();
		_entries = _files.Sum(f => f.Codes.Length);
		_names = _files.SelectMany(f => f.Codes).Distinct().ToDictionary(code => code,
			code => cards.TryGetCard(code, out var card) ? card.Name ?? "" : "");
	}

	public static ShopReleaseCatalog Read(string? projectRoot, IEnumerable<string> mountedRoots, INamedCardRepository cards)
	{
		var seen = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
		var files = new List<ReleaseFile>();
		int skipped = 0, examined = 0, entries = 0, source = -1;
		foreach (string? root in mountedRoots.Prepend(projectRoot))
		{
			source++;
			if (string.IsNullOrWhiteSpace(root)) continue;
			try
			{
				var pack = new DirectoryInfo(Path.Combine(root, "pack"));
				if (!pack.Exists || pack.Attributes.HasFlag(FileAttributes.ReparsePoint) || !seen.Add(pack.FullName)) continue;
				var options = new EnumerationOptions
				{
					MatchCasing = MatchCasing.CaseInsensitive,
					AttributesToSkip = FileAttributes.ReparsePoint,
					RecurseSubdirectories = false
				};
				foreach (var file in pack.EnumerateFiles("*.ydk", options))
				{
					if (++examined > MaxFiles) return new(files, cards, skipped, true);
					try
					{
						var release = ReleaseFile.Read(file, source);
						if (release is null) { skipped++; continue; }
						entries += release.Codes.Length;
						if (entries > MaxTotalEntries) return new(files, cards, skipped, true);
						files.Add(release);
					}
					catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException)
					{
						skipped++;
					}
				}
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
			{
				skipped++;
			}
		}
		return new(files, cards, skipped, false);
	}
}
