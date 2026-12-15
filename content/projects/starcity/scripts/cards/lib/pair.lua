-- 两素材召唤共用同一对候选验证，选完第一张再生成第二张的合法集合。
local function pair_ok(a,b,boss,tp,level)
    local pair=Group.FromCards(a,b)
    if Duel.GetLocationCountFromEx(tp,tp,pair,boss)<=0 then return false end
    return not level or pair:CheckWithSumEqual(level,boss:GetLevel(),2,2,boss)
end

function s.pair(pool,boss,tp,first,second,hint,pick,level)
    local function validSecond(b,a)
        return a~=b and second(b,a,boss) and pair_ok(a,b,boss,tp,level)
    end
    local function validFirst(a)
        return first(a,boss) and pool:IsExists(validSecond,1,a,a)
    end
    if not pick then return pool:IsExists(validFirst,1,nil) end
    Duel.Hint(HINT_SELECT,tp,hint)
    local g=pool:FilterSelect(tp,validFirst,1,1,nil)
    local a=g:GetFirst()
    if not a then return nil end
    Duel.Hint(HINT_SELECT,tp,hint)
    local other
    if level then
        -- 先取能合法登场的组合，再锁定调整。返回组只包含另选的那一张。
        local choices=pool:Filter(validSecond,a,a)
        Duel.SetSelectedCard(a)
        other=choices:SelectWithSumEqual(tp,level,boss:GetLevel(),1,1,boss)
    else
        other=pool:FilterSelect(tp,validSecond,1,1,a,a)
    end
    g:Merge(other)
    if g:GetCount()==2 then return g end
end

function s.procedure(c,summon_type,material,commit)
    c:EnableReviveLimit()
    local proc=Effect.CreateEffect(c)
    proc:SetType(FIELD)
    proc:SetCode(34) -- EFFECT_SPSUMMON_PROC
    proc:SetProperty(0x40000 + 0x400) -- 不可复制、不可无效
    proc:SetRange(EXTRA)
    proc:SetValue(summon_type)
    proc:SetCondition(function(e,boss)
        if boss==nil then return true end
        return material(boss,boss:GetControler(),false)
    end)
    proc:SetOperation(function(e,tp)
        local boss=e:GetHandler()
        local pair=material(boss,tp,true)
        if not pair then return end
        boss:SetMaterial(pair)
        commit(boss,pair)
    end)
    c:RegisterEffect(proc)
end
