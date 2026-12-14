-- 宙隙的两条路线共用同一个素材判定。329 双时龙，330 时龙与异系怪兽。
local function time_dragon(tc,boss)
    return tc:IsType(MONSTER) and tc:IsSetCard(0x0e63) and tc:IsCanBeFusionMaterial(boss)
end
local function second(tc,a,boss)
    return tc:IsType(MONSTER) and tc:IsCanBeFusionMaterial(boss)
        and tc:IsSetCard(0x0e63)==boss:IsCode(90000329)
end
local function materials(pool,boss,tp,pick)
    return s.pair(pool,boss,tp,time_dragon,second,511,pick)
end

function s.fusion(c)
    c:EnableReviveLimit()
    local check=Effect.CreateEffect(c)
    check:SetType(SINGLE)
    check:SetCode(230) -- EFFECT_FUSION_MATERIAL
    check:SetProperty(0x40000 + 0x400)
    check:SetCondition(function(e,g,required)
        if not g or required then return false end
        local boss=e:GetHandler()
        return materials(g,boss,boss:GetControler(),false)
    end)
    check:SetOperation(function(e,tp,g)
        local selected=materials(g,e:GetHandler(),tp,true)
        if selected then Duel.SetFusionMaterial(selected) end
    end)
    c:RegisterEffect(check)
end

function s.fuse()
    local summon_type=0x43000000
    local a={category=SPECIAL}
    local function can_fuse(tc,e,tp,pool)
        return (tc:IsCode(90000329) or tc:IsCode(90000330))
            and tc:IsCanBeSpecialSummoned(e,summon_type,tp,false,false)
            and materials(pool,tc,tp,false)
    end
    local function available(tp)
        return Duel.GetMatchingGroup(Card.IsType,tp,HAND + MZONE,0,nil,MONSTER)
    end
    function a.target(e,tp,eg,ep,ev,re,r,rp,chk)
        if chk==0 then return Duel.IsExistingMatchingCard(can_fuse,tp,EXTRA,0,1,nil,e,tp,available(tp)) end
        Duel.SetOperationInfo(0,SPECIAL,nil,1,tp,EXTRA)
    end
    function a.resolve(e,tp)
        local pool=available(tp)
        local candidates=Duel.GetMatchingGroup(can_fuse,tp,EXTRA,0,nil,e,tp,pool)
        if candidates:GetCount()==0 then return end
        Duel.Hint(HINT_SELECT,tp,509)
        local boss=candidates:Select(tp,1,1,nil):GetFirst()
        if not boss then return end
        local pair=materials(pool,boss,tp,true)
        if not pair then return end
        boss:SetMaterial(pair)
        if Duel.SendtoGrave(pair,EFFECT + MATERIAL + 0x40000)~=2 then return end
        Duel.BreakEffect()
        if Duel.SpecialSummon(boss,summon_type,tp,tp,false,false,FACEUP)>0 then
            boss:CompleteProcedure()
        end
    end
    return a
end

function s.fast_fuse()
    local a=s.fuse()
    a.cost=s.pay(500)
    return a
end
