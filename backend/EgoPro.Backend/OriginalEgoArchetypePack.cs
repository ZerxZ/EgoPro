using EgoPro.Backend.Content;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

/// <summary>
/// 100% 原创「Ego（自我）」系列怪兽卡 / 魔法卡 / 陷阱卡扩展包（卡号段 90000201–90000215，零科乐美版权素材）。
/// 遵循 AGENTS.md 第 3 与 3.5 节铁律：所有怪兽卡默认无性别（<see cref="EraGender.Genderless"/>），
/// 全部效果脚本使用纯数值 OCG 常量，无需外部 <c>constant.lua</c> 即可在原生 <c>ocgcore</c> 实战对局中稳定触发！
/// </summary>
public static class OriginalEgoArchetypePack
{
    public const int EgoSetcode = 0x0E60;
    public const int EgoAceDragonCode = 90000208;

    private static readonly DiyCardEntry[] s_entries =
    [
        // ---------------- Ego 怪兽卡 (90000201–90000208) ----------------
        new()
        {
            Id = 90000201, Ot = 0x4, Setcode = EgoSetcode, Type = 0x21, Level = 4, Race = 0x100000, Attribute = 0x10,
            Attack = 1700, Defense = 1400,
            Name = "Ego·初醒观测者",
            Desc = "①：这张卡召唤成功时才能发动。自己从卡组抽1张。"
        },
        new()
        {
            Id = 90000202, Ot = 0x4, Setcode = EgoSetcode, Type = 0x21, Level = 4, Race = 0x20, Attribute = 0x1,
            Attack = 1800, Defense = 1500,
            Name = "Ego·方晶构筑师",
            Desc = "①：这张卡召唤成功时才能发动。自己回复800基本分。"
        },
        new()
        {
            Id = 90000203, Ot = 0x4, Setcode = EgoSetcode, Type = 0x21, Level = 4, Race = 0x2, Attribute = 0x8,
            Attack = 1600, Defense = 1900,
            Name = "Ego·箱庭守望者",
            Desc = "①：这张卡召唤成功时才能发动。给与对方500伤害。"
        },
        new()
        {
            Id = 90000204, Ot = 0x4, Setcode = EgoSetcode, Type = 0x11, Level = 4, Race = 0x1, Attribute = 0x20,
            Attack = 1950, Defense = 1100,
            Name = "Ego·星轨先锋",
            Desc = "穿梭在以打牌裁决一切的 Ego 宇宙中的高速决斗先锋，以纯粹的直觉撕开对手防线。"
        },
        new()
        {
            Id = 90000205, Ot = 0x4, Setcode = EgoSetcode, Type = 0x1021, Level = 3, Race = 0x100000, Attribute = 0x10,
            Attack = 1300, Defense = 1200,
            Name = "Ego·共鸣调律者",
            Desc = "①：这张卡召唤成功时，以自己场上1只表侧表示怪兽为对象才能发动。那只怪兽的攻击力直到回合结束时上升600。"
        },
        new()
        {
            Id = 90000206, Ot = 0x4, Setcode = EgoSetcode, Type = 0x21, Level = 6, Race = 0x2, Attribute = 0x20,
            Attack = 2400, Defense = 2000,
            Name = "Ego·次元仲裁官",
            Desc = "①：这张卡召唤成功时，以对方场上1只表侧表示怪兽为对象才能发动。那只怪兽破坏。"
        },
        new()
        {
            Id = 90000207, Ot = 0x4, Setcode = EgoSetcode, Type = 0x21, Level = 7, Race = 0x20, Attribute = 0x10,
            Attack = 2700, Defense = 2200,
            Name = "Ego·王座主宰者",
            Desc = "①：这张卡召唤成功时才能发动。自己回复1000基本分，给与对方600伤害。"
        },
        new()
        {
            Id = EgoAceDragonCode, Ot = 0x4, Setcode = EgoSetcode, Type = 0x21, Level = 8, Race = 0x2000, Attribute = 0x20,
            Attack = 3000, Defense = 2500,
            Name = "Ego·终焉箱庭龙",
            Desc = "①：1回合1次，自己主要阶段才能发动。自己从卡组抽1张，这张卡的攻击力直到回合结束时上升500。"
        },

        // ---------------- Ego 魔法卡 (90000209–90000212) ----------------
        new()
        {
            Id = 90000209, Ot = 0x4, Setcode = EgoSetcode, Type = 0x2, Level = 0, Race = 0, Attribute = 0,
            Attack = 0, Defense = 0,
            Name = "Ego·箱庭展开",
            Desc = "①：自己回复600基本分，那之后自己从卡组抽2张。"
        },
        new()
        {
            Id = 90000210, Ot = 0x4, Setcode = EgoSetcode, Type = 0x2, Level = 0, Race = 0, Attribute = 0,
            Attack = 0, Defense = 0,
            Name = "Ego·规则仲裁",
            Desc = "①：以对方场上1只表侧表示怪兽为对象才能发动。那只怪兽破坏。"
        },
        new()
        {
            Id = 90000211, Ot = 0x4, Setcode = EgoSetcode, Type = 0x10002, Level = 0, Race = 0, Attribute = 0,
            Attack = 0, Defense = 0,
            Name = "Ego·决斗共鸣增幅",
            Desc = "①：以自己场上1只表侧表示怪兽为对象才能发动。那只怪兽的攻击力直到回合结束时上升1000。"
        },
        new()
        {
            Id = 90000212, Ot = 0x4, Setcode = EgoSetcode, Type = 0x2, Level = 0, Race = 0, Attribute = 0,
            Attack = 0, Defense = 0,
            Name = "Ego·星辉苏生回路",
            Desc = "①：以自己墓地1只怪兽为对象才能发动。那只怪兽在自己场上特殊召唤。"
        },

        // ---------------- Ego 陷阱卡 (90000213–90000215) ----------------
        new()
        {
            Id = 90000213, Ot = 0x4, Setcode = EgoSetcode, Type = 0x4, Level = 0, Race = 0, Attribute = 0,
            Attack = 0, Defense = 0,
            Name = "Ego·逆转障壁",
            Desc = "①：对方怪兽的攻击宣言时才能发动。那次攻击无效，给与对方600伤害。"
        },
        new()
        {
            Id = 90000214, Ot = 0x4, Setcode = EgoSetcode, Type = 0x4, Level = 0, Race = 0, Attribute = 0,
            Attack = 0, Defense = 0,
            Name = "Ego·箱庭封锁阵",
            Desc = "①：以对方场上1只表侧攻击表示怪兽为对象才能发动。那只怪兽破坏。"
        },
        new()
        {
            Id = 90000215, Ot = 0x4, Setcode = EgoSetcode, Type = 0x4, Level = 0, Race = 0, Attribute = 0,
            Attack = 0, Defense = 0,
            Name = "Ego·共鸣反击波",
            Desc = "①：自己回复1200基本分，那之后自己从卡组抽1张。"
        },
    ];

