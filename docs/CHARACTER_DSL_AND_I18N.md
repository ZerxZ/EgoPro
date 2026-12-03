# `EraScript` 角色声明（`.erc`）· 角色口上（`.erk`）与全链路 i18n 本地化方案

> **目标**：遵循 `EraScript` 三文件独立分层规范——用 **`.erc` 静态配置块**彻底取代传统 Era 游戏的 `Chara*.csv`（其余配置体系见 [ERA_CONFIG_SYSTEM.md](ERA_CONFIG_SYSTEM.md)），用 **`.erk` 独立口上文件**承载角色对话演出与钩子，用 **`.ers` 通用脚本**编写共享逻辑库；同时从 Day 1 建立 **跨 GDScript UI / OCG 卡库 / Era 数据 / 角色口上** 的全链路国际化（i18n）与翻译 Mod 架构（原生支持 ParaTranz JSON / `.po` / `.csv` / `.tsv` / Godot `.csv`）。

---

## 1. 为什么用 `EraScript`（`.ers`）替代 `Chara*.csv`？

| 维度 | 传统 `Chara*.csv` | **`EraScript` 角色声明（`characters/**/*.ers`）** |
| :--- | :--- | :--- |
| **可读性与视觉噪音** | 扁平逗号键值对，编号与魔法数字满天飞（`素質,3,1`） | 清晰结构化花括号块 `chara key { ... }`，字段名自解释，零缩进敏感坑 |
| **系列复用（如原创女仆/学园系列）** | 每个角色都要复制粘贴一大段重复属性与标签 | 支持文件顶层 `defaults { ... }` 公共配置、单文件多角色与 `include "..."` 模板组合 |
| **规则引擎 / AI 自动联动** | 需要手动重复维护卡名、种族、属性、立绘路径与卡组名 | 绑定原创/外部卡号 `card: [90000101, ...]` 后自动从本地卡库带出多语种卡名/种族/属性/字段，立绘/卡组/AI 对话按 `key` 自动发现 |
| **多语言与本地化** | 名字/称呼/简介硬编码在 CSV 里，翻译必须魔改原文件 | `EraScript` AST 与 C# 宿主自动按 `chara.<key>.<field>` 派生 i18n Key；原生对接 ParaTranz JSON / `.po` / Godot `.csv` 与语言包 Mod |
| **静态类型与编译期校验** | 纯文本无提示，写错字段名到运行期才静默失效 | 编译期校验素質（`ERA207`）、表情白名单（`ERA206`）与占位符/标签（`ERA302`/`ERA303`） |

---

## 2. `chara` 声明块语法规范

### 2.1 作用域与组合规则

1. **文件顶层 `defaults { ... }`**：作为本文件内**所有角色**的公共默认值（如星光工坊系列的公共素質、卡组与日程）。
2. **单文件多角色**：在同一个 `.ers` 文件中可连续声明多个 `chara <key> { ... }`。
3. **跨文件模板组合**：使用 `include "templates/monster_spirit.ers"` 引入公共基类配置或同目录子角色文件。
4. **增删微调**：使用 `add_traits` / `remove_traits` 在继承 `defaults` 的基础上做增量定制。

### 2.2 完整字段速查表（含 `Chara*.csv` 映射）

