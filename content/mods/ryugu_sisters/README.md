# 龙宫三姐妹

星辉城的可选居民包。启用后在大厅与姐妹三人相遇，或单独点开其中一人的日常对白。三姐妹的原型都是青眼白龙，同为光属性、八星。融合、同调与仪式分别是青璃、青音、青夜偏爱的决斗打法。故事里的龙威和神抽只用于对白，不修改实战规则、卡组或奖励。

| 居民 | 话题 | 对白 |
|---|---|---|
| [龙宫青璃](data/residents/01_ryugu_aori.erc) | 商社社长把融合方案带进了会议室 | [战略性留白](scripts/scenes/talk_ryugu_aori.erk) |
| [龙宫青音](data/residents/02_ryugu_aone.erc) | 同调笔记里藏着一条茶歇规则 | [续杯](scripts/scenes/talk_ryugu_aone.erk) |
| [龙宫青夜](data/residents/03_ryugu_aoya.erc) | 深夜直播里消失的仪式召唤 | [别剪进集锦](scripts/scenes/talk_ryugu_aoya.erk) |

入口是 [mod.ers](mod.ers)。[初遇](scripts/scenes/welcome_ryugu.erk) 的事件 ID 为 `welcome_ryugu`。个人对白通过居民定义的 `set_scene` 关联。修改对白时保留角色 ID 和事件 ID。`{name}` 取当前决斗者姓名，`{honorific}` 与 `{sibling}` 使用当前档案对应的称呼。

## 纪念卡与怪兽卡

在大厅打开「人物 → 纪念卡」。纪念卡显示身份与题词，切换「怪兽卡」可查看真实卡文。按「切至全身图版」查看完整立绘，再按「切至全身图带效果版」显示三条效果，最后按「切至卡框版」回到近景。切换只影响这次浏览。竖屏左右划动换人，横屏最多并排三张。所有版式都可暂停背景。开启「减少动效」或关闭卡面特效时使用静态背景。

三人同为八星、光属性、龙族效果怪兽，攻击力 3000、守备力 2500。保留各自的原始卡号，同时属于「青眼」（`0xdd`），并通过附加卡名 `89631139` 参与「青眼白龙」判定。名称规则不占效果编号。每位姐妹在同一副卡组中限一张，附加同名合计不超过三张。

| 怪兽 | ① | ② | ③ 联动 |
|---|---|---|---|
| [龙宫青璃](data/cards/90001001.erc) | 己方空场时从手牌特召 | 特召成功检索其他青眼怪兽 | 青音在场时获得效果破坏抗性 |
| [龙宫青音](data/cards/90001002.erc) | 己方有表侧光属性怪兽时从手牌特召 | 对方回合指定对方一只表侧怪兽，本回合攻击力下降 1500 | 对方回合有青璃在场时从卡组守备特召青夜 |
| [龙宫青夜](data/cards/90001003.erc) | 对方场上有怪兽时从手牌特召 | 攻击守备怪兽时贯穿 | 青璃、青音都在场时攻击力上升 1500 |

[同源之誓](data/free_decks/04_ryugu_oath.erc)为自由预组，主卡 40 张、额外 4 张。先用青璃找青音，青音登场后在对方回合叫出青夜。青夜在卡组之外时无法用这条效果，手牌中的青夜可用①登场。三人齐场时青夜攻击力为 4500，一位姐姐离开时加成消失。故事三选一与两位宿敌的分配保持独立。

## 全身立绘

沿用[上版美术档案](../../../legacy/egopro/mods/ryugu_sisters/ART_PROMPTS.md)的日常衣装、冰蓝挑染、线稿、阴影与采样参数。青璃以中分露额的银白长发为主，近景、全身、纪念卡和初遇合影都用这一版。单人的全身图用完整站姿，卡框与纪念卡继续采用近景。三张全身图由 NAI 5 生成，随包使用透明 WebP。日常和青夜的直播造型各有 16 张完整立绘。另有青璃卡手、青音续茶、青夜发现没关麦的专属反应。人物框、共用画风、尺寸和出图步骤见[制图工具](../../../tools/nai/README.md)。

