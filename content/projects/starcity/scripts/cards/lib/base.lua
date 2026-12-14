-- 内置牌可脱离外置脚本库运行。每个脚本独立编译，公共定义仅在本卡的局部作用域内可见。
local s = {}
local DECK,HAND,MZONE,GRAVE,EXTRA = 0x01,0x02,0x04,0x10,0x40
local MONSTER,TUNER = 0x1,0x1000
local FACEUP,ATTACK,DEFENSE = 0x5,0x1,0x4
local EFFECT,COST,MATERIAL = 0x40,0x80,0x8
local DESTROY,BANISH,TOHAND,SPECIAL = 0x1,0x4,0x8,0x200
local DRAW,SEARCH,DAMAGE,RECOVER,ATK = 0x10000,0x20000,0x80000,0x100000,0x200000
local TARGET,DELAY,STEP = 0x10,0x10000,0x4000
local NORMAL,SUMMONED,ANNOUNCE,FREE = 1100,1102,1130,1002
local SINGLE,FIELD,ACTIVATE,IGNITION,TRIGGER,QUICK = 1,2,16,64,128,256
local HINT_SELECT = 3
local END_TURN = 0x1000 + 0x01fe0000 + 0x40000000 + 0x200 -- 事件重置或结束阶段

function s.numbered(number,action)
    action.index = number - 1
    return action
end

function s.bind(c,id,kind,code,range,a)
    local e = Effect.CreateEffect(c)
    e:SetType(kind)
    -- 传统 OCGCore 描述号的低四位对应 ERC 中从零开始的效果序号。
    local original = c:GetOriginalCode()
    local index = a.index or 0
    e:SetDescription(original * 16 + index)
    if id then e:SetCountLimit(1,id) end
    if code then e:SetCode(code) end
    if range then e:SetRange(range) end
    if a.category then e:SetCategory(a.category) end
    local flags = a.flags or 0
    if kind == SINGLE + TRIGGER then flags = flags + DELAY end
    if flags ~= 0 then e:SetProperty(flags) end
    if a.condition then e:SetCondition(a.condition) end
    if a.cost then e:SetCost(a.cost) end
    if a.target then e:SetTarget(a.target) end
    e:SetOperation(a.resolve)
    c:RegisterEffect(e)
end

function s.enter(c,id,a,both)
    s.bind(c,id,SINGLE + TRIGGER,NORMAL,nil,a)
    if both then s.bind(c,id,SINGLE + TRIGGER,SUMMONED,nil,a) end
end

function s.arrive(c,id,a)
    s.bind(c,id,SINGLE + TRIGGER,SUMMONED,nil,a)
end

function s.play(c,id,a)
    s.bind(c,id,ACTIVATE,FREE,nil,a)
end

function s.ignition(c,id,a)
    s.bind(c,id,IGNITION,nil,MZONE,a)
end

function s.once(c,id,a)
    s.bind(c,id,QUICK,FREE,MZONE,a)
end

function s.pay(amount)
    return function(e,tp,eg,ep,ev,re,r,rp,chk)
        if chk == 0 then return Duel.CheckLPCost(tp,amount) end
        Duel.PayLPCost(tp,amount)
    end
end

function s.gain(c,owner,value)
    if not c:IsFaceup() then return end
    local boost = Effect.CreateEffect(owner)
    boost:SetType(SINGLE)
    boost:SetCode(100) -- EFFECT_UPDATE_ATTACK
    boost:SetValue(value)
    boost:SetReset(END_TURN)
    c:RegisterEffect(boost)
end