    public static IReadOnlyList<DiyCardEntry> Entries
    {
        get
        {
            EraGameContentSnapshot snap = EraGameContentRegistry.GetOrLoadDefault();
            var fromErc = snap.Cards.Where(static c => c.Setcode == EgoSetcode || (c.Id >= 90000201 && c.Id <= 90000299))
                .Select(static c => c.ToDiyCardEntry())
                .ToList();
            return fromErc.Count > 0 ? fromErc : s_entries;
        }
    }

    public static void RegisterScripts(InMemoryScriptProvider provider)
    {
        // c90000201: Ego·初醒观测者 — 召唤抽 1
        provider.RegisterText("c90000201.lua", """
            local s = {}
            function c90000201.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetCategory(0x100)
                e1:SetType(0x0001 + 0x0080)
                e1:SetProperty(0x10000)
                e1:SetCode(1100)
                e1:SetTarget(s.tg)
                e1:SetOperation(s.op)
                c:RegisterEffect(e1)
            end
            function s.tg(e, tp, eg, ep, ev, re, r, rp, chk)
                if chk == 0 then return Duel.IsPlayerCanDraw(tp, 1) end
                Duel.SetOperationInfo(0, 0x100, nil, 0, tp, 1)
            end
            function s.op(e, tp, eg, ep, ev, re, r, rp)
                Duel.Draw(tp, 1, 0x40)
            end
            """);

        // c90000202: Ego·方晶构筑师 — 召唤回血 800
        provider.RegisterText("c90000202.lua", """
            local s = {}
            function c90000202.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetCategory(0x8000)
                e1:SetType(0x0001 + 0x0080)
                e1:SetProperty(0x10000)
                e1:SetCode(1100)
                e1:SetTarget(s.tg)
                e1:SetOperation(s.op)
                c:RegisterEffect(e1)
            end
            function s.tg(e, tp, eg, ep, ev, re, r, rp, chk)
                if chk == 0 then return true end
                Duel.SetOperationInfo(0, 0x8000, nil, 0, tp, 800)
            end
            function s.op(e, tp, eg, ep, ev, re, r, rp)
                Duel.Recover(tp, 800, 0x40)
            end
            """);

        // c90000203: Ego·箱庭守望者 — 召唤烧血 500
        provider.RegisterText("c90000203.lua", """
            local s = {}
            function c90000203.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetCategory(0x4000)
                e1:SetType(0x0001 + 0x0080)
                e1:SetProperty(0x10000)
                e1:SetCode(1100)
                e1:SetTarget(s.tg)
                e1:SetOperation(s.op)
                c:RegisterEffect(e1)
            end
            function s.tg(e, tp, eg, ep, ev, re, r, rp, chk)
                if chk == 0 then return true end
                Duel.SetOperationInfo(0, 0x4000, nil, 0, 1 - tp, 500)
            end
            function s.op(e, tp, eg, ep, ev, re, r, rp)
                Duel.Damage(1 - tp, 500, 0x40)
            end
            """);

        // c90000205: Ego·共鸣调律者 — 召唤选己方 1 怪 ATK +600
        provider.RegisterText("c90000205.lua", """
            local s = {}
            function c90000205.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetCategory(0x2000)
                e1:SetType(0x0001 + 0x0080)
                e1:SetProperty(0x0010 + 0x10000)
                e1:SetCode(1100)
                e1:SetTarget(s.tg)
                e1:SetOperation(s.op)
                c:RegisterEffect(e1)
            end
            function s.flt(c) return c:IsFaceup() end
            function s.tg(e, tp, eg, ep, ev, re, r, rp, chk, chkc)
                if chkc then return chkc:IsLocation(0x04) and chkc:IsControler(tp) and s.flt(chkc) end
                if chk == 0 then return Duel.IsExistingTarget(s.flt, tp, 0x04, 0, 1, nil) end
                Duel.SelectTarget(tp, s.flt, tp, 0x04, 0, 1, 1, nil)
            end
            function s.op(e, tp, eg, ep, ev, re, r, rp)
                local tc = Duel.GetFirstTarget()
                if tc and tc:IsRelateToEffect(e) and tc:IsFaceup() then
                    local e1 = Effect.CreateEffect(e:GetHandler())
                    e1:SetType(0x0001)
                    e1:SetCode(100)
                    e1:SetValue(600)
                    e1:SetReset(0x1fe0000 + 0x00400000)
                    tc:RegisterEffect(e1)
                end
            end
            """);

        // c90000206: Ego·次元仲裁官 — 召唤破坏对方 1 表侧怪
        provider.RegisterText("c90000206.lua", """
            local s = {}
            function c90000206.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetCategory(0x1)
                e1:SetType(0x0001 + 0x0080)
                e1:SetProperty(0x0010 + 0x10000)
                e1:SetCode(1100)
                e1:SetTarget(s.tg)
                e1:SetOperation(s.op)
                c:RegisterEffect(e1)
            end
            function s.flt(c) return c:IsFaceup() end
            function s.tg(e, tp, eg, ep, ev, re, r, rp, chk, chkc)
                if chkc then return chkc:IsLocation(0x04) and chkc:IsControler(1 - tp) and s.flt(chkc) end
                if chk == 0 then return Duel.IsExistingTarget(s.flt, tp, 0, 0x04, 1, nil) end
                local g = Duel.SelectTarget(tp, s.flt, tp, 0, 0x04, 1, 1, nil)
                Duel.SetOperationInfo(0, 0x1, g, 1, 0, 0)
            end
            function s.op(e, tp, eg, ep, ev, re, r, rp)
                local tc = Duel.GetFirstTarget()
                if tc and tc:IsRelateToEffect(e) then
                    Duel.Destroy(tc, 0x40)
                end
            end
            """);

        // c90000207: Ego·王座主宰者 — 召唤回 1000 LP + 烧 600
        provider.RegisterText("c90000207.lua", """
            local s = {}
            function c90000207.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetCategory(0x8000 + 0x4000)
                e1:SetType(0x0001 + 0x0080)
                e1:SetProperty(0x10000)
                e1:SetCode(1100)
                e1:SetTarget(s.tg)
                e1:SetOperation(s.op)
                c:RegisterEffect(e1)
            end
            function s.tg(e, tp, eg, ep, ev, re, r, rp, chk)
                if chk == 0 then return true end
                Duel.SetOperationInfo(0, 0x8000, nil, 0, tp, 1000)
                Duel.SetOperationInfo(0, 0x4000, nil, 0, 1 - tp, 600)
            end
            function s.op(e, tp, eg, ep, ev, re, r, rp)
                Duel.Recover(tp, 1000, 0x40)
                Duel.Damage(1 - tp, 600, 0x40)
            end
            """);

        // c90000208: Ego·终焉箱庭龙 — 启动效果 1回合1次 抽1 + 自身 ATK +500
        provider.RegisterText("c90000208.lua", """
            local s = {}
            function c90000208.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetCategory(0x100 + 0x2000)
                e1:SetType(0x0040)
                e1:SetRange(0x04)
                e1:SetCountLimit(1)
                e1:SetTarget(s.tg)
                e1:SetOperation(s.op)
                c:RegisterEffect(e1)
            end
            function s.tg(e, tp, eg, ep, ev, re, r, rp, chk)
                if chk == 0 then return Duel.IsPlayerCanDraw(tp, 1) end
                Duel.SetOperationInfo(0, 0x100, nil, 0, tp, 1)
            end
            function s.op(e, tp, eg, ep, ev, re, r, rp)
                if Duel.Draw(tp, 1, 0x40) > 0 then
                    local c = e:GetHandler()
                    if c:IsRelateToEffect(e) and c:IsFaceup() then
                        local e1 = Effect.CreateEffect(c)
                        e1:SetType(0x0001)
                        e1:SetCode(100)
                        e1:SetValue(500)
                        e1:SetReset(0x1fe0000 + 0x00400000)
                        c:RegisterEffect(e1)
                    end
                end
            end
            """);

        // c90000209: Ego·箱庭展开 — 回 600 LP + 抽 2
        provider.RegisterText("c90000209.lua", """
            local s = {}
            function c90000209.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetCategory(0x8000 + 0x100)
                e1:SetType(0x0010)
                e1:SetCode(1002)
                e1:SetTarget(s.tg)
                e1:SetOperation(s.op)
                c:RegisterEffect(e1)
            end
            function s.tg(e, tp, eg, ep, ev, re, r, rp, chk)
                if chk == 0 then return Duel.IsPlayerCanDraw(tp, 2) end
                Duel.SetOperationInfo(0, 0x8000, nil, 0, tp, 600)
                Duel.SetOperationInfo(0, 0x100, nil, 0, tp, 2)
            end
            function s.op(e, tp, eg, ep, ev, re, r, rp)
                if Duel.Recover(tp, 600, 0x40) > 0 then
                    Duel.Draw(tp, 2, 0x40)
                end
            end
            """);

        // c90000210: Ego·规则仲裁 — 破坏对方 1 表侧怪
        provider.RegisterText("c90000210.lua", """
            local s = {}
            function c90000210.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetCategory(0x1)
                e1:SetType(0x0010)
                e1:SetProperty(0x0010)
                e1:SetCode(1002)
                e1:SetTarget(s.tg)
                e1:SetOperation(s.op)
                c:RegisterEffect(e1)
            end
            function s.flt(c) return c:IsFaceup() end
            function s.tg(e, tp, eg, ep, ev, re, r, rp, chk, chkc)
                if chkc then return chkc:IsLocation(0x04) and chkc:IsControler(1 - tp) and s.flt(chkc) end
                if chk == 0 then return Duel.IsExistingTarget(s.flt, tp, 0, 0x04, 1, nil) end
                local g = Duel.SelectTarget(tp, s.flt, tp, 0, 0x04, 1, 1, nil)
                Duel.SetOperationInfo(0, 0x1, g, 1, 0, 0)
            end
            function s.op(e, tp, eg, ep, ev, re, r, rp)
                local tc = Duel.GetFirstTarget()
                if tc and tc:IsRelateToEffect(e) then
                    Duel.Destroy(tc, 0x40)
                end
            end
            """);

        // c90000211: Ego·决斗共鸣增幅 — 速攻魔法 ATK +1000
        provider.RegisterText("c90000211.lua", """
            local s = {}
            function c90000211.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetCategory(0x2000)
                e1:SetType(0x0010)
                e1:SetProperty(0x0010)
                e1:SetCode(1002)
                e1:SetTarget(s.tg)
                e1:SetOperation(s.op)
                c:RegisterEffect(e1)
            end
            function s.flt(c) return c:IsFaceup() end
            function s.tg(e, tp, eg, ep, ev, re, r, rp, chk, chkc)
                if chkc then return chkc:IsLocation(0x04) and chkc:IsControler(tp) and s.flt(chkc) end
                if chk == 0 then return Duel.IsExistingTarget(s.flt, tp, 0x04, 0, 1, nil) end
                Duel.SelectTarget(tp, s.flt, tp, 0x04, 0, 1, 1, nil)
            end
            function s.op(e, tp, eg, ep, ev, re, r, rp)
                local tc = Duel.GetFirstTarget()
                if tc and tc:IsRelateToEffect(e) and tc:IsFaceup() then
                    local e1 = Effect.CreateEffect(e:GetHandler())
                    e1:SetType(0x0001)
                    e1:SetCode(100)
                    e1:SetValue(1000)
                    e1:SetReset(0x1fe0000 + 0x00400000)
                    tc:RegisterEffect(e1)
                end
            end
            """);

        // c90000212: Ego·星辉苏生回路 — 苏生己方墓地 1 只怪兽
        provider.RegisterText("c90000212.lua", """
            local s = {}
            function c90000212.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetCategory(0x200)
                e1:SetType(0x0010)
                e1:SetProperty(0x0010)
                e1:SetCode(1002)
                e1:SetTarget(s.tg)
                e1:SetOperation(s.op)
                c:RegisterEffect(e1)
            end
            function s.flt(c, e, tp) return c:IsCanBeSpecialSummoned(e, 0, tp, false, false) end
            function s.tg(e, tp, eg, ep, ev, re, r, rp, chk, chkc)
                if chkc then return chkc:IsLocation(0x10) and chkc:IsControler(tp) and s.flt(chkc, e, tp) end
                if chk == 0 then return Duel.GetLocationCount(tp, 0x04) > 0 and Duel.IsExistingTarget(s.flt, tp, 0x10, 0, 1, nil, e, tp) end
                local g = Duel.SelectTarget(tp, s.flt, tp, 0x10, 0, 1, 1, nil, e, tp)
                Duel.SetOperationInfo(0, 0x200, g, 1, 0, 0)
            end
            function s.op(e, tp, eg, ep, ev, re, r, rp)
                local tc = Duel.GetFirstTarget()
                if tc and tc:IsRelateToEffect(e) then
                    Duel.SpecialSummon(tc, 0, tp, tp, false, false, 0x5)
                end
            end
            """);

        // c90000213: Ego·逆转障壁 — 陷阱：攻击无效 + 烧 600
        provider.RegisterText("c90000213.lua", """
            local s = {}
            function c90000213.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetCategory(0x4000)
                e1:SetType(0x0010)
                e1:SetCode(1110)
                e1:SetCondition(s.cond)
                e1:SetOperation(s.op)
                c:RegisterEffect(e1)
            end
            function s.cond(e, tp, eg, ep, ev, re, r, rp)
                return tp ~= Duel.GetTurnPlayer()
            end
            function s.op(e, tp, eg, ep, ev, re, r, rp)
                if Duel.NegateAttack() then
                    Duel.Damage(1 - tp, 600, 0x40)
                end
            end
            """);

        // c90000214: Ego·箱庭封锁阵 — 陷阱：破坏对方 1 表侧攻击表示怪
        provider.RegisterText("c90000214.lua", """
            local s = {}
            function c90000214.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetCategory(0x1)
                e1:SetType(0x0010)
                e1:SetProperty(0x0010)
                e1:SetCode(1002)
                e1:SetTarget(s.tg)
                e1:SetOperation(s.op)
                c:RegisterEffect(e1)
            end
            function s.flt(c) return c:IsPosition(0x1) end
            function s.tg(e, tp, eg, ep, ev, re, r, rp, chk, chkc)
                if chkc then return chkc:IsLocation(0x04) and chkc:IsControler(1 - tp) and s.flt(chkc) end
                if chk == 0 then return Duel.IsExistingTarget(s.flt, tp, 0, 0x04, 1, nil) end
                local g = Duel.SelectTarget(tp, s.flt, tp, 0, 0x04, 1, 1, nil)
                Duel.SetOperationInfo(0, 0x1, g, 1, 0, 0)
            end
            function s.op(e, tp, eg, ep, ev, re, r, rp)
                local tc = Duel.GetFirstTarget()
                if tc and tc:IsRelateToEffect(e) then
                    Duel.Destroy(tc, 0x40)
                end
            end
            """);

        // c90000215: Ego·共鸣反击波 — 陷阱：回 1200 LP + 抽 1
        provider.RegisterText("c90000215.lua", """
            local s = {}
            function c90000215.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetCategory(0x8000 + 0x100)
                e1:SetType(0x0010)
                e1:SetCode(1002)
                e1:SetTarget(s.tg)
                e1:SetOperation(s.op)
                c:RegisterEffect(e1)
            end
            function s.tg(e, tp, eg, ep, ev, re, r, rp, chk)
                if chk == 0 then return Duel.IsPlayerCanDraw(tp, 1) end
                Duel.SetOperationInfo(0, 0x8000, nil, 0, tp, 1200)
                Duel.SetOperationInfo(0, 0x100, nil, 0, tp, 1)
            end
            function s.op(e, tp, eg, ep, ev, re, r, rp)
                if Duel.Recover(tp, 1200, 0x40) > 0 then
                    Duel.Draw(tp, 1, 0x40)
                end
            end
            """);
    }

