# 全量 Era CSV → `EraScript`（`.ers`）配置体系设计规范

> **核心理念**：彻底告别 Emuera 时代分散、弱类型、魔法数字遍地的 `*.csv`（`GameBase.csv`、`Chara*.csv`、`Talent.csv`、`Abl.csv`、`Base.csv`、`Item.csv`、`Train.csv`、`Cflag.csv` 等），在 EgoPro 中遵循 `EraScript` **三文件独立分层规范**：**角色与静态配置用 `.erc`**、**角色口上与演出用 `.erk`**、**通用逻辑与工具库用 `.ers`**，并结合 AST 原生驱动的多格式本地化（ParaTranz JSON / `.po` / `.csv` / `.tsv` / Godot `.csv`），实现 **高可读、全自动绑定、模板组合、编译期交叉校验与静态类型补全**。

---

## 1. 传统 Era CSV 全家桶 → EgoPro `.ers` 映射总表

| 传统 Era CSV 文件 | EgoPro 对应 `.ers` 路径 | 声明块写法 | 相对 CSV 的核心升级 |
| :--- | :--- | :--- | :--- |
| `GameBase.csv` / `_Replace.csv` / `VariableSize.csv` | `content/config/game.ers` | `game egopro { ... }` | 集中声明游戏版本、默认语言/回退链、UI 主题与全局常量，废除定长数组上限 |
| `Base.csv` | `content/config/schemas/base.ers` | `base_stat stamina { ... }` | 定义上下限、默认初始值、前端进度条色值、日结回复公式 |
| `Talent.csv` | `content/config/schemas/traits.ers` | `trait lover { ... }` | 支持分类、互斥组（`conflicts`）、被动修正、颜色标签与自动 i18n |
| `Abl.csv` / `Exp.csv` / `Mark.csv` / `Palam.csv` / `Source.csv` | `content/config/schemas/stats.ers` | `abl` / `exp` / `mark` / `palam` | 内置等级上限、升级曲线与钳制规则，彻底消灭裸索引 |
| `Flag.csv` / `Cflag.csv` / `Tflag.csv` / `Str.csv` / `Cstr.csv` | `content/config/schemas/flags.ers` | `flag key { ... }` | 显式声明类型（`bool`/`int`/`string`）、作用域（`world`/`chara`/`day`/`duel`）与持久化策略，防止拼错静默失效 |
| `Equip.csv` / `Tequip.csv` | `content/config/schemas/equip.ers` | `equip_slot` / `state_effect` | 区分长期装备与回合/决斗临时状态，统一与角色状态联动 |
| `Chara*.csv` | `content/scripts/characters/**/*.ers` | `chara key { ... }` | 详见 [CHARACTER_DSL_AND_I18N.md](CHARACTER_DSL_AND_I18N.md)：`defaults` 共享、`include` 模板、多卡号与自动资源/卡库绑定 |
| `Item.csv` | `content/config/items/**/*.ers` | `item key { ... }` | 统一消耗品、关键道具、礼物与卡包；直接内联价格、库存上限、购买条件与 `on_use` |
| `Train.csv`（与 `COMF*.ERB` 割裂） | `content/scripts/commands/**/*.ers` | 按文件名自动绑定或 `[Command]` | **声明与实现合一**：分类、显示名、图标、`can_run` 与 `run` 在同一文件维护 |
| *(eraOCG2 硬编码在 ERB)* 地图/日程 | `content/config/world/locations.ers` | `location key { ... }` | 声明地点图、连通关系、移动耗时、设施与自动发现背景/BGM |
| *(eraOCG2 硬编码在 ERB)* 卡包/抽卡池 | `content/config/packs/**/*.ers` | `card_pack key { ... }` | 声明价格、关联卡号/字段筛选、稀有度权重、保底机制与解锁条件 |
| *(EgoPro 新增)* 决斗规则预设 | `content/config/duel/rulesets.ers` | `duel_ruleset key { ... }` | 定义 1v1 / 2v2 Tag Force、初始 LP、手牌数、启用的 DIY 卡包与 Era 联动开关 |
| *(无对应，全新能力)* 多语言翻译包 | `content/locales/<locale>/**/*` | **ParaTranz JSON / `.po` / `.csv` / `.tsv` / Godot `.csv`** | 由 `EraScript` AST 原生提取与回灌，零二次格式转换 |