| 分类 | 配置字段 | 对应原 `Chara*.csv` | 说明 |
| :--- | :--- | :--- | :--- |
| **作用域与组合** | `chara <key> { ... }` | 文件本身 | 声明一个角色实体（主键用可读 `snake_case`） |
| **作用域与组合** | `include "path"` / `defaults { ... }` | 无 | 引入公共模板或声明文件级共享默认值 |
| **基础身份** | `id: int` | `番号` | 兼容数值 ID（可选；系统主索引统一使用可读 `key`） |
| **基础身份** | `name` / `call_name` / `nickname` / `title` | `名前` / `呼び名` / `ニックネーム` | 角色显示名、称呼、昵称、称号（**自动派生 Key `chara.<key>.<field>`**，无需手写 `t(...)`） |
| **基础身份** | `bio: string` | 角色介绍 | 图鉴与档案简介文本（自动派生 Key `chara.<key>.bio`） |
| **Era 数值** | `base: { ... }` / `max_base: { ... }` | `基礎` (`BASE`/`MAXBASE`) | 体力、精力、精神等基础池（如 `{ stamina: 1200, energy: 1000 }`） |
| **Era 数值** | `traits` / `add_traits` / `remove_traits` | `素質` (`TALENT`) | 增删素質标签（支持在 `defaults` 基础上精确增删） |
| **Era 数值** | `abl` / `exp` / `mark` | `能力` / `経験` / `刻印` | 初始能力等级、经验值、刻印 |
| **Era 数值** | `relations: { ... }` | `相性` (`RELATION`) | 与其他角色的相性百分比（用可读 `key`，如 `{ mentor_sol: 150 }`） |
| **Era 数值** | `cflag: { ... }` / `tags: [...]` | `CFLAG` | 自定义初始标记与检索/事件过滤标签 |
| **YGOPro 联动** | `card: int \| int[]` | eraOCG2 卡片关联 | 绑定主 OCG 卡号及马甲/异画/进化形态卡号；自动从 `cards.cdb` 带出多语种卡名、种族/属性/字段与兜底卡图 |
| **YGOPro 联动** | `deck: string` / `decks: string[]` | 持有卡组 | 覆写默认对战卡组与进阶卡组（不写则按 `key` 自动发现 `Decks/<key>.*`） |
| **YGOPro 联动** | `windbot_dialog: string` | 决斗台词 | 覆写 `WindBot` 对战聊天脚本（不写则按 `key` 自动发现 `Dialogs/Lua/<key>.lua`） |
| **视觉与日程** | `portrait_pack: string` / `outfits: string[]` | 差分图包 | 覆写立绘包（不写则按 `key` 自动发现 `assets/portraits/<key>/`） |
| **视觉与日程** | `schedule: { ... }` | NPC 行动日程 | 按时段配置默认出没地点（如 `{ morning: "academy", night: "card_shop" }`） |
| **动态生命周期** | `on_init: c => { ... }` / `on_day_start` | 新档初始化脚本 | 角色首次加入存档或每日结算时的自定义 `.ers` 逻辑 |

### 2.3 玩家身份与统一四性别规范

- **玩家身份铁律**：玩家永远是独立「玩家」（`player` / `self`，默认显示名 `"玩家"`），绝非任何固定 NPC 角色。
- **统一四性别枚举（`EraGender`）**：
  - `male`：**男性**
  - `female`：**女性**
  - `futanari`：**扶她**
  - `genderless`：**无性别**
- **怪兽默认性别铁律**：所有怪兽卡片在未声明覆写时**默认均为 `genderless`（无性别）**；外部 EraScript 项目可通过 `chara` 声明或 `EraMonsterGenderRegistry` 按需为特定卡片指定性别。
- **外部脚本分离**：所有 `.erc` / `.erk` / `.ers` 游戏内容脚本均存放于**外部独立内容项目**，EgoPro 启动器本体仅提供中立模拟与运行环境（仅供学习与免费游玩，零科乐美素材）。

---

## 3. 实战示例

### 3.1 单角色声明（全自动绑定，一眼全是有效信息）

```ts
// content/data/characters/aria.erc
include "templates/card_spirit.erc"

chara aria {
    id: 2001
    card: [90000101, 90000102]       // 原创主卡号 + 异画卡号，决斗钩子自动一并识别

    // 卡名可由本地卡库自动带出，也可直接补充简称与简介（自动派生 i18n Key）
    call_name: "艾莉娅"
    title: "星光工坊的见习魔导士"
    bio: "通过投影实体化的原创星光精灵，活泼好胜且珍视同伴。"

    // Era 数值与关系
    base: { stamina: 1200, energy: 1000, sanity: 100 }
    add_traits: ["female", "cheerful", "curious"]
    abl: { duel_skill: 3, magic_affinity: 4 }
    relations: { mentor_sol: 150, iris: 140 }

    // 立绘包、默认卡组、AI 对话、kojo 目录均已按 key 自动绑定，只需写差异日程
    schedule: { morning: "duel_plaza", afternoon: "card_shop", night: "player_room" }

    on_init: c => {
        c.flags.met_count = 0
    }
}
```

### 3.2 单文件多角色 + 顶层 `defaults` 共享作用域

