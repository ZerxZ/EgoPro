# 龙宫三姐妹（`ryugu_sisters`）模组设定与开发文档

> **模组 ID**：`ryugu_sisters` ｜ **当前版本**：`1.2.0` ｜ **加载顺序**：`110`  
> **配套美术与绘画 Tag 专册**：[ART_PROMPTS.md](ART_PROMPTS.md)（含 NovelAI V5 通用参数、画风锁定、防串脸负面词、立绘/CG 完整 Prompt、种子与表情差分配方）  
> **合规声明**：本模组为 100% 原创太古苍穹银龙血脉三姐妹角色扩展包，人物背景、牌组轴名、王牌卡名、口上台词与插画资产均不包含任何第三方受版权保护的卡名、角色名、商标或官方素材，仅供学习与免费游玩。

---

## 一、 模组目录与资产总览

```text
mods/ryugu_sisters/
├── mod.json                             # 模组元信息、版本号 (1.2.0) 与加载顺序 (load_order: 110)
├── README.md                            # 本文档：世界观、三姐妹人设、四阶好感/四性别称呼、修罗场与三位一体线说明
├── ART_PROMPTS.md                       # NovelAI V5 完整绘画 Tag、坐标、种子与扩图配方手册
├── data/
│   ├── characters/ryugu_sisters.erc     # 三姐妹 EraScript 角色属性、天赋、默认服装与卡组配置
│   └── cg/ryugu_cg.erc                  # 5 项图鉴 CG 声明（2 张合影默认解锁 + 3 张个人事件 CG）
├── scripts/
│   └── kojo/ryugu_sisters.erk           # 四阶好感世界对话 + 四性别自适应 + 单人/三人同台 VN 互动剧场
├── assets/
│   └── ryugu_family.png                 # 三姐妹透明抠图全家福 (832×1216)
├── portraits/                           # 全套 21 张 832×1216 透明抠图差分立绘（支持热重载自动识别）
│   ├── ryugu_aori/                      # 大姐：默认 / 私服 / 礼装 / 居家 / 旗袍装 / 泳装 / 婚礼装
│   ├── ryugu_aone/                      # 二姐：默认 / 私服 / 礼装 / 居家 / 旗袍装 / 泳装 / 婚礼装
│   └── ryugu_aoya/                      # 三妹：日常形态 / 宅家形态 / 私服 / 礼装 / 旗袍装 / 泳装 / 婚礼装
└── cg/                                  # 全套 1216×832 宽屏事件 CG
    ├── cg_ryugu_family_hall.png         # 星辉穹顶下的龙宫三姐妹（初遇合影 / 三位一体共享路线 CG）
    ├── cg_ryugu_aori_office.png         # 暮色总裁室的战略性留白（青璃专属）
    ├── cg_ryugu_aone_teatime.png        # 温柔封锁的午后红茶（青音专属）
    └── cg_ryugu_aoya_stream.png         # 深夜银龙直播间突袭（青夜专属）
```

---

## 二、 共同底层设定（太古苍穹银龙三姐妹）

- **血脉与气场（苍穹银龙之裔）**  
  三姐妹皆为活过数千岁月的**太古苍穹银龙**以成年现代形态所化，骨子里刻着顶级掠食者的从容与傲气。平时虽极力融入星辉城现代社会，仍会无意识散发微弱的「苍穹龙威」，导致寻常决斗者靠近便本能感到压迫而退缩——唯独敢直视她们、不畏龙威主动搭话的玩家（特异点）能轻易打破这层隔阂。
- **统一视觉识别（Visual DNA）**  
  - **发色与瞳色**：泛着冰蓝色光泽的银白色长发 + 清澈锐利的冰蓝色眼眸。  
  - **穿搭体系**：现代日式轻奢极简风，以**纯白、冰蓝、银灰**为主色，点缀简约蓝宝石与银饰；另配备风格互不撞车的**旗袍装、泳装与婚礼装**主题礼服。  
  - **防串脸识别锚点（一姊一痣 + 独立发型）**：大姐**左眼下泪痣 + 低盘发/银丝眼镜**；二姐**右颊美人痣 + 及腰大波浪**；三妹**嘴角美人痣 + 遮眼长直发 / 宅家高马尾**。