---

## 2. 统一配置语法规范（一套心智模型通吃全部配置）

所有静态配置采用 `EraScript` 原生花括号配置块，与口上/逻辑脚本共享同一套词法、语法与类型检查器：

1. **声明块语法**：使用 `<kind> <stable_key> { ... }` 声明实体（支持省略引号的标识符键或带引号的命名空间键，如 `flag "shop.unlocked_secret_pack" { ... }`）。
2. **文件顶层 `defaults { ... }` 共享作用域**：自动作为本文件内所有同类型配置块的公共默认值，避免重复复制粘贴。
3. **模块化与模板组合**：支持 `include "templates/monster_spirit.ers"` 引入公共模板或子配置；通过 `add_*` / `remove_*` 字段精确增删继承项。
4. **约定优于配置（自动派生 i18n Key）**：所有面向玩家的文本字段（`name` / `call_name` / `title` / `desc` / `bio` 等）**直接写默认原文即可，无需手写 `t(...)`**；`EraScript` AST 提取器与 C# 宿主自动按 `<kind>.<scope_key>.<field>` 派生标准 i18n Key，运行时优先从 `locales/<lang>/` 取翻译，缺失时回退原文。
5. **可读稳定 Key + 可选兼容 ID**：主键统一用稳定英文 `snake_case` Key；如需兼容旧编号或排序，可附带 `id` / `order`。

---

## 3. 核心配置文件实战示例

### 3.1 `game.ers`（替代 `GameBase.csv` / `_Replace.csv`）

```ts
// content/config/game.ers
game egopro {
    title: "EgoPro"
    version: "0.1.0"
    default_locale: "zh-CN"
    fallback_locales: ["zh-CN", "en-US"]

    start_day: 1
    start_slot: "morning"
    start_location: "player_room"
    start_dp: 1000

    time_slots: ["morning", "afternoon", "evening", "night"]
    max_save_slots: 50
}
```

### 3.2 `schemas/base.ers` & `schemas/traits.ers`（替代 `Base.csv` & `Talent.csv`）

```ts
// content/config/schemas/base.ers
base_stat stamina {
    id: 0
    name: "体力"
    min: 0
    max: 9999
    default_value: 1000
    bar_color: "#4ADE80"
    daily_recovery_rate: 1.0   // 睡眠后按 100% 回复
}

base_stat energy {
    id: 1
    name: "精力"
    min: 0
    max: 9999
    default_value: 1000
    bar_color: "#60A5FA"
    daily_recovery_rate: 1.0
}
```

```ts
// content/config/schemas/traits.ers
// 顶层默认：本文件内全部属于“关系阶段”分类
defaults { category: "relationship" }

trait affection {
    name: "好感"
    desc: "对你产生了明显的信任与亲近感。"
    badge_color: "#F472B6"
    order: 10
}

trait lover {
    name: "恋慕"
    desc: "愿意与你并肩作战的特别存在。"
    badge_color: "#FB7185"
    order: 20
    requires: ["affection"]                // 前置素質
    conflicts: ["hostile", "estranged"]    // 获得时自动冲突校验或替换
    modifiers: { favor_gain_mul: 1.25 }
}
```

### 3.3 `schemas/flags.ers`（替代 `Flag.csv` / `Cflag.csv` / `Tflag.csv`）

```ts
// content/config/schemas/flags.ers
// 明确作用域、类型与是否入库，彻底杜绝拼写错误
flag "shop.unlocked_secret_pack" {
    scope: "world"        // world | chara | day | duel
    type: "bool"          // bool | int | float | string
    default_value: false
    persistent: true
}

flag "duel.control_stolen_count" {
    scope: "chara"
    type: "int"
    default_value: 0
    persistent: true
    desc: "在决斗中被夺取控制权的累计次数"
}

flag "turn.talked_today" {
    scope: "chara"
    type: "bool"
    default_value: false
    persistent: false     // 仅当日有效，跨日自动重置
}
```

