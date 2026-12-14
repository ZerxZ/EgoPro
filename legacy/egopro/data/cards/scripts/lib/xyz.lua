-- 阶级只读自额外怪兽；候选必须是相同等级的表侧魔法师族。
function s.xyz(c)
    local function select_pair(boss,tp,pick)
        local function mage(tc)
            return tc:IsFaceup() and tc:IsRace(0x2) and tc:GetLevel()==boss:GetRank()
                and tc:IsCanBeXyzMaterial(boss) and not tc:IsType(0x4000)
        end
        local pool=Duel.GetMatchingGroup(mage,tp,MZONE,0,nil)
        local function eligible() return true end
        return s.pair(pool,boss,tp,eligible,eligible,513,pick)
    end
    s.procedure(c,0x49000000,select_pair,function(boss,pair) Duel.Overlay(boss,pair) end)
end

function s.detach(a)
    function a.cost(e,tp,eg,ep,ev,re,r,rp,chk)
        local boss=e:GetHandler()
        if chk==0 then return boss:CheckRemoveOverlayCard(tp,1,COST) end
        boss:RemoveOverlayCard(tp,1,1,COST)
    end
    return a
end