- **恋爱观与核心反差**  
  因活得太久、阅遍人类书刊影视与网络文化，**全员理论情感知识满级，但实战恋爱经验均为 0**。嘴上或脑内头头是道，一旦被玩家近距离直球回应，便会瞬间耳根通红、手足无措。
- **决斗者设定与喜剧名场面**  
  三姐妹各自专精一套原创「银龙」主题流派。平时受限于高星龙族轴的构筑特性，经常触发**「起手全高星卡死」**的喜剧破防名场面；但真正认真或为了挽回面子时，会觉醒龙族血脉隐藏被动——**「银龙羁绊（绝对右手神抽）」**。

---

## 三、 三姐妹核心参数速查表

| 角色 ID | 中文名 / 假名 / 罗马音 | 身份 / 现代表观 | 发型与美人痣锚点 | 主题色 | 核心反差 | 原创卡组流派与王牌 |
| --- | --- | --- | --- | --- | --- | --- |
| `ryugu_aori` | **大姐：龙宫青璃**<br>りゅうぐう あおり / Ryūgū Aori | 龙宫商社首席执行官<br>表观约 28 岁（太古银龙） | 中分露额低盘发 + 细银丝眼镜<br>**左眼下泪痣** | `#7DD3FC` | 端庄温柔、正宫担当气场，实为从未谈过恋爱的理论派 | **苍穹融合高压轴**<br>「苍穹究极银龙」「苍穹亚银龙」<br>`builtin:vanguard_leon` |
| `ryugu_aone` | **二姐：龙宫青音**<br>りゅうぐう あおね / Ryūgū Aone | 星辉学院优等生大小姐<br>表观约 21 岁（太古银龙） | 空气齐刘海 + 及腰大波浪卷发<br>**右脸颊美人痣** | `#93C5FD` | 表面温婉体贴滴水不漏，实为极怕失去归宿的贴身照料系重女 | **银辉同调封锁轴**<br>「银辉圣灵龙」「银辉苍翼龙」「银辉暴君龙」<br>`builtin:ego_resonance` |
| `ryugu_aoya` | **三妹：龙宫青夜**<br>りゅうぐう あおや / Ryūgū Aoya | 星辉学院大学部图书常客 × 深夜百万虚拟主播<br>表观约 19 岁（太古银龙） | 日常：遮单眼长直发<br>宅家：露双眼高单马尾<br>**嘴角美人痣（双形态一致）** | `#67E8F9` | 白天冰山惜字如金，深夜毒舌撩人主播；实为高攻零防纸老虎 | **极光仪式爆发轴**<br>「极光混沌银龙」<br>`builtin:starlight_aria` |

---

## 四、 玩家四性别称呼自适应对照表

后端 `EraGenderRules.GetHonorifics(...)` 与 `EraScriptCatalogRegistrar.SyncPlayerGenderGlobals(...)` 会将以下 6 个自适应称呼变量实时注入 `EraWorldScriptEngine` 与 `EraVnTheaterEngine`，所有台词中的 `{placeholder}` 均会按当前玩家性别自动切换，且在 `ryugu_sisters.erk` 中进一步结合 `@IF player_gender == ...` 呈现细腻语气差异：

