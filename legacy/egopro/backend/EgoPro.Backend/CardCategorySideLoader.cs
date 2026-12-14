using Microsoft.Data.Sqlite;

namespace EgoPro.Backend;

/// <summary>
/// 轻量读取 <c>cards.cdb</c> 中 <c>datas.category</c> 32 位效果分类位掩码（零上游修改，毫秒级只读扫描），
/// 并提供标准 32 项效果分类标签表供筛选面板使用。
/// </summary>
public static class CardCategorySideLoader
{
	public static readonly (string Label, uint Bit)[] AllCategories =
	[
		("魔陷破坏", 0x0000_0001U),
		("怪兽破坏", 0x0000_0002U),
		("除外", 0x0000_0004U),
		("送去墓地", 0x0000_0008U),
		("返回手卡", 0x0000_0010U),
		("返回卡组", 0x0000_0020U),
		("手卡破坏", 0x0000_0040U),
		("卡组破坏", 0x0000_0080U),
		("抽卡辅助", 0x0000_0100U),
		("卡组检索", 0x0000_0200U),
		("卡片回收", 0x0000_0400U),
		("表示形式", 0x0000_0800U),
		("控制权", 0x0000_1000U),
		("攻守变化", 0x0000_2000U),
		("穿刺伤害", 0x0000_4000U),
		("多次攻击", 0x0000_8000U),
		("攻击限制", 0x0001_0000U),
		("直接攻击", 0x0002_0000U),
		("特殊召唤", 0x0004_0000U),
		("衍生物", 0x0008_0000U),
		("种族相关", 0x0010_0000U),
		("属性相关", 0x0020_0000U),
		("LP伤害", 0x0040_0000U),
		("LP回复", 0x0080_0000U),
		("破坏耐性", 0x0100_0000U),
		("效果耐性", 0x0200_0000U),
		("指示物", 0x0400_0000U),
		("赌博/骰硬币", 0x0800_0000U),
		("融合相关", 0x1000_0000U),
		("同调相关", 0x2000_0000U),
		("超量相关", 0x4000_0000U),
		("效果无效", 0x8000_0000U),
	];

	public static Dictionary<int, uint> LoadCategories(IEnumerable<string>? databasePaths)
	{
		var map = new Dictionary<int, uint>(4096);
		if (databasePaths is null)
			return map;

		foreach (string path in databasePaths)
		{
			if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
				continue;

			try
			{
				var csb = new SqliteConnectionStringBuilder
				{
					DataSource = path,
					Mode = SqliteOpenMode.ReadOnly,
					Cache = SqliteCacheMode.Private,
				};
				using var conn = new SqliteConnection(csb.ToString());
				conn.Open();
				using SqliteCommand cmd = conn.CreateCommand();
				cmd.CommandText = "SELECT id, category FROM datas WHERE category != 0";
				using SqliteDataReader reader = cmd.ExecuteReader();
				while (reader.Read())
				{
					int id = reader.GetInt32(0);
					long rawCat = reader.IsDBNull(1) ? 0L : reader.GetInt64(1);
					if (id > 0 && rawCat != 0L)
						map[id] = unchecked((uint)rawCat);
				}
			}
			catch
			{
			}
		}

		return map;
	}
}
