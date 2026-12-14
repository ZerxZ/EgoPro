using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EgoPro.Backend;

public sealed class CardBookmarkListData
{
	[JsonPropertyName("name")]
	public string Name { get; set; } = CardBookmarkStore.DefaultListName;

	[JsonPropertyName("cards")]
	public List<int> Cards { get; set; } = [];
}

public sealed class CardBookmarkFileData
{
	[JsonPropertyName("schema_version")]
	public int SchemaVersion { get; set; } = 1;

	[JsonPropertyName("active_list")]
	public string ActiveList { get; set; } = CardBookmarkStore.DefaultListName;

	[JsonPropertyName("lists")]
	public List<CardBookmarkListData> Lists { get; set; } = [];
}

/// <summary>
/// 多列表自定义卡片收藏夹持久化存储（保存于便携 <c>saves/card_bookmarks.json</c>，纯 C# 零 Godot 依赖）：
/// 支持创建/重命名/删除多个命名收藏夹（如“泛用手坑”、“展开组件”），并支持右键一键分配到任意列表。
/// </summary>
public sealed class CardBookmarkStore
{
	public const string FileName = "card_bookmarks.json";
	public const string DefaultListName = "默认收藏";

	private static readonly JsonSerializerOptions s_json = new()
	{
		PropertyNameCaseInsensitive = true,
		ReadCommentHandling = JsonCommentHandling.Skip,
		AllowTrailingCommas = true,
		WriteIndented = true,
	};

	private readonly object _gate = new();
	private readonly string? _savesRoot;
	private readonly List<CardBookmarkListData> _lists = [];
	private string _activeListName = DefaultListName;

	public CardBookmarkStore(string? savesRoot = null)
	{
		_savesRoot = string.IsNullOrWhiteSpace(savesRoot) ? null : Path.GetFullPath(savesRoot);
		LoadFromDisk();
		EnsureDefaultList();
	}

	public string ActiveListName
	{
		get { lock (_gate) return _activeListName; }
		set
		{
			lock (_gate)
			{
				if (string.IsNullOrWhiteSpace(value)) return;
				CardBookmarkListData? match = FindListUnlocked(value.Trim());
				if (match is not null)
				{
					_activeListName = match.Name;
					SaveUnlocked();
				}
			}
		}
	}

	public IReadOnlyList<(string Name, int Count)> GetListSummaries()
	{
		lock (_gate)
		{
			return _lists.Select(static l => (l.Name, l.Cards.Count)).ToArray();
		}
	}

	public HashSet<int> GetCardSet(string? listName = null)
	{
		lock (_gate)
		{
			CardBookmarkListData? list = FindListUnlocked(string.IsNullOrWhiteSpace(listName) ? _activeListName : listName.Trim())
				?? _lists.FirstOrDefault();
			return list is null ? [] : [.. list.Cards];
		}
	}

	public IReadOnlyList<int> GetCardCodes(string? listName = null)
	{
		lock (_gate)
		{
			CardBookmarkListData? list = FindListUnlocked(string.IsNullOrWhiteSpace(listName) ? _activeListName : listName.Trim())
				?? _lists.FirstOrDefault();
			return list is null ? [] : list.Cards.ToArray();
		}
	}

	public bool ContainsCard(int code, string? listName = null)
	{
		if (code <= 0) return false;
		lock (_gate)
		{
			CardBookmarkListData? list = FindListUnlocked(string.IsNullOrWhiteSpace(listName) ? _activeListName : listName.Trim());
			return list is not null && list.Cards.Contains(code);
		}
	}

	public bool IsBookmarkedAnywhere(int code)
	{
		if (code <= 0) return false;
		lock (_gate)
		{
			for (int i = 0; i < _lists.Count; i++)
				if (_lists[i].Cards.Contains(code))
					return true;
			return false;
		}
	}

	public IReadOnlyList<string> GetListsContaining(int code)
	{
		if (code <= 0) return [];
		lock (_gate)
		{
			return _lists.Where(l => l.Cards.Contains(code)).Select(static l => l.Name).ToArray();
		}
	}

