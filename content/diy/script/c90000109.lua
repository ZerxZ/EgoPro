-- EgoPro 原创星光演示 DIY 卡牌脚本 (c90000109.lua，100% 原创卡号段 90000001+)
-- 星光共鸣 (Starlight Resonance) — 通常魔法
local s, id = GetID()

function s.initial_effect(c)
	-- ①：回复我方 600 LP，然后从卡组抽 1 张卡
	local e1 = Effect.CreateEffect(c)
	e1:SetCategory(CATEGORY_RECOVER + CATEGORY_DRAW)
	e1:SetType(EFFECT_TYPE_ACTIVATE)
	e1:SetCode(EVENT_FREE_CHAIN)
	e1:SetCountLimit(1, id, EFFECT_COUNT_CODE_OATH)
	e1:SetTarget(s.target)
	e1:SetOperation(s.activate)
	c:RegisterEffect(e1)
end

function s.target(e, tp, eg, ep, ev, re, r, rp, chk)
	if chk == 0 then
		return Duel.IsPlayerCanDraw(tp, 1)
	end
	Duel.SetOperationInfo(0, CATEGORY_RECOVER, nil, 0, tp, 600)
	Duel.SetOperationInfo(0, CATEGORY_DRAW, nil, 0, tp, 1)
end

function s.activate(e, tp, eg, ep, ev, re, r, rp)
	if Duel.Recover(tp, 600, REASON_EFFECT) > 0 then
		Duel.Draw(tp, 1, REASON_EFFECT)
	end
end