| 玩家性别 (`player_gender`) | `{player_honorific}`（礼貌敬称） | `{player_close_title}`（熟络称呼） | `{player_sibling_title}`（幺妹简称） | `{player_duelist_sibling}`（幺妹爱称） | `{player_tease_title}`（青夜毒舌调侃） | `{player_pronoun}` |
| --- | --- | --- | --- | --- | --- | --- |
| `male`（男性） | 决斗者先生 | 决斗者君 | 哥哥 | 决斗者哥哥 | 杂鱼哥哥 | 他 |
| `female`（女性） | 决斗者小姐 | 决斗者桑 | 姐姐 | 决斗者姐姐 | 杂鱼姐姐 | 她 |
| `futanari`（扶她） | 决斗者小姐 | 决斗者君 | 姐姐 | 决斗者姐姐 | 杂鱼姐姐 | 她 |
| `genderless`（无性别） | 决斗者阁下 | 决斗者 | 前辈 | 决斗者前辈 | 杂鱼前辈 | Ta |

---

## 五、 四阶好感度递进与称呼演进

三位姐妹的初始好感分别设定为 `110 / 100 / 105`（`.erc` 中 `set_favor(22 / 20 / 21) × 5`），让玩家在新档初遇时即可完整体验从 **Lv.1 初识** 逐步升温至 **Lv.4 灵魂共鸣** 的全过程：

| 好感阶段 | 数值区间（对应世界评级） | 大姐 · 龙宫青璃 | 二姐 · 龙宫青音 | 三妹 · 龙宫青夜 |
| --- | --- | --- | --- | --- |
| **Lv.1 初识** | `< 120`（E–D 级） | 端庄克制，称 `{player_honorific}`；卡手称「战略性留白」 | 礼貌邀茶，称 `{player_honorific}`；微笑里暗藏留客执念 | 抱书冷淡惜字，称 `{player_honorific}`；线下被认出马甲立刻死机 |
| **Lv.2 熟络** | `120 – 359`（C–B 级） | 主动留茶并分享商社午休时光，称 `{player_close_title}` | 记住你的茶点偏好、空出整段下午日程，称 `{player_close_title}` | 确认四下无人后卸下三无面具挑衅试牌，改口 `{player_duelist_sibling}` |
| **Lv.3 亲密** | `360 – 539`（A 级） | 卸下总裁外壳轻声依赖，直呼 `{player}`；解锁**三位一体线**条件之一 | 替你理发/整理衣领、毫无缝隙的贴身照料，直呼 `{player}` | 嘴上喊着 `{player_tease_title}` 挑衅，背地里早已为你占好双人桌位 |
| **Lv.4 灵魂共鸣** | `>= 540`（A 巅峰–S 级） | 摘下眼镜温柔告白，改口「我的决斗者」 | 温柔卸防，改口「亲爱的」，卡手被哄一句便眉开眼笑 | 彻底融化的高攻零防纸老虎，直言「最喜欢 {player_duelist_sibling} 了」 |

---

## 六、 甜蜜修罗场与三位一体共享路线

1. **「甜蜜修罗场 · 禁止偷跑」（`kojo_ryugu_sweet_rivalry`）**  
   - **入口**：任意一位龙宫姐妹的 VN 互动剧场中直接可选，或通过 `vn_theater_ryugu_trinity` 进入。  
   - **演出特色**：青璃、青音、青夜三姐妹同台登场（支持 `@DO also_say(...)` 同步插话气泡与三人同台站位）。青音敏锐嗅出茶香与薄荷苏打味展开温柔质询，青璃试图以长姐身份统筹日程，青夜脱口喊出「说好公平竞争不准偷跑」反倒自爆深夜私聊约会。提供 4 种化解选项（偏向任意一位或霸气全包揽），全面提升三姐妹好感。
2. **「三位一体 · 银龙同源共享路线」（`kojo_ryugu_trinity_route`）**  
   - **解锁条件**：`ryugu_aori`、`ryugu_aone`、`ryugu_aoya` 三人好感均达到 **`>= 360`（Lv.3 亲密）** 时在任意姐妹的 VN 剧场与合集入口解锁。  
   - **演出特色**：自动点亮宽屏合影 CG `cg_ryugu_family_hall`（`三位一体 · 苍穹银龙同源共鸣`），揭晓三位太古苍穹银龙本为同源的羁绊约定，附带按 `player_gender` 定制的专属互动台词与三姐妹同步脸红破防名场面（好感各 `+25`）。

