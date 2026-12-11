using System.Collections.Concurrent;
using System.Text.Json;

namespace EgoPro.Backend;

/// <summary>
/// EgoPro 统一角色/怪兽四性别枚举规范：
/// <list type="bullet">
///   <item><see cref="Genderless"/>（无性别）— <b>默认所有怪兽卡片均为无性别</b>，除非外部 EraScript 项目显式覆写；</item>
///   <item><see cref="Male"/>（男性）；</item>
///   <item><see cref="Female"/>（女性）；</item>
///   <item><see cref="Futanari"/>（扶她）。</item>
/// </list>
/// </summary>
public enum EraGender
{
    Genderless = 0,
    Male = 1,
    Female = 2,
    Futanari = 3,
}

public static class EraGenderRules
{
    public const string DefaultPlayerName = "决斗者";
    public const EraGender DefaultPlayerGender = EraGender.Male;
    public const EraGender DefaultMonsterGender = EraGender.Genderless;

    public const string LauncherComplianceNotice =
        "EgoPro / EgoAlterSphere 为受《游戏王》系列启发的非官方纯 2D 规则模拟器与外部 EraScript 项目启动器。" +
        "《游戏王》漫画原作为高桥和希，相关原作与知识产权归高桥和希 / Studio Dice、集英社、KONAMI（科乐美）等原权利方所有；" +
        "本项目与原作者、原版权方及关联公司无任何官方关联或授权关系。" +
        "本项目不作个人归属宣示，代码与框架的开放与复用采用 EDOPro License（上游依赖如 EraScript、YGOProSharp 等各自遵守其自身许可）。" +
        "本仓库与打包发行物不包含、不分发任何第三方受版权保护的卡图、音频、立绘或官方文本，仅供个人学习与免费体验，严禁用于任何商业用途。";

    public static readonly IReadOnlyList<EraGender> AllGenders =
    [
        EraGender.Male,
        EraGender.Female,
        EraGender.Futanari,
        EraGender.Genderless,
    ];

    public static string ToKey(this EraGender gender) => gender switch
    {
        EraGender.Male => "male",
        EraGender.Female => "female",
        EraGender.Futanari => "futanari",
        _ => "genderless",
    };

    public static string ToDisplayName(this EraGender gender) => gender switch
    {
        EraGender.Male => "男性",
        EraGender.Female => "女性",
        EraGender.Futanari => "扶她",
        _ => "无性别",
    };

    public static EraGender Parse(string? raw, EraGender fallback = EraGender.Genderless)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return fallback;

        return raw.Trim().ToLowerInvariant() switch
        {
            "male" or "m" or "man" or "boy" or "男性" or "男" => EraGender.Male,
            "female" or "f" or "woman" or "girl" or "女性" or "女" => EraGender.Female,
            "futanari" or "futa" or "herm" or "扶她" or "扶他" or "双性" => EraGender.Futanari,
            "genderless" or "none" or "neutral" or "agender" or "无性别" or "无" => EraGender.Genderless,
            _ => fallback,
        };
    }

    /// <summary>
    /// 根据玩家四性别自动生成口上/剧场通用的称呼词表（供 EraScript 全局变量与 {placeholder} 展开使用）。
    /// </summary>
    public static EraGenderHonorifics GetHonorifics(this EraGender gender) => gender switch
    {
        EraGender.Male => new EraGenderHonorifics(
            Formal: "决斗者先生",
            Close: "决斗者君",
            Sibling: "哥哥",
            DuelistSibling: "决斗者哥哥",
            Tease: "杂鱼哥哥",
            Pronoun: "他"),
        EraGender.Female => new EraGenderHonorifics(
            Formal: "决斗者小姐",
            Close: "决斗者桑",
            Sibling: "姐姐",
            DuelistSibling: "决斗者姐姐",
            Tease: "杂鱼姐姐",
            Pronoun: "她"),
        EraGender.Futanari => new EraGenderHonorifics(
            Formal: "决斗者小姐",
            Close: "决斗者君",
            Sibling: "姐姐",
            DuelistSibling: "决斗者姐姐",
            Tease: "杂鱼姐姐",
            Pronoun: "她"),
        _ => new EraGenderHonorifics(
            Formal: "决斗者阁下",
            Close: "决斗者",
            Sibling: "前辈",
            DuelistSibling: "决斗者前辈",
            Tease: "杂鱼前辈",
            Pronoun: "Ta"),
    };
}

/// <summary>玩家四性别自适应称呼词集（统一注入 EraScript 运行时全局变量）。</summary>
public readonly record struct EraGenderHonorifics(
    string Formal,
    string Close,
    string Sibling,
    string DuelistSibling,
    string Tease,
    string Pronoun);

/// <summary>
/// 玩家身份档案：玩家永远是独立“玩家”，而非任何固定 NPC（如 Alice / Aria）。
/// </summary>
public sealed record EraPlayerProfile(
    string Name = EraGenderRules.DefaultPlayerName,
    EraGender Gender = EraGenderRules.DefaultPlayerGender,
    string PortraitId = PlayerPortraitCatalog.DefaultMalePortraitId);

/// <summary>
/// 怪兽性别注册表：<b>默认全部怪兽为无性别（<see cref="EraGender.Genderless"/>）</b>，
/// 仅当外部 EraScript 项目 / Mod 显式注册覆盖时才返回指定性别。
/// </summary>
public sealed class EraMonsterGenderRegistry
{
    private readonly ConcurrentDictionary<int, EraGender> _overrides = new();

    public EraGender GetMonsterGender(int cardCode)
    {
        if (cardCode > 0 && _overrides.TryGetValue(cardCode, out EraGender custom))
            return custom;
        return EraGenderRules.DefaultMonsterGender;
    }

    public void SetMonsterGenderOverride(int cardCode, EraGender gender)
    {
        if (cardCode <= 0) return;
        if (gender == EraGenderRules.DefaultMonsterGender)
            _overrides.TryRemove(cardCode, out _);
        else
            _overrides[cardCode] = gender;
    }

    public void ClearOverrides() => _overrides.Clear();

    public int OverrideCount => _overrides.Count;

    public IReadOnlyDictionary<int, EraGender> SnapshotOverrides() =>
        new Dictionary<int, EraGender>(_overrides);

    /// <summary>
    /// 从外部项目 <c>data/</c> 与 <c>mods/*/data/</c> 中的 <c>monster_genders.json</c> 热加载怪兽性别覆写；
    /// 未列出的怪兽始终自动保持默认「无性别」。
    /// </summary>
    public int ReloadFromDataFiles(IReadOnlyList<string> dataFiles)
    {
        _overrides.Clear();
        int applied = 0;

        foreach (string file in dataFiles)
        {
            if (!Path.GetFileName(file).Equals("monster_genders.json", StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(file))
                continue;

            try
            {
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
                if (!doc.RootElement.TryGetProperty("overrides", out JsonElement ov) ||
                    ov.ValueKind != JsonValueKind.Object)
                    continue;

                foreach (JsonProperty prop in ov.EnumerateObject())
                {
                    if (int.TryParse(prop.Name, out int code) && code > 0 && prop.Value.ValueKind == JsonValueKind.String)
                    {
                        EraGender g = EraGenderRules.Parse(prop.Value.GetString(), EraGender.Genderless);
                        SetMonsterGenderOverride(code, g);
                        if (g != EraGender.Genderless) applied++;
                    }
                }
            }
            catch
            {
                // 忽略格式损坏的覆写文件，保留其他有效配置
            }
        }

        return applied;
    }
}