### 3.4 `items/gifts.ers` & `packs/spellcaster_pack.ers`（替代 `Item.csv` + 卡包表）

```ts
// content/config/items/gifts.ers
defaults {
    category: "gift"
    stackable: true
    max_stack: 99
}

item mana_macaron {
    name: "魔导马卡龙"
    desc: "卡店旁甜品屋限定的精致点心，魔法师族精灵尤其喜欢。"
    price: 250
    tags: ["sweet", "gift_spellcaster"]
    on_use: ctx => {
        const bonus = ctx.target.traits.spellcaster ? 15 : 6
        ctx.target.favor += bonus
        toast(t("toast.favor_up", { name: ctx.target.name, delta: bonus }), "love")
    }
}
```

```ts
// content/config/packs/starlight_starter.erc
card_pack starlight_starter {
    name: "星光启程卡包"
    desc: "收录星光工坊原创演示系列核心卡片。"
    price: 150
    cards_per_pack: 5
    // 封面图自动绑定 assets/packs/starlight_starter.{png,webp}（如需覆写再写 cover_art）
    pools: [
        { rarity: "UR", weight: 5,  cards: [90000101, 90000102] },
        { rarity: "SR", weight: 20, cards: [90000103, 90000104] },
        { rarity: "R",  weight: 75, archetype_setcodes: [0x9001, 0x9002] } // 按外部/原创卡库字段筛选
    ]
    pity: { UR: 10 }
}
```

### 3.5 `world/locations.ers`（地点与世界图配置）

```ts
// content/config/world/locations.ers
location player_room {
    name: "主角的房间"
    // 背景与 BGM 自动绑定 assets/bg/player_room.* 与 assets/bgm/player_room.*（找不到则沿用默认）
    links: ["duel_plaza", "card_shop"]
    facilities: ["rest", "deck_editor", "save_point"]
}

location card_shop {
    name: "星辉街角卡店"
    bgm: "shop_theme" // 仅在不想沿用默认同名文件时显式覆盖
    links: ["player_room", "duel_plaza"]
    facilities: ["buy_packs", "buy_items", "duel_table"]
    open_slots: ["morning", "afternoon", "evening"]
}
```

---

## 4. 约定优于配置：零样板自动绑定全景表

为了让内容作者与 Modder **专注可读性与创作本身，而不是把时间浪费在重复粘贴路径、ID 和外层包装上**，C# 后端在加载阶段提供 **8 项全自动绑定**。

> **透明不黑盒原则**：以下每项自动绑定都满足两条铁律——① **随时可用显式字段覆盖**；② **启动校验日志与 `content/meta/*.meta.lua`（`---@meta`）会清晰列出实际绑定结果**，绝不让作者猜引擎做了什么。

