using EgoPro.Backend.Content;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

/// <summary>
/// 100% 原创演示卡包与卡组加载适配器（遵循 AGENTS.md 第 3 节零科乐美素材铁律，卡号段 90000101+）。
/// 所有卡片与初始卡组定义优先由外部 EraScript（<c>data/cards/starlight_and_ego.erc</c> 及启用 Mod 的 <c>data/cards/*.erc</c>）编译加载，
/// C# 层仅保留极简孤立单测兜底，不再把卡表与游戏工程写死在 C# 中。
/// </summary>
public static class OriginalStarlightPack
{
    public const int AriaAceCode = 90000101;
    public const int LeonAceCode = 90000102;

    private static readonly DiyCardEntry[] s_fallbackEntries =
    [
        // 通常怪兽（Type = 0x11 = Monster | Normal，无需外部 constant.lua 即可在裸 ocgcore 运行）
        new()
        {
            Id = AriaAceCode, Ot = 0x4, Type = 0x11, Level = 7, Race = 0x2, Attribute = 0x10,
            Attack = 2500, Defense = 2100,
            Name = "星光魔导士 艾莉娅",
            Desc = "驻守星辉街角卡店的投影精灵。能够编织星芒回路，照亮搭档前行的决斗舞台。"
        },
        new()
        {
            Id = LeonAceCode, Ot = 0x4, Type = 0x11, Level = 7, Race = 0x20, Attribute = 0x10,
            Attack = 2600, Defense = 2000,
            Name = "苍雷战骑 雷欧",
            Desc = "驾驭高压雷霆装甲的前卫骑士，以压倒性的正面火力粉碎一切防线。"
        },
        new()
        {
            Id = 90000103, Ot = 0x4, Type = 0x11, Level = 4, Race = 0x2, Attribute = 0x10,
            Attack = 1850, Defense = 1200,
            Name = "星光见习生 琥珀",
            Desc = "在星光咖啡馆一边研习魔导阵一边调配浓缩咖啡的元气少女。"
        },
        new()
        {
            Id = 90000104, Ot = 0x4, Type = 0x11, Level = 4, Race = 0x4, Attribute = 0x2,
            Attack = 1600, Defense = 1900,
            Name = "星光司书 鸢尾",
            Desc = "静静守护星象古籍的司书精灵，擅长构筑坚不可摧的星幕结界。"
        },
        new()
        {
            Id = 90000105, Ot = 0x4, Type = 0x11, Level = 4, Race = 0x1, Attribute = 0x10,
            Attack = 1900, Defense = 1000,
            Name = "棱镜剑士 诺亚",
            Desc = "手持折射星芒之剑的年轻剑士，斩击快如流星。"
        },
        new()
        {
            Id = 90000106, Ot = 0x4, Type = 0x11, Level = 4, Race = 0x20, Attribute = 0x8,
            Attack = 1800, Defense = 1600,
            Name = "疾风侦察机 隼影",
            Desc = "穿梭于星辉街区上空的自律高速侦察机。"
        },
        new()
        {
            Id = 90000107, Ot = 0x4, Type = 0x11, Level = 4, Race = 0x4000, Attribute = 0x1,
            Attack = 1400, Defense = 2100,
            Name = "方晶重盾卫 塔罗斯",
            Desc = "由高密度星辉岩晶构筑的重装守卫，能稳稳挡下猛烈冲击。"
        },
        new()
        {
            Id = 90000108, Ot = 0x4, Type = 0x11, Level = 6, Race = 0x2, Attribute = 0x20,
            Attack = 2300, Defense = 1500,
            Name = "夜幕占星师 塞蕾娜",
            Desc = "在雨夜屋顶观测星轨的占星师，一击逆转僵局。"
        },
        // 原创效果魔法卡（纯数值常量 ocgcore Lua，零外部依赖）
        new()
        {
            Id = 90000109, Ot = 0x4, Type = 0x2, Level = 0, Race = 0, Attribute = 0,
            Attack = 0, Defense = 0,
            Name = "星光咖啡特调",
            Desc = "①：自己回复1000基本分，那之后自己从卡组抽1张。"
        },
        new()
        {
            Id = 90000110, Ot = 0x4, Type = 0x10002, Level = 0, Race = 0, Attribute = 0,
            Attack = 0, Defense = 0,
            Name = "棱镜增幅矩阵",
            Desc = "①：以自己场上1只表侧表示怪兽为对象才能发动。那只怪兽的攻击力直到回合结束时上升700。"
        },
    ];