	public (bool Added, string ListName) ToggleCard(int code, string? listName = null)
	{
		if (code <= 0) return (false, _activeListName);
		lock (_gate)
		{
			EnsureDefaultList();
			CardBookmarkListData target = FindListUnlocked(string.IsNullOrWhiteSpace(listName) ? _activeListName : listName.Trim()) ?? _lists[0];
			int idx = target.Cards.IndexOf(code);
			bool added;
			if (idx >= 0)
			{
				target.Cards.RemoveAt(idx);
				added = false;
			}
			else
			{
				target.Cards.Insert(0, code);
				added = true;
			}
			SaveUnlocked();
			return (added, target.Name);
		}
	}

	public (bool Success, string Message) CreateList(string? name, int initialCardCode = 0)
	{
		string clean = (name ?? "").Trim();
		if (clean.Length == 0)
			return (false, "收藏夹名称不能为空。");
		if (clean.Length > 32)
			clean = clean[..32].Trim();

		lock (_gate)
		{
			if (FindListUnlocked(clean) is not null)
				return (false, $"已存在同名收藏夹「{clean}」。");

			var entry = new CardBookmarkListData { Name = clean };
			if (initialCardCode > 0)
				entry.Cards.Add(initialCardCode);
			_lists.Add(entry);
			_activeListName = clean;
			SaveUnlocked();
			return (true, $"已创建收藏夹「{clean}」");
		}
	}

	public (bool Success, string Message) DeleteList(string name)
	{
		lock (_gate)
		{
			if (_lists.Count <= 1)
				return (false, "至少需保留 1 个收藏夹。");
			CardBookmarkListData? target = FindListUnlocked(name);
			if (target is null)
				return (false, "未找到目标收藏夹。");
			_lists.Remove(target);
			if (string.Equals(_activeListName, target.Name, StringComparison.OrdinalIgnoreCase))
				_activeListName = _lists[0].Name;
			SaveUnlocked();
			return (true, $"已删除收藏夹「{target.Name}」");
		}
	}

	private CardBookmarkListData? FindListUnlocked(string name) =>
		_lists.FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));

	private void EnsureDefaultList()
	{
		if (_lists.Count == 0)
		{
			_lists.Add(new CardBookmarkListData { Name = DefaultListName });
			_activeListName = DefaultListName;
		}
		else if (FindListUnlocked(_activeListName) is null)
		{
			_activeListName = _lists[0].Name;
		}
	}

	private void LoadFromDisk()
	{
		if (string.IsNullOrWhiteSpace(_savesRoot))
			return;
		string path = Path.Combine(_savesRoot, FileName);
		if (!File.Exists(path))
			return;
		try
		{
			string json = File.ReadAllText(path, Encoding.UTF8);
			CardBookmarkFileData? data = JsonSerializer.Deserialize<CardBookmarkFileData>(json, s_json);
			if (data is null) return;
			_lists.Clear();
			foreach (CardBookmarkListData l in data.Lists)
			{
				if (string.IsNullOrWhiteSpace(l.Name)) continue;
				l.Name = l.Name.Trim();
				l.Cards = l.Cards.Where(static c => c > 0).Distinct().ToList();
				_lists.Add(l);
			}
			if (!string.IsNullOrWhiteSpace(data.ActiveList))
				_activeListName = data.ActiveList.Trim();
		}
		catch
		{
		}
	}

	private void SaveUnlocked()
	{
		if (string.IsNullOrWhiteSpace(_savesRoot))
			return;
		try
		{
			Directory.CreateDirectory(_savesRoot);
			string path = Path.Combine(_savesRoot, FileName);
			var payload = new CardBookmarkFileData
			{
				ActiveList = _activeListName,
				Lists = _lists,
			};
			string json = JsonSerializer.Serialize(payload, s_json);
			File.WriteAllText(path, json, new UTF8Encoding(false));
		}
		catch
		{
		}
	}
}