| # | 自动绑定项 | 约定规则（无需手写） | 显式覆写方式 |
| :--- | :--- | :--- | :--- |
| **1** | **i18n 词条 Key** | 配置内所有文本字段自动按 `<kind>.<scope_key>.<field>` 派生 Key，默认文本作兜底 | 显式覆写 Key 字段或翻译表映射 |
| **2** | **`card` → `cards.cdb` 元数据** | 角色绑定 `card` 卡号后，自动从当前语言 `cards.cdb` 读取官方多语种卡名（作默认名）、种族/属性/字段标签及兜底卡图 | `name` / `call_name` / `portrait_pack` |
| **3** | **目录 → 口上目标角色** | `scripts/kojo/<chara_key>/*.ers` 自动绑定所属角色，免写外层包装，且缺省说话人自动绑定该角色 | 显式调用 `other.smile("...")` |
| **4** | **角色 `duel.ers` → 全部 `card_codes`** | `scripts/kojo/<chara_key>/duel.ers` 里的 `[Duel(...)]` 钩子自动绑定该角色全部卡号（含马甲/变身形态）与当前角色上下文，免查 8 位卡号 | 全局跨角色钩子放 `scripts/duel_hooks/` 并写过滤条件 |
| **5** | **Key → 美术 / 音频 / WindBot 资源** | 按 `key` 自动发现 `assets/portraits/<key>/`（并扫描表情注入编译器 `ExprKey` 白名单）、`assets/bg/<key>.*`、`assets/bgm/<key>.*`、`assets/packs/<key>.*`、`assets/icons/items/<key>.*`、`Decks/<key>.*`、`Dialogs/Lua/<key>.lua` | 显式 `portrait_pack` / `bg` / `bgm` / `deck` / `windbot_dialog` |
| **6** | **文件名 → 指令 Key 与前后钩子** | 单指令文件 `scripts/commands/<cmd_key>.ers` 自动以文件名作 Key，并自动派发 `com.<cmd_key>.before` / `after` | `[Command("explicit_key")]` |
| **7** | **口上 `once: true` 自动 Flag** | `[Talk(once: true)] function first_meet()` 自动以 `chara_key + 文件 + 函数名` 生成稳定持久化 Flag，挪行改代码不失联 | 需要跨脚本读取时写 `once: "named_flag"` |
| **8** | **DIY 卡包 & 多语言 `cards.cdb`** | 自动扫描 `content/diy/<pack>/`（及 `mods/*/diy/`）与 `content/ocg/<locale>/cards.cdb` | `duel_ruleset` 内按需白名单/禁用特定包 |

---

## 5. 确定性加载管线与启动期交叉校验（告别静默错误）

所有 `.ers` 配置由纯 C# 后端 `ConfigRegistryLoader` 借助 `EraWorkspace` 与 `EraConfigRegistry` 按固定依赖顺序加载并冻结为只读注册表：

```mermaid
flowchart TB
    S1["1. game.ers<br/>全局元数据 / 时段 / 默认语言"] --> S2["2. schemas/*.ers<br/>base / traits / stats / flags / equip"]
    S2 --> S3["3. locales/<lang>/**/*<br/>内置 + 语言包 Mod (ParaTranz JSON / PO / CSV)"]
    S3 --> S4["4. world / items / packs / duel<br/>地点 / 道具 / 卡包 / 规则预设"]
    S4 --> S5["5. characters/**/*.ers<br/>角色模板与个体定义"]
    S5 --> S6["6. commands / kojo / events / duel_hooks<br/>行为脚本与 [Attribute] 事件钩子"]
    S6 --> S7["7. mods/<mod_id>/ (按依赖拓扑顺序)<br/>新增或按 Key 覆写上述任意配置"]
    S7 --> S8["8. ConfigValidator 交叉校验<br/>生成诊断报告 & 冻结不可变 Registry"]
```

### 5.1 沙箱分级保护
- **配置层（阶段 1–5）**：运行在 **Config Sandbox**（零 Lua 标准库）中——仅提取静态配置块与基础只读表达式，**禁用存档写入与状态变更**，保证配置加载幂等且毫秒级完成。
- **逻辑层（阶段 6）**：运行在 **Runtime Sandbox**（`EraRuntime`）中——挂载 `EraHookRegistry`、零 `await` 异步挂起与 C# `[EraModule]` 宿主 API。

### 5.2 启动期交叉校验清单（`ConfigValidator`）
游戏启动与热重载时自动执行以下校验，任何问题均输出精确 `.ers` 路径与行号：
1. **重复主键冲突**：同一作用域出现重复 `key` 或重复兼容 `id`（未声明 `override: true` 时报错）。
2. **悬空引用检查**：
   - 角色引用的 `trait` / `location` / `deck` / `portrait_pack` 是否已注册；
   - 角色关联的 `card` 卡号或卡包内的卡号是否在只读 `cards.cdb` + DIY 卡库中存在；
   - 地点 `links` 是否指向已注册的 `location`。