---

## 七、 口上事件、VN 剧场与 CG 图鉴清单

### 1. 事件 CG 图鉴（`data/cg/ryugu_cg.erc`）

| CG ID | 标题 | 分类 | 归属角色 | 图片路径 | 解锁方式 |
| --- | --- | --- | --- | --- | --- |
| `cg_ryugu_family_hall` | 星辉穹顶下的龙宫三姐妹 | `group` | 龙宫三姐妹 | `cg/cg_ryugu_family_hall.png` | 默认解锁 / 三位一体共享路线高光演出 |
| `cg_ryugu_family_portrait` | 龙宫一家 · 透明立绘全家福 | `group` | 龙宫三姐妹 | `assets/ryugu_family.png` | 启用模组默认解锁 |
| `cg_ryugu_aori_office` | 暮色总裁室的战略性留白 | `character` | `ryugu_aori` | `cg/cg_ryugu_aori_office.png` | 日常奇数次深入对话 / 青璃 VN 剧场 |
| `cg_ryugu_aone_teatime` | 温柔封锁的午后红茶 | `character` | `ryugu_aone` | `cg/cg_ryugu_aone_teatime.png` | 日常奇数次深入对话 / 青音 VN 剧场 |
| `cg_ryugu_aoya_stream` | 深夜银龙直播间突袭 | `character` | `ryugu_aoya` | `cg/cg_ryugu_aoya_stream.png` | 日常奇数次深入对话 / 青夜 VN 剧场 |

### 2. 口上与 VN 剧场事件钩子（`scripts/kojo/ryugu_sisters.erk`）

- **世界日常对话（`PRIORITY: 160`）**：`world_talk_ryugu_aori`、`world_talk_ryugu_aone`、`world_talk_ryugu_aoya`  
  - 偶数次 (`talk_stage % 2 == 0`) 走立绘与心声日常；奇数次自动展示对应专属事件 CG (`Story.show_cg(...)`) 并永久解锁图鉴；两条路径均按 Lv.1–Lv.4 好感与玩家四性别实时分化演出。
- **单人 VN 互动剧场（`PRIORITY: 200`）**：`vn_theater_ryugu_aori`、`vn_theater_ryugu_aone`、`vn_theater_ryugu_aoya`  
  - 开场白按四阶好感 + 四性别自适应；提供 5 个互动分支（专属事件 CG `+30` / 卡组与卡手喜剧线 `+18` / 三姐妹「甜蜜修罗场」/ 三姐妹「三位一体共享路线」`[LOCK]` / 告别）。
- **三人同台合集剧场（`PRIORITY: 210`）**：`vn_theater_ryugu_trinity`  
  - 预置 `ryugu_aone` / `ryugu_aori` / `ryugu_aoya` 左中右三人同台站位，直达「甜蜜修罗场」或「三位一体共享路线」。

---

## 八、 模组扩展与热重载规范

EgoPro 对 `mods/ryugu_sisters/` 全目录支持 `FileSystemWatcher` 自动监听与游戏内 `F5` 一键热重载：

1. **新增角色服装立绘（零代码接入）**  
   - 将 `832×1216` 透明背景 PNG 直接放入 `portraits/<角色ID>/<服装名>.png`，游戏会自动识别并更新服装列表与头像裁切。
2. **新增事件 CG**  
   - 将 `1216×832` 宽屏 PNG 放入 `cg/`，在 `data/cg/ryugu_cg.erc` 注册，并在 `.erk` 中调用 `@DO Story.show_cg("cg_ryugu_xxx", "副标题")`。
3. **新增专属口上或多人剧情**  
   - 在 `scripts/kojo/` 中编辑 `.erk` 文件，可直接使用 `{player_honorific}`、`{player_close_title}`、`{player_duelist_sibling}`、`{player_tease_title}` 等四性别自适应占位符与 `@DO also_say(...)` 同步气泡，按 `F5` 即刻生效。
