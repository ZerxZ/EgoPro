-- 两只各按 1 个连接素材计算的 LINK-2。由原生核心检查额外区和连接区的空位。
s.LINK_SUMMON = 0x4c000000
function s.link_pair(c,filter)
    local function material(tc,boss)
        return tc:IsFaceup() and filter(tc) and tc:IsCanBeLinkMaterial(boss)
    end
    local function select_pair(boss,tp,pick)
        local pool = Duel.GetMatchingGroup(material,tp,MZONE,0,nil,boss)
        local function eligible() return true end
        return s.pair(pool,boss,tp,eligible,eligible,533,pick)
    end
    s.procedure(c,s.LINK_SUMMON,select_pair,function(boss,pair)
        Duel.SendtoGrave(pair,MATERIAL + 0x10000000) -- REASON_LINK
    end)
end