```ts
// content/data/characters/archetypes/starlight_cafe.erc
include "templates/card_spirit.erc"

// 文件顶层默认：对本文件内所有 chara 自动生效
defaults {
    traits: ["female", "barista"]
    deck: "ai_starlight_cafe"
    schedule: { morning: "cafe_hall", afternoon: "card_shop", night: "cafe_hall" }
}

chara cafe_amber {
    id: 3001
    card: [90000201, 90000211]       // 原创系列演示卡号与变体形态联动
    call_name: "琥珀"
    base: { stamina: 1100, energy: 1200 }
    add_traits: ["energetic", "cooking_lover"]
    relations: { cafe_master: 150, cafe_iris: 130 }
}

chara cafe_iris {
    id: 3002
    card: [90000202, 90000212]
    call_name: "鸢尾"
    base: { stamina: 1000, energy: 1100 }
    add_traits: ["gentle", "polite"]
    relations: { cafe_master: 150, cafe_amber: 130 }
}
```

---

## 4. 全链路 i18n 本地化架构

在 `eraOCG2 + YGOPro` 融合体中，玩家在设置里把语言从 `zh-CN` 切换为 `ja-JP` 或 `en-US` 时，**四个层级的文本必须同步切换且互不撕裂**：

```mermaid
graph TB
    LOCALE["全局当前 Locale<br/>(例: zh-CN -> zh -> default)"]

    LOCALE --> L1["1. GDScript 前端 UI<br/>(菜单/按钮/设置/提示)"]
    LOCALE --> L2["2. OCG 卡池与 DIY 卡<br/>(YGOProSharp 卡名/卡文/strings.conf)"]
    LOCALE --> L3["3. Era 结构化数据<br/>(角色名/素質/能力/物品/地点/指令名)"]
    LOCALE --> L4["4. 长篇口上与剧情<br/>(kojo / events / duel_hooks / WindBot Dialog)"]

    L1 --> S1["Godot TranslationServer<br/>或后端统一 i18n 字典快照"]
    L2 --> S2["按 Locale 挂载只读 cards.cdb<br/>+ DIY 包内 cards.<locale>.cdb"]
    L3 --> S3["C# I18nService (LocalizationCodec)<br/>直读 ParaTranz JSON / PO / CSV / TSV"]
    L4 --> S4["双轨支持:<br/>① AST 提取词条包 (ParaTranz/PO)<br/>② 按语言拆分 .ers 文件 (文学润色友好)"]
```

### 铁律：存档与逻辑永远只认稳定 Key，绝不存本地化文本
- SQLite 存档库与事件条件中，**只能存储语言无关的稳定标识**：
  - 角色：`chara_key = "aria"`（绝不存 `"艾莉娅"`）
  - 素質：`trait_key = "lover"`（绝不存 `"恋慕"`）
  - 地点：`location_key = "card_shop"`
- **好处**：玩家在 `zh-CN` 下玩到第 50 天存档，切到 `en-US` 或 `ja-JP` 读档，**存档 100% 兼容，所有界面、素質、角色名与卡名即时切换为目标语言**！

---

## 5. 多格式本地化工作流（原生对接 `EraScript.Localization`）

### 5.0 约定优于配置：AST 自动派生 i18n Key（配置里零 `t(...)`）

在所有配置声明（`chara` / `trait` / `base_stat` / `item` / `card_pack` / `location` / `flag` / `game`）中，**不需要手写 `t("chara.xxx.name", ...)`**：
- 写手只需直接写默认文本：`call_name: "小蓝"`。
- `EraScript` 的 `ParaTranzExtractor` 与 C# 宿主根据当前所处的「声明类型 + 主键 + 字段名」，**自动派生标准 i18n Key**（格式 `<kind>.<scope_key>.<field>`）：
  - `chara cafe_amber` 内的 `call_name` → 自动绑定 `chara.cafe_amber.call_name`
  - `trait lover` 内的 `desc` → 自动绑定 `trait.lover.desc`
  - `item mana_macaron` 内的 `name` → 自动绑定 `item.mana_macaron.name`
  - `location card_shop` 内的 `name` → 自动绑定 `loc.card_shop.name`
- `t("key", args)` 仅保留在**动态逻辑/系统提示**（没有固定字段作用域的自由文本，如 `toast(t("toast.favor_up", {...}))`）中使用。
- 通过 `EraWorkspace` 或 `build.ers` 一键导出全部派生 Key 与演出台词为 **ParaTranz JSON / GNU Gettext `.po` / RFC 4180 `.csv` / `.tsv` / Godot 4 `.csv`**！

### 模式 1：ParaTranz 原生 JSON 与多格式标准词条表（推荐用于协作翻译）

