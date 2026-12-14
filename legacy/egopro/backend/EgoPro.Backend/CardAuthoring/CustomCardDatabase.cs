using Microsoft.Data.Sqlite;

namespace EgoPro.Backend.CardAuthoring;

/// <summary>只写新建工作目录内的 DIY 卡库，不打开决斗者挂载的数据库。</summary>
internal static class CustomCardDatabase
{
    internal static void Create(string path, IReadOnlyList<CardDefinition> cards)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        db.Open();
        using var transaction = db.BeginTransaction();
        using var command = db.CreateCommand();
        command.Transaction = transaction;
        string strings = string.Join(",", Enumerable.Range(1, 16).Select(i => $"str{i} TEXT DEFAULT ''"));
        command.CommandText = $"""
            CREATE TABLE datas(id INTEGER PRIMARY KEY,ot INTEGER,alias INTEGER,setcode INTEGER,type INTEGER,
                atk INTEGER,def INTEGER,level INTEGER,race INTEGER,attribute INTEGER,category INTEGER);
            CREATE TABLE texts(id INTEGER PRIMARY KEY,name TEXT,desc TEXT,{strings});
            """;
        command.ExecuteNonQuery();
        command.CommandText = """
            INSERT INTO datas VALUES($id,4,0,0,$type,$atk,$def,$level,$race,$attribute,$category);
            INSERT INTO texts(id,name,desc,str1) VALUES($id,$name,$desc,$desc);
            """;
        foreach (var card in cards)
        {
            command.Parameters.Clear();
            command.Parameters.AddWithValue("$id", card.Code);
            command.Parameters.AddWithValue("$type", card.Monster ? 0x21 : 0x02);
            command.Parameters.AddWithValue("$atk", card.Atk);
            command.Parameters.AddWithValue("$def", card.Def);
            command.Parameters.AddWithValue("$level", card.Level);
            command.Parameters.AddWithValue("$race", card.Race);
            command.Parameters.AddWithValue("$attribute", card.Attribute);
            // datas.category 是检索标签，和引擎 CATEGORY_* 常量使用不同位表。
            command.Parameters.AddWithValue("$category", card.Draw ? 0x0000_0100 : 0x0080_0000);
            command.Parameters.AddWithValue("$name", card.Name);
            command.Parameters.AddWithValue("$desc", card.Text);
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }
}