    /// <summary>Builds a balanced 40-card playable built-in Ego Archetype Deck (loaded from data/cards/*.erc first).</summary>
    public static YdkDeckData CreateEgoResonanceDeck(EraGameContentSnapshot? content = null)
    {
        EraGameContentSnapshot snap = content ?? EraGameContentRegistry.GetOrLoadDefault();
        EraStarterDeckDef? fromErc = snap.StarterDecks.FirstOrDefault(static d => string.Equals(d.Id, "builtin:ego_resonance", StringComparison.OrdinalIgnoreCase));
        if (fromErc is { MainCardCodes.Count: > 0 })
            return new YdkDeckData("Ego_Resonance", fromErc.MainCardCodes.ToList(), fromErc.ExtraCardCodes.ToList(), fromErc.SideCardCodes.ToList(), []);

        List<int> main = new(40);
        // Monsters (23)
        Add(main, 90000201, 3); // Ego·初醒观测者
        Add(main, 90000202, 3); // Ego·方晶构筑师
        Add(main, 90000203, 3); // Ego·箱庭守望者
        Add(main, 90000204, 3); // Ego·星轨先锋
        Add(main, 90000205, 3); // Ego·共鸣调律者
        Add(main, 90000206, 3); // Ego·次元仲裁官
        Add(main, 90000207, 3); // Ego·王座主宰者
        Add(main, 90000208, 2); // Ego·终焉箱庭龙
        // Spells (11)
        Add(main, 90000209, 3); // Ego·箱庭展开
        Add(main, 90000210, 3); // Ego·规则仲裁
        Add(main, 90000211, 3); // Ego·决斗共鸣增幅
        Add(main, 90000212, 2); // Ego·星辉苏生回路
        // Traps (6)
        Add(main, 90000213, 2); // Ego·逆转障壁
        Add(main, 90000214, 2); // Ego·箱庭封锁阵
        Add(main, 90000215, 2); // Ego·共鸣反击波
        return new YdkDeckData("Ego_Resonance", main, [], [], []);
    }

    private static void Add(List<int> target, int code, int count)
    {
        for (int i = 0; i < count; i++)
            target.Add(code);
    }
}