| 素材 | 日常造型 | 全身图种子 |
|---|---|---|
| [青璃](art/scenes/ryugu_aori_full.webp) | 银丝眼镜、中分露额、长发披肩、白色高领与冰蓝西装 | 1123152694 |
| [青音](art/scenes/ryugu_aone_full.webp) | 长卷发、蓝宝石领结、开衫与白色长裙 | 2332368627 |
| [青夜](art/scenes/ryugu_aoya_full.webp) | 遮眼直发、水手领、格纹长裙与精装书 | 1846800019 |

青璃卡手后扶住眼镜强作镇定（`brick_panic`），青音在客人要离开时收住眼神却仍保持微笑（`yandere`）。[青夜的交谈](scripts/scenes/talk_ryugu_aoya.erk)穿插一段深夜直播回放。用 `@LOOK ryugu_aoya stream` 切到露出双眼的高马尾、龙角、翼尾和耳麦，镜头回到卡店时恢复 `default`。两种造型各有 16 种独立表情。[主播造型](art/actors/ryugu_aoya/stream/)另有忘记关麦时捂嘴的 `stream_caught`。

## 给 Mod 作者

- 参考[青璃的 ERC](data/residents/01_ryugu_aori.erc)。纪念卡是可选的一组字段。`set_keepsake` 为全局唯一收录号，`set_lineage` 为原型文字，`set_motif` 接受 `fusion`、`synchro`、`ritual`。星数、属性、六位十六进制颜色、横向焦点百分比、循环秒数和署名分别由 `stars`、`element`、`aura`、`focus_x`（0–100）、`period`（4–60）、`credit` 提供。问候和题词见[青璃的 ERK](scripts/scenes/talk_ryugu_aori.erk)。`@TEXT greeting` 提供大厅问候，`@TEXT inscription` 可直接写一至两行，合计至多 100 个字符，省略时使用问候。`monster` 可选，关联实际怪兽卡号。可再声明 `set_full_portrait("ryugu_aori_full")`，指向该怪兽包的 `art/scenes/ryugu_aori_full.webp`。每张扩展怪兽仅可绑定一份全身图。省略时保留原卡图。
- 卡图使用已有透明住民头肩立绘与[冰晶材质](../../../modules/egogui/godot/cards/keepsake/crystal.gdshader)的游戏渲染图，保存为 `art/cards/<卡号>.png`。卡片 ERC 放在 `data/cards/<卡号>.erc`，主卡怪兽使用 `0x21`，`set_first`、`set_second` 引用同包其余两张卡。当前模板为 `convergence`、`resonance`、`breakthrough`。青璃模板的第一搭档提供抗性，青音模板需要第一搭档在场才能叫出第二搭档，青夜模板需要两者同时在场。模板选定对应的[宿主 Lua](../../projects/starcity/scripts/cards/lib/)，Mod 不加载任意 Lua 或 Shader 文件。
- 两个开关任一关闭时，三位住民、场景、怪兽卡和额外预组一同退出。构建白名单仍复制随包文件。重新构建、导入后在大厅热载或重启。运行 `dotnet run --project apps/workbench -- --resident ryugu_aori --preview` 检阅。

### 初遇对白与可选配音

[初遇剧本](scripts/scenes/welcome_ryugu.erk)在文件顶部声明三人的发言别名。`@CALL sisters(level: "八")` 把星数传给青夜，三姐妹的合说共用末句 `welcome.chorus`。可选语音放在本包 `audio/voices/zh/welcome_ryugu/welcome.chorus.ogg`。当前示例保留纯文字，配音不影响出场名单和剧情进度。详见[内容规范](../../../modules/content/README.md)。
