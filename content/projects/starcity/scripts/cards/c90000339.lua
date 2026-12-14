-- @egopro base target
-- 黑暗残响 · 异界反噬
local id = 90000339
function c90000339.initial_effect(c)
    local echo=s.remove(DESTROY,400)
    echo.cost=s.pay(800)
    s.play(c,id,echo)
end