游戏运行时经 `EraScript.Localization.LocalizationCodec` **直接原生读取 ParaTranz JSON / `.po` / `.csv` / `.tsv`**，无需二次转换——译者在 [ParaTranz](https://paratranz.cn) 或 Poedit / Weblate 协作翻译完，下载导出包放入 `mods/lang_en/locales/en-US/` 即可直接热重载预览：

```json
[
  {
    "key": "kojo.aria.daily_talk.a1f3",
    "original": "咦？[-]你是能看到投影精灵的牌手吗？",
    "translation": "Huh?[-] You can actually see projected card spirits?!",
    "context": "speaker: aria | expr: surprised | file: kojo/aria/daily_talk.erk:12",
    "stage": 1
  },
  {
    "key": "chara.aria.call_name",
    "original": "艾莉娅",
    "translation": "Aria",
    "context": "chara: aria | field: call_name",
    "stage": 5
  }
]
```

**深度适配细节**：
- **`context` 自动填充上下文**：`ParaTranzExtractor` 直接遍历 AST，自动把说话人、表情差分、源文件路径与行号写入 `context`，译者在 ParaTranz / Poedit 右侧一眼看懂语气与场景。
- **`stage` 状态过滤**：支持配置生效阈值（开发/预览默认 `stage >= 1` 已翻译即生效，正式包可设只采纳已审核词条；`translation` 为空或未达标时自动回退原文）。
- **占位符与演出标签校验（`ERA302` / `ERA303`）**：`LocalizationCodec.ValidateTranslations` 自动校验 `{player}`、`{streak}` 命名占位符与 `[-]`、`[>]`、`[shake]`、`[se ...]`、`[speed ...]` 标签是否被译者误删或损坏，避免译文弄坏演出。
- **Godot 4 UI 直通**：同步导出的 `.godot.csv`（`keys,zh_CN,en`）可直接拖入 Godot 4.7 生成 `.translation` 资源供 GDScript 前端使用。

### 5.1 给写手的两条“可翻译铁律”（避免折磨本地化人员）

1. **禁止在句子中间用 `if` 硬拼半句话**（不同语种语序常完全相反）→ **始终写两句完整台词**：
   ```ts
   if (aria.traits.lover) {
       aria.smile("才不是呢！有你在，我们一起证明给他看吧！[>]")
   } else {
       aria.smile("才不是呢！我们一起证明给他看吧！[>]")
   }
   ```
2. **动态人名/数值统一用双引号 + 命名占位符 `{player}` / `{streak}`**（不要在台词里用反引号模板字符串 `` `...${x}` ``，否则编译器报 `ERA301` 警告），让译者能自由调整语序。

### 模式 2：按语言拆分口上/剧情文件（**强烈推荐用于长篇口上与汉化组文学润色**）

长篇口上在日语、中文、英文之间的句式、分句数量、语气停顿和立绘切换节奏常完全不同，沿用按文件本地化策略：
- 基准文件：`content/kojo/aria/daily_talk.erk`（默认语言，如 `zh-CN`）
- 日文口上：`content/kojo/aria/daily_talk.ja-JP.erk`
- 英文口上：`content/kojo/aria/daily_talk.en-US.erk`

**加载规则**：
- 引擎按当前 `Locale` 查找 `<stem>.<locale>.ers` → `<stem>.<primary_lang>.ers` → `<stem>.ers`。
- 若 `daily_talk.en-US.ers` 只翻译了其中 3 个事件钩子，未翻译的其余事件自动回退到基准文件（`daily_talk.ers`），支持**增量翻译，翻译一半也能立刻进游戏测试**！

---

## 6. 回退链、命名插值与动态称呼语法

### 6.1 BCP-47 多级回退链（零缺失兜底）
当用户选择 `zh-TW` 时，查询某条本地化文本按以下顺序查找：
1. 活跃 **语言包 Mod** 的 `zh-TW` 词条
2. 内置 `content/locales/zh-TW/` 词条
3. 活跃 **语言包 Mod** 的 `zh` 主语言词条（可选配置 `fallback_locale: "zh-CN"`）
4. 内置 `content/locales/zh-CN/`（或默认基准语言）
5. 配置中写的默认原文（或 `cards.cdb` 对应语言官方卡名）
6. 若全部缺失：返回 `[MISSING:key]`（开发模式高亮提示，发布模式静默记录日志）

### 6.2 命名参数插值与称呼适配
翻译不同语言时语序会变化（如中文/日文 vs 英文），因此**严禁使用位置参数 `{0} {1}`**，强制统一使用**命名参数 `{name}`**：

```ts
// 脚本调用
aria.excited("{player}已经连胜 {streak} 场了，好厉害！", {
    player: player.call_name,
    streak: world.win_streak
})

// zh-CN: "{player}已经连胜 {streak} 场了，好厉害！"
// en-US: "Amazing, {player}! That's a {streak}-win streak!"
// ja-JP: "{player}、{streak}連勝だなんてすごいね！"
```

针对多语言复数/性别差异，支持轻量 ICU 风格选择子句（可选按需开启）：
- 复数：`"{count, plural, one {# card} other {# cards}}"`
- 玩家称谓/性别（严格覆盖四性别）：`"{gender, select, male {他} female {她} futanari {她} genderless {TA} other {TA}}"`

---

## 7. 翻译包 Mod（Language Pack）目录与辅助工具链

让社区汉化组或外语译者**不改任何官方文件**就能发布独立语言包：

```text
mods/
└── lang_en_community/
    ├── mod.ers                           # 声明 type: "language_pack", target_locale: "en-US", font: "fonts/en_ui.ttf"
    ├── fonts/                            # 可随语言包替换目标语言字体
    │   └── en_ui.ttf
    ├── locales/
    │   └── en-US/
    │       ├── ui.paratranz.json         # 直接放入 ParaTranz 导出的标准 JSON（亦支持 .po / .csv / .tsv）
    │       ├── traits_and_stats.paratranz.json
    │       ├── characters.paratranz.json
    │       └── kojo/
    │           └── aria/
    │               └── daily_talk.paratranz.json   # 零代码译文表，按 key 自动替换台词
    ├── kojo/
    │   └── aria/
    │       └── daily_talk.en-US.erk                # （可选）仅在需要大改文学节奏时整篇接管
    └── ocg/
        └── en-US/
            └── era_diy.cdb               # DIY 原创卡的英文卡名与卡文覆盖库
```

### i18n 开发者辅助工作流（`EraWorkspace` / 未来 `ers` CLI）
1. **缺词与占位符校验**：通过 `LocalizationCodec.ValidateTranslations`（及未来 `ers i18n validate`）扫描全部自动派生 Key 与台词，检查缺失词条与 `{player}` / `[-]` / `[shake]` 标签完整性（`ERA302` / `ERA303`）。
2. **一键吐出多格式翻译脚手架**：通过 `EraWorkspaceOptions.ExportLocalizationFormats` 或 `build.ers` 中的 `Workspace.export_localization(ws, "json" | "po" | "csv" | "tsv" | "godot_csv")` 一次构建同步输出全部协作格式。
3. **运行期热切语言（Hot Locale Switch）**：在设置界面切换语言后，后端重新加载 `I18nService` + 对应语言 `cards.cdb` + 对应语言口上钩子，并推送 `system_event_emitted("locale_changed")` 通知 GDScript 实时刷新当前界面文本与自定义字体。

---

## 8. C# 后端落地要点（对接独立上游库 `EraScript`）

1. **`EraConfigRegistry` 与领域建模**：
   - `.ers` 内的 `chara` / `trait` / `item` / `location` 等声明块直接由 `EraScript` 编译器解析并写入 `EraRuntime.Configs`（`EraConfigRegistry`）；
   - 游戏后端通过 `EraScript.Generators` 的 `[EraModule]` / `[EraHostType]` 零反射绑定角色与世界状态对象，自动同步运行时与 `HostTypeCatalog` 静态类型目录。
2. **`I18nService`（纯 C# 无 Godot 依赖）**：
   - 复用 `EraScript.Localization.LocalizationCodec` 加载多格式词条包；
   - 提供 `t(key, args?)` 给 `.ers` 脚本，同时经 `BackendBridge` 向 GDScript 暴露 `tr_key(key, args)` 或批量推送当前语言的 UI 词典，避免前后端各自维护两套分裂的翻译系统。
3. **编译期内容键白名单与 LSP**：
   - 将所有已注册的 `TraitKey` / `ExprKey` / `LocationKey` 注入 `EraCompiler.Catalog`，在编译期直接拦截拼写错误，并为上游 `EraScript.Lsp`（v0.4）提供完整的 IDE 补全与悬停提示。