    private static IReadOnlyList<DiyCardEntry> ResolveAllCardEntries(EraGameContentSnapshot? content = null)
    {
        EraGameContentSnapshot snap = content ?? EraGameContentRegistry.GetOrLoadDefault();
        if (snap.HasCardContent)
            return snap.Cards.Select(static c => c.ToDiyCardEntry()).ToList();

        return s_fallbackEntries.Concat(OriginalEgoArchetypePack.Entries).ToList();
    }

    public static InMemoryCardRepository CreateCardRepository(EraGameContentSnapshot? content = null) =>
        new(ResolveAllCardEntries(content).Select(static e => e.ToCard()));

    public static InMemoryNamedCardRepository CreateNamedCardRepository(EraGameContentSnapshot? content = null) =>
        new(ResolveAllCardEntries(content).Select(static e => e.ToNamedCard()));

    public static InMemoryScriptProvider CreateScriptProvider()
    {
        var provider = new InMemoryScriptProvider();
        OriginalEgoArchetypePack.RegisterScripts(provider);

        // c90000109: 星光咖啡特调 — 回复 1000 LP + 抽 1 张（纯 ocgcore 数值常量，不依赖 constant.lua）
        provider.RegisterText("c90000109.lua", """
            local s, id = {}, 90000109
            function c90000109.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetCategory(0x8000 + 0x100) -- CATEGORY_RECOVER + CATEGORY_DRAW
                e1:SetType(0x0010)             -- EFFECT_TYPE_ACTIVATE
                e1:SetCode(1002)               -- EVENT_FREE_CHAIN
                e1:SetTarget(s.target)
                e1:SetOperation(s.activate)
                c:RegisterEffect(e1)
            end
            function s.target(e, tp, eg, ep, ev, re, r, rp, chk)
                if chk == 0 then return Duel.IsPlayerCanDraw(tp, 1) end
                Duel.SetOperationInfo(0, 0x8000, nil, 0, tp, 1000)
                Duel.SetOperationInfo(0, 0x100, nil, 0, tp, 1)
            end
            function s.activate(e, tp, eg, ep, ev, re, r, rp)
                if Duel.Recover(tp, 1000, 0x40) > 0 then
                    Duel.Draw(tp, 1, 0x40)
                end
            end
            """);

        // c90000110: 棱镜增幅矩阵 — 速攻魔法，选己方 1 只表侧怪兽直到回合结束 ATK +700
        provider.RegisterText("c90000110.lua", """
            local s, id = {}, 90000110
            function c90000110.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetCategory(0x2000)         -- CATEGORY_ATKCHANGE
                e1:SetType(0x0010)             -- EFFECT_TYPE_ACTIVATE
                e1:SetProperty(0x0010)         -- EFFECT_FLAG_CARD_TARGET
                e1:SetCode(1002)               -- EVENT_FREE_CHAIN
                e1:SetTarget(s.target)
                e1:SetOperation(s.activate)
                c:RegisterEffect(e1)
            end
            function s.filter(c)
                return c:IsFaceup()
            end
            function s.target(e, tp, eg, ep, ev, re, r, rp, chk, chkc)
                if chkc then return chkc:IsLocation(0x04) and chkc:IsControler(tp) and s.filter(chkc) end
                if chk == 0 then return Duel.IsExistingTarget(s.filter, tp, 0x04, 0, 1, nil) end
                Duel.Hint(3, tp, 511)
                Duel.SelectTarget(tp, s.filter, tp, 0x04, 0, 1, 1, nil)
            end
            function s.activate(e, tp, eg, ep, ev, re, r, rp)
                local tc = Duel.GetFirstTarget()
                if tc and tc:IsRelateToEffect(e) and tc:IsFaceup() then
                    local e1 = Effect.CreateEffect(e:GetHandler())
                    e1:SetType(0x0001)         -- EFFECT_TYPE_SINGLE
                    e1:SetCode(100)            -- EFFECT_UPDATE_ATTACK
                    e1:SetValue(700)
                    e1:SetReset(0x1fe0000 + 0x00400000) -- RESET_EVENT+RESETS_STANDARD+RESET_PHASE+PHASE_END
                    tc:RegisterEffect(e1)
                end
            end
            """);

        return provider;
    }

