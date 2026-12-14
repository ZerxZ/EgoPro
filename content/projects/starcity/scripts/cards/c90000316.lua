-- @egopro base deploy utility
-- 星咏魔女 · 苍穹圣歌形态
local id = 90000316
function c90000316.initial_effect(c)
    s.extend(c,id,s.ally)
    s.arrive(c,id+1000000,s.numbered(2,s.refill(0,0,300)))
end
