using EgoPro.Backend.Scripting;

namespace EgoPro.Backend.CardAuthoring;

/// <summary>每个 .ers 文件只声明一张卡，描述与效果共享一份强类型输入。</summary>
internal sealed record CardDefinition(int Code, string Name, string Text, bool Monster, int Level, int Atk,
    int Def, int Race, int Attribute, bool Draw, int Amount, bool OncePerTurn)
{
    internal static CardDefinition Read(string source, string path)
    {
        var fields = new Dictionary<string, EraLiteralCall>(StringComparer.Ordinal);
        foreach (var call in EraLiteralCall.Read(source, path))
        {
            if (fields.Count == 0 && call.Name != "card") throw call.Error("文件必须从 card(卡号) 开始。");
            if (!fields.TryAdd(call.Name, call)) throw call.Error("重复声明。");
        }
        EraLiteralCall Take(string key) => fields.Remove(key, out var value)
            ? value : throw new InvalidDataException($"{path} 缺少 {key}。");
        static string Required(EraLiteralCall field)
        {
            var value = field.Text().Trim();
            return value.Length > 0 && !value.Contains('\0') ? value : throw field.Error("需要有效文本。");
        }

        int code = Take("card").Number(1, 99999999);
        string name = Required(Take("set_name"));
        string text = Required(Take("set_text"));
        var kind = Take("set_kind");
        bool monster = kind.Text() switch
        {
            "monster" => true,
            "spell" => false,
            _ => throw kind.Error("只支持 monster 或 spell。")
        };
        int level = 0, atk = 0, def = 0, race = 0, attribute = 0;
        if (monster)
        {
            level = Take("set_level").Number(1, 12);
            atk = Take("set_atk").Number(0, 99999);
            def = Take("set_def").Number(0, 99999);
            var raceArg = Take("set_race");
            race = raceArg.Text() switch
            {
                "warrior" => 1, "spellcaster" => 2, "machine" => 0x20, "dragon" => 0x2000, "cyberse" => 0x1000000,
                _ => throw raceArg.Error("未支持的种族。")
            };
            var attr = Take("set_attribute");
            attribute = attr.Text() switch
            {
                "earth" => 1, "water" => 2, "fire" => 4, "wind" => 8, "light" => 16, "dark" => 32, "divine" => 64,
                _ => throw attr.Error("未知属性。")
            };
        }

        var trigger = Take("set_trigger");
        string expected = monster ? "normal_summon" : "activate";
        if (trigger.Text() != expected) throw trigger.Error($"该类型只支持 {expected}。");
        bool once = fields.Remove("set_once_per_turn", out var limit) && limit.Flag();
        bool draw = fields.ContainsKey("draw");
        if (!draw && !fields.ContainsKey("recover"))
            throw new InvalidDataException($"{path} 需要一个 draw 或 recover 效果。");
        int amount = Take(draw ? "draw" : "recover").Number(1, draw ? 60 : 99999);
        if (fields.Count != 0) throw fields.Values.First().Error("该声明与卡片类型不符，或超出单效果范围。");
        return new(code, name, text, monster, level, atk, def, race, attribute, draw, amount, once);
    }
}