    public static YdkDeckData CreateAriaStarterDeck(EraGameContentSnapshot? content = null)
    {
        EraGameContentSnapshot snap = content ?? EraGameContentRegistry.GetOrLoadDefault();
        EraStarterDeckDef? fromErc = snap.StarterDecks.FirstOrDefault(static d => string.Equals(d.Id, "builtin:starlight_aria", StringComparison.OrdinalIgnoreCase));
        if (fromErc is { MainCardCodes.Count: > 0 })
            return new YdkDeckData("Starlight_Aria", fromErc.MainCardCodes.ToList(), fromErc.ExtraCardCodes.ToList(), fromErc.SideCardCodes.ToList(), []);

        List<int> main = new(40);
        AddCopies(main, AriaAceCode, 3);
        AddCopies(main, 90000108, 3);
        AddCopies(main, 90000103, 3);
        AddCopies(main, 90000104, 3);
        AddCopies(main, 90000105, 3);
        AddCopies(main, 90000106, 3);
        AddCopies(main, 90000107, 3);
        AddCopies(main, 90000109, 3);
        AddCopies(main, 90000110, 3);
        int[] fillers = [90000103, 90000105, 90000106, 90000104, 90000107, 90000109, 90000110, 90000103, 90000105, 90000106, 90000104, 90000107, 90000105];
        main.AddRange(fillers);
        return new YdkDeckData("Starlight_Aria", main, [], [], []);
    }

    public static YdkDeckData CreateLeonVanguardDeck(EraGameContentSnapshot? content = null)
    {
        EraGameContentSnapshot snap = content ?? EraGameContentRegistry.GetOrLoadDefault();
        EraStarterDeckDef? fromErc = snap.StarterDecks.FirstOrDefault(static d => string.Equals(d.Id, "builtin:vanguard_leon", StringComparison.OrdinalIgnoreCase));
        if (fromErc is { MainCardCodes.Count: > 0 })
            return new YdkDeckData("Vanguard_Leon", fromErc.MainCardCodes.ToList(), fromErc.ExtraCardCodes.ToList(), fromErc.SideCardCodes.ToList(), []);

        List<int> main = new(40);
        AddCopies(main, LeonAceCode, 3);
        AddCopies(main, 90000108, 3);
        AddCopies(main, 90000105, 3);
        AddCopies(main, 90000106, 3);
        AddCopies(main, 90000103, 3);
        AddCopies(main, 90000107, 3);
        AddCopies(main, 90000104, 3);
        AddCopies(main, 90000109, 3);
        AddCopies(main, 90000110, 3);
        int[] fillers = [90000105, 90000106, 90000103, 90000107, 90000105, 90000106, 90000110, 90000109, 90000105, 90000106, 90000103, 90000107, 90000106];
        main.AddRange(fillers);
        return new YdkDeckData("Vanguard_Leon", main, [], [], []);
    }

    private static void AddCopies(List<int> target, int code, int count)
    {
        for (int i = 0; i < count; i++)
            target.Add(code);
    }
}