3. **循环依赖检测**：`include` 或 `import` 形成环路时立即中断并报出完整依赖链。
4. **素質互斥与前置校验**：`requires` / `conflicts` 引用的 `trait` 必须存在且无自相矛盾。
5. **Mod 覆盖审计**：明确在日志中记录某个 Mod 覆盖了哪条原版配置，便于排查 Mod 冲突。

---

## 6. 编译期内容键白名单与静态提示（写口上不再靠背 Key）

在 `EraScript.Generators` 将 C# 宿主 API 自动注册到 `HostTypeCatalog` 的基础上，`ConfigRegistryLoader` 会同步把全部已注册内容键注入编译器白名单，并可直接导出标准 EmmyLua / LuaLS 兼容的 `content/meta/egopro.meta.lua`（`---@meta`）与 `content/.luarc.json`：

- `TraitKey`（如 `"affection"` / `"lover"` / `"spellcaster"`）→ 写错 `aria.traits.lovre` 在编译期直接报 **`ERA207`**；
- `ExprKey<chara>`（自动扫描角色立绘目录生成）→ 写错 `aria.smiel("...")` 在编译期直接报 **`ERA206`**；
- `LocationKey` / `CharaKey` / `ItemKey` / `PackKey` → 悬停提示与自动补全一步到位。

---

## 7. 传统 CSV 迁移策略（如未来需导入历史数据）

- **运行时零 CSV 依赖**：EgoPro 运行时 **不解析任何旧版 Era `*.csv` 配置文件**，避免维护两套解析器与历史包袱。
- **可选离线转换器（`csv2ers`）**：若后续需要将旧版 `eraOCG2` 的部分 `Chara*.csv` / `Talent.csv` 批量迁移过来，可编写一次性离线 CLI 工具将其转换为规范的 `.ers` 配置块 + `locales/zh-CN/*.paratranz.json` 词条文件，再交由人工/AI 润色入库。

---

## 8. 推荐 `content/` 目录全貌

```text
content/
├── .luarc.json                     # 标准 LuaLS / EmmyLua 配置（EraScript 工作台原生读取与生成）
├── meta/                           # 自动刷新的 EmmyLua & LuaLS 标准 ---@meta Lua 声明 (*.meta.lua)
├── config/                         # 全部替代原 Era *.csv 的静态配置（*.erc，Config Sandbox，禁止脚本逻辑 ERA217）
│   ├── game.erc                    # 替代 GameBase.csv / _Replace.csv
│   ├── schemas/
│   │   ├── base.erc                # 替代 Base.csv
│   │   ├── traits.erc              # 替代 Talent.csv
│   │   ├── stats.erc               # 替代 Abl/Exp/Mark/Palam/Source.csv
│   │   ├── flags.erc               # 替代 Flag/Cflag/Tflag/Str/Cstr.csv
│   │   └── equip.erc               # 替代 Equip/Tequip.csv
│   ├── world/
│   │   └── locations.erc           # 地点图与设施
│   ├── items/                      # 替代 Item.csv（*.erc）
│   ├── packs/                      # 主题卡包与抽卡池（*.erc）
│   └── duel/
│       └── rulesets.erc            # 1v1 / 2v2 Tag Force 与 Era 决斗规则预设
├── characters/                     # 角色建模声明（*.erc，替代 Chara*.csv）
├── kojo/                           # 角色口上与演出钩子（*.erk，禁止配置块 ERA218，按目录自动绑定角色）
├── locales/                        # 全链路 i18n（ParaTranz JSON / GNU Gettext .po / Godot .csv）
│   ├── zh-CN/
│   ├── ja-JP/
│   └── en-US/
├── scripts/                        # 通用逻辑脚本、指令、事件与可复用泛型库（*.ers）
│   ├── commands/                   # 替代 Train.csv + COMF*.ERB
│   ├── events/
│   ├── duel_hooks/
│   └── lib/
├── ocg/                            # 只读 cards.cdb（按 locale 分目录）+ script/ + lflist.conf
└── diy/                            # Era 原创卡包（.cdb + .lua）
```
