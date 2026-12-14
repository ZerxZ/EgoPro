-- 机械族调整一只及机械族非调整一只，素材等级合计必须等于本卡等级。
function s.synchro(c)
    local function machine(tc) return tc:IsFaceup() and tc:IsRace(0x20) end
    local function tuner(tc,boss)
        return tc:IsType(TUNER) and tc:IsCanBeSynchroMaterial(boss)
    end
    local function partner(tc,a,boss)
        return not tc:IsType(TUNER) and tc:IsCanBeSynchroMaterial(boss,a)
            and a:GetLevel()+tc:GetLevel()==boss:GetLevel()
    end
    local function select_pair(boss,tp,pick)
        local pool=Duel.GetMatchingGroup(machine,tp,MZONE,0,nil)
        return s.pair(pool,boss,tp,tuner,partner,512,pick)
    end
    s.procedure(c,0x46000000,select_pair,function(boss,pair)
        Duel.SendtoGrave(pair,MATERIAL + 0x80000) -- REASON_SYNCHRO
    end)
end
