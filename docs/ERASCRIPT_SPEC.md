# EraScript 语言与编译器规范（C#/JS/TS 风格 + 类型推导 → Lua 5.4）

> **核心定位**：`EraScript`（后缀 `.ers`）是专为 **EgoPro（eraOCG2 × YGOPro）** 打造的 **C 风格（偏向 C# / JavaScript / TypeScript）、支持局部类型推导与空安全、纯 C# 14 解析并转译为标准 Lua 5.4** 的领域脚本语言。  
> 它把 **全量 Era 配置（替代全部 `*.csv`）**、**Naninovel 级口上演出糖**、**Era × YGOPro 决斗钩子** 与 **AST 级 ParaTranz 本地化提取** 融为一体，零 Node.js 依赖、零 C++ 原生编译器 DLL，游戏内支持毫秒级热重载。

---

## 1. 设计目标与工程红线

### 1.1 五大核心目标
1. **零妥协的 C#/JS/TS 手感**：花括号 `{ }`、`.` 点号调用、`let`/`const`/`function`、**`@Attribute` 装饰器**、`if`/`else`/`for`/`while`/`switch`、可选分号、`+=`、`?.`、`??`，彻底消灭 `\`、`, ->`、`*_end!`、`on` 关键字与缩进报错。
2. **实用类型推导与可读性守卫（`ERA223`）**：95% 场景无需手写类型标注，编译器自动推导类型；在编译期直接抓出拼错的属性名、表情名（`aria.smiel`）、素質名（`lover`）和空引用风险，同时通过 **`ERA223`** 禁止自定义 `<T>` 泛型与底层元表体操，保证游戏脚本直观易读（同时允许合法但不推荐的原生 Lua 兼容语法，可经 `EraDiagnosticOptions` 静默 `ERA401` 提示）。
3. **Lua 协程直写（零 `await` 噪音）**：编译产物支持 6 种 Lua 方言（Lua 5.1/LuaJIT/5.2/5.3/5.4/Luau），运行在沙箱 Lua 协程中——对话、等待点击、选项弹窗、发起 `YGOProSharp` 决斗全部经 `EraCoroutineScheduler` / `EraFlowController` 透明挂起恢复，写手无需满屏写 `await`。
4. **AST 原生驱动多格式本地化**：编译器自带完整 AST，直接 100% 精准提取全部台词、选项与配置文本为 ParaTranz JSON / `.po` / `.csv` / `.tsv` / Godot `.csv`（自带说话人、表情、行号上下文）。
5. **纯 C# 14 `v1.0.0` 全套工具链就绪**：基于纯 C# 14 / .NET 10 与 `Pidgin` 构建，配套 `EraScript.Generators`（`[EraModule]`/`[EraHostType]`/`[EraSerializable]`）、4 种零内置库沙箱 VM（`LuaCSharp` / `NuLua` Lua54+Luau / `NLua` / `MoonSharp`）、`ers` CLI、`EraScript.Lsp`、`EraDebugger`+`EraDapSession` 与 `EraScript.Studio` 可视化工作台。

### 1.2 编译器边界红线（防演变成造半年通用语言的坑）
- **纳入语言核心**：基础标量/集合/可空类型、双向局部类型推导、`function` 与短箭头、C# 风格 `[Attribute]` 声明特性、**轻量无深继承 `class`（主构造函数、`public`/`private`/`readonly`、`static`、`get`/`set`）+ 不可变 `record` + 纯编译期 `interface`**、控制流、声明式配置块（`chara`/`trait`/`item` 等）、演出直呼与句内标签。
- **严禁塞入语言核心**：多层 `extends` 类继承链（`virtual`/`override`/`abstract`/`protected`/`super`）、复杂用户泛型体操、宏与元编程、运算符重载、底层 IO/线程原语；**不向脚本暴露 Lua 内置标准库**（`os`/`io`/`string`/`table`/`math`/`debug`/`package` 等），所有标准库与重度算法统一由 C# (.NET 10) 按 Opt-In 导出，保持零 Lua 怪癖与绝对沙箱安全。

---

## 2. 语法全景预览

### 2.1 静态配置（替代全部 Era `*.csv` + 自动绑定）

支持文件顶层 `defaults { ... }` 共享默认值、`include` 模板组合、单文件多实体声明，文本字段由 C# 自动按 `<kind>.<key>.<field>` 派生 i18n Key（零手写 `t(...)`）：

```ts
// content/data/characters/archetypes/starlight_cafe.erc
include "templates/card_spirit.erc"

defaults {
    traits: ["female", "barista"]
    deck: "ai_starlight_cafe"
    schedule: { morning: "cafe_hall", afternoon: "card_shop", night: "cafe_hall" }
}

chara cafe_amber {
    id: 3001
    card: [90000201, 90000211]   // 原创演示卡号，按本地卡库带出多语种卡名、种族/属性与兜底卡图
    call_name: "琥珀"             // 自动派生 Key: chara.cafe_amber.call_name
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

其他 Era 配置（6 大核心内置块 `game` / `chara` / `talent` / `item` / `location` / `flag`，以及通过 `HostTypeCatalog.RegisterConfigKind` 注册的 `card_pack` / `duel_ruleset` 等游戏扩展块）同时支持花括号 `{}` 与 Xmake 风格 `chara("aria")` + `set_*` 语法，以及目录级 `_defaults.erc` 自动继承：

```erc
// content/data/talents.erc
defaults { category: "relationship" }

talent affection {
    kind: "bool"
    name: "好感"
    desc: "对你产生了明显的信任与亲近感。"
    color: "#F472B6"
    order: 10
}

talent lover {
    kind: "bool"
    name: "恋慕"
    desc: "愿意与你并肩作战的特别存在。"
    color: "#FB7185"
    order: 20
    requires: ["affection"]
    conflicts: ["hostile", "estranged"]
    modifiers: { favor_gain_mul: 1.25 }
}
```

### 2.2 口上、多人演出与 YGOPro 决斗联动（`@` 统一大写指令 + 点号表情语法，免 `await`）

放在 `kojo/<chara_key>/` 下的 `.erk` 文件按目录自动绑定所属角色 `self` / `<chara_key>` 与 `card_codes`；`.ers` 使用 `@Talk(...)` 装饰器修饰具名 `function`，`.erk` 使用 **`@` 大写指令 + `speaker.expr: text` 点号表情语法**：
- 函数/段落名自动成为稳定标识——`ONCE: true` 持久化 Flag、ParaTranz 词条 Key、错误堆栈与 `EraDapSession` 断点调试均直接锚定名称，挪行改代码不失联。
- 支持 `@IF`/`@ELSEIF`/`@ELSE`、`@MATCH`/`@CASE`、`@RANDOM`（`[WEIGHT: n]`）、`@WHILE`/`@BREAK`/`@CONTINUE`、`@CALL`/`@JUMP`、`> 旁白`、`${expr}` 行内插值与 `{placeholder}` 翻译占位符。

```erk
// content/kojo/aria/daily_talk.erk

@TALK(PRIORITY: 250, ONCE: true)
@KOJO first_meet
    @DO trans("fade", { time: 1.5, clear_chars: true, bg: "card_shop_night", fx: "rain" })

    aria.surprised: 咦？[-]你是能看到投影精灵的牌手吗？
    leon.smirk: 哼，[shake][se boom]别把这种三流把戏拿出来丢人现眼。

    @IF aria.talents.lover
        aria.smile: 才不是呢！有你在，我们一起证明给他看吧！[>]
    @ELSE
        aria.smile: 才不是呢！我们一起证明给他看吧！[>]

    @CHOICE "1v1" 和雷欧单挑 1v1
        @DO const res = start_duel(mode: "1v1", opponent: leon, partner: aria)
    @CHOICE "2v2" 和艾莉娅 2v2 双打 [LOCK: aria.favor < 50, REASON: "需要好感 >= 50"]
        @DO const res = start_duel(mode: "2v2", opponent: leon, partner: aria)
        @IF res.player_won
            aria.excited: 赢啦！[speed 0.2]真不愧是我的搭档，{player}……
            @DO aria.favor += 10
            @DO world.dp += 300
    @CHOICE "secret" 掏出隐藏原创卡 [WHEN: world.flags.has_secret_card]
        @DO world.dp += 500

    @RETURN true
```

```erk
// content/kojo/aria/duel.erk
// 目录自动绑定角色 aria 及其全部原创 card_codes（90000101 / 90000102）

@DUEL("summon")
@KOJO aria_summoned(ctx)
    @IF !ctx.by_player
        @RETURN
    @DO duel_cutin("艾莉娅，参上！这次也一起拿下胜利吧！", { expr: "excited" })

@DUEL("control_stolen")
@KOJO aria_control_stolen(ctx)
    @DO duel_cutin("咦、身体居然向着{player}那边走过去了……！？", { expr: "shocked" })
    @DO self.favor += 5
```

### 2.3 现代 C# + 现代 JavaScript/TS 核心特性融合

`EraScript` 刻意吸收 **现代 C#（12–14）的安全性与表达力** 以及 **现代 JavaScript/TypeScript（ES2023–2025）的简洁数据操控**，全部无痛降级到标准 Lua 5.4：

| 来源 | 语言特性 | `EraScript` 写法示例 | 编译与工程价值 |
| :--- | :--- | :--- | :--- |
| **现代 C#** | **`switch` 表达式 + 关系/属性模式 + `when`** | `let rank = aria.favor switch { >= 500 when aria.traits.lover => "挚爱", >= 50 => "牌友", _ => "初识" }` | 彻底消灭冗长 `if/else if` 与易漏 `break` 的旧 `switch`，支持穷尽性检查 |
| **现代 C#** | **空安全全家桶（`T?`/`?.`/`??`/`??=`/`is not null`）** | `target.flags.nick ??= target.call_name` / `if (partner is not null) { ... }` | 编译期消灭 Lua 运行时 `attempt to index a nil value` |
| **现代 C#** | **不可变 `record` + `with` 非破坏性拷贝** | `record Reward(int dp, int favor)` / `let hard = base_r with { dp: base_r.dp * 2 }` | 声明轻量数据模型无需写重型 `class` 继承，编译为轻量 Lua 表浅拷贝 |
| **现代 C#** | **命名参数 & 默认参数** | `start_duel(opponent: leon, partner: aria, mode: "2v2")` | 多参数调用自带文档可读性，免记忆参数顺序 |
| **现代 C#** | **范围切片与倒数索引（`..` / `^1`）** | `let last = hand[^1]` / `let top3 = deck[0..3]` | 打牌与卡组检索逻辑极度顺手（统一 0-based） |
| **现代 JS/TS** | **解构赋值 & 属性简写** | `const { player_won, turns } = start_duel({ mode, opponent, partner })` / `const [first, ...rest] = list` | 减少临时变量噪声，拆包返回结果一行搞定 |
| **现代 JS/TS** | **展开运算符（Spread `...`）** | `const traits = [...base_traits, "energetic"]` / `const opts = { ...defaults, lp: 4000 }` | 配置组合与状态派生极其干净 |
| **现代 JS/TS** | **不可变集合链式方法 + 短箭头 `=>`** | `party.filter(c => c.stamina >= 200).map(c => c.call_name)` | 箭头参数 `c` 自动双向推导为 `Chara`，集合过滤/映射/查找（`filter`/`map`/`find`/`some`/`every`/`count`/`sort_by`）全内建 |
| **现代 JS/TS** | **ES 模块系统（`import` / `export`）** | `import { calc_bonus } from "../lib/era_math.ers"` / `export function calc_bonus(...)` | 彻底告别 Lua 全局污染与 `local M = {}; return M` 样板，编译期检测循环依赖 |
| **现代 JS/TS** | **可选调用 `?.()` / 数字分隔符 / 尾随逗号** | `const cap = 1_000_000` / `on_done?.(res)` | 贴合现代代码习惯，尾随逗号让 Git Diff 更干净 |
| **高表达力语法糖** | **管道运算符 `\|>`** | `hand \|> filter(c => c.level == 4) \|> take(3)` | 拉直多层嵌套调用，编译期零开销直接静态展开 |
| **高表达力语法糖** | **链式比较（Chained Comparisons）** | `if (50 <= aria.favor < 200) { ... }` | Era 数值区间判定极高频，自动暂存中间值防重复求值 |
| **高表达力语法糖** | **`in` / `not in` 成员测试** | `if (ctx.cause_card_code in [90000901, 90000902])` | 右侧为常量字面量列表时静态展开为 `== or ==`，**零临时表分配** |
| **高表达力语法糖** | **C 风格 `with (obj) { ... }` 聚焦块** | `with (aria) { .smile("早安！"); .favor += 5 }` | 多人对话/批量改属性零重复前缀，编译期直接展开零闭包开销 |
| **高表达力语法糖** | **零闭包列表推导 `[expr for x of xs if cond]`** | `let names = [c.call_name for c of party if c.stamina >= 200]` | 编译为单趟原生 Lua `for` 循环，零闭包与中间表分配 |
| **高表达力语法糖** | **`if` / `switch` 皆表达式** | `let dp = if (res.player_won) { 300 } else { 100 }` | 分支直接产出值，减少先声明空变量再赋值的样板 |

> **字符串与本地化分工约定**：
> - 面向玩家的台词与配置文本使用双引号 `"..."` + `{player}` 命名占位符（由 AST 自动抽取到 **ParaTranz JSON**）；
> - 反引号模板字符串 `` `turn=${res.turns}` `` 仅用于内部日志、调试信息或非翻译动态 Key 拼装（编译器若在 `aria.smile(...)` 等演出调用里检测到模板字符串，可给出本地化提示警告！）。

#### 综合语法示例

```ts
// content/scripts/lib/duel_eval.ers
import { is_night } from "./time_utils.ers"

export record DuelBonus(int dp, int favor, string rank)

export function evaluate_duel(res: DuelResult, partner: Chara?): DuelBonus {
    // C# 属性模式匹配 + 关系模式
    let base_dp = res switch {
        { player_won: true, turns: <= 3 } => 500,
        { player_won: true }              => 300,
        { surrendered: true }             => 0,
        _                                 => 100,
    }

    // C# 空安全 + 控制流窄化 + 空合并赋值
    let favor = 0
    if (partner is not null) {
        partner.flags.duel_count ??= 0
        partner.flags.duel_count += 1
        favor = res.player_won ? 8 : 4
    }

    let rank = base_dp switch {
        >= 500 => "S",
        >= 300 => "A",
        >= 100 => "B",
        _      => "C",
    }

    let result = DuelBonus(base_dp, favor, rank)
    return is_night() ? result with { dp: result.dp + 50 } : result
}

// JS 解构 + 集合链式操作 + C# 倒数索引
export function pick_ready_partners(all: Chara[]): Chara[] {
    let ready = all
        .filter(c => c.stamina >= 200 && c.traits.female)
        .sort_by(c => -c.favor)

    let top = ready[0..3]
    let best = top[^1]
    debug_log(`候选人数=${ready.length}, 末位=${best?.call_name ?? "无"}`)
    return top
}
```

### 2.4 类、记录与接口声明（现代 C# 主构造函数风格，零深继承负担）

统一采用 **组合优于继承** 的三件套分工：`record` 管不可变数据、`class` 管可变状态与行为、`interface` 管纯编译期契约（零运行时产物）：

```ts
// 纯编译期接口（编译至 Lua 后完全擦除）
export interface ISessionSummary {
    summary(): string
}

// C# 12+ 风格主构造函数类（推荐主写法，同时兼容显式 constructor）
export class DuelTracker(
    public readonly opponent: Chara,
    public turns: int = 0,
) implements ISessionSummary {
    private stolen_cards: int[] = []

    // 计算属性（get / set）
    public get is_quick_win(): bool => this.turns <= 3

    // 实例方法（脚本侧始终用 . 点号调用，零 \）
    public record_steal(card_code: int) {
        this.stolen_cards.push(card_code)
    }

    public summary(): string {
        return `turns=${this.turns}, stolen=${this.stolen_cards.length}`
    }

    public static create_default(opponent: Chara): DuelTracker {
        return new DuelTracker(opponent, 0)
    }
}

// 使用示例
let tracker = new DuelTracker(leon)
tracker.turns += 1
tracker.record_steal(90000101)
let detached = tracker.record_steal   // 脱离调用点传递时由编译器自动绑定 this，绝不丢上下文
```

---

## 3. 静态类型系统与类型推导设计

EraScript 采用 **务实、零心智负担的双向局部类型推导（Bidirectional Local Type Inference）**：

### 3.1 类型体系

| 类型分类 | 语法示例 | 说明 |
| :--- | :--- | :--- |
| **基础标量** | `int`、`float`、`bool`、`string`、`void`、`null` | `int` 可隐式拓宽至 `float` |
| **可空类型** | `Chara?`、`string?` | 编译期强制空安全检查，支持 `if (c != null) { ... }` 自动窄化为 `Chara`，以及 `?.` / `??` |
| **容器类型** | `T[]`（0-based 列表）、`Map<string, T>` | 字面量自动推导元素公共类型（如 `["a", "b"]` → `string[]`） |
| **结构记录** | `{ id: string, label: string, lock?: bool }` | 轻量结构化类型，校验 `ask(...)` / `start_duel(...)` 选项对象字段拼写 |
| **字面量联合（内容 Key）** | `TraitKey`、`CharaKey`、`LocationKey`、`ExprKey<aria>` | 由加载阶段自动生成并注入类型检查器，**写错素質/表情/地点名在编译期直接报错** |
| **C# 宿主类型** | `Chara`、`World`、`DuelContext`、`DuelResult` | 由 C# Roslyn 源生成器自动导出 `HostTypeCatalog`，与后端 C# 永远 100% 同步 |

### 3.2 类型推导规则（写手几乎不用写类型）
1. **变量声明推导**：`let x = 10` → `int`；`let res = start_duel(...)` → `DuelResult`；`let c = chara("aria")` → `Chara?`。
2. **上下文反向推导（Contextual Typing）**：传入 `ask([...])`、或给函数挂上 `@Duel("summon")` 修饰 `function aria_summoned(ctx) { ... }` 时，编译器根据特性/目标签名自动推导出 `ctx: DuelEventContext` 与数组内对象字面量的每个可选字段类型，写手无需给回调参数手写类型！
3. **控制流窄化（Control-Flow Narrowing）**：
   ```ts
   let c = ctx.card_chara   // 类型为 Chara?
   if (c == null) return
   // 此处 c 自动窄化为非空 Chara，可直接访问 c.favor += 3
   ```

---

## 4. 纯 C# 14 编译器与运行时架构（`Pidgin` + 借鉴 `ChibiRuby` 架构精髓）

编译器与运行时完全脱离 Godot，位于独立上游仓库 `EraScript`（`src/EraScript.*`），100% 可做 xUnit 单元测试，并吸收了 **`ChibiRuby`** 的现代 .NET 脚本引擎工程实践与 **`Pidgin` (v3.5.1)** 解析器组合子方案：

```mermaid
flowchart LR
    SRC[".ers 源码<br/>(UTF-8)"] --> LEX["1. Lexer<br/>ReadOnlySpan&lt;char&gt;<br/>切分 EraToken + SourceSpan"]
    LEX --> PARSE["2. Pidgin Parser<br/>Parser&lt;EraToken, AstNode&gt;<br/>ExpressionParser 优先级表"]
    PARSE --> AST["Typed AST"]
    AST --> CHECK["3. Binder & TypeChecker<br/>符号表 / 局部类型推导<br/>空安全 / 宿主 sig & 内容 Key 校验"]
    CHECK --> EMIT["4. Multi-Target Lua Emitter<br/>生成干净 Lua + EraSourceMap"]
    CHECK --> CONF["4b. ConfigExtractor<br/>静态配置直出 C# 注册表"]
    CHECK --> I18N["4c. ParaTranzExtractor<br/>AST 精准导出多格式 i18n & 校验"]
    EMIT --> CACHE["5. SHA-256 缓存 / 预编译产物<br/>+ EraRuntime / EraEngine (零标准库 Lua 沙箱)"]
```

### 4.1 为什么用 **两段式 `Lexer → Pidgin`**（而不是让 Pidgin 直接啃字符流）

| 设计点 | 具体做法 | 收益 |
| :--- | :--- | :--- |
| **前端分词（`Lexer`）** | 用 `ReadOnlySpan<char>` 一次性处理空白、`//` 与 `/* */` 注释、字符串/插值、关键字与 `SourceSpan(File, Line, Col, Len)`，输出 `EraToken[]` | 彻底消灭组合子到处手写吞空白/注释的漏网 Bug，解析速度提升 5～10 倍 |
| **语法组合子（`Pidgin 3.5.1`）** | 在 `Parser<EraToken, T>` 上构建声明式文法；表达式直接用 `ExpressionParser.Build(...)` 声明 C#/TS 完整运算符优先级表；嵌套语句用 `Parser.Rec(...)` | 几百行可读性极高的声明式 C# 即可覆盖全部语句、表达式与配置块，修改/新增语法糖成本极低 |
| **受控回溯与精准报错** | 仅在极少数歧义点（如短箭头参数 `(a, b) =>` vs 括号表达式）使用 `Try(...)`，并用 `Labelled(...)` 给出可读中文/英文期望提示 + `SourceSpan` | 避免指数级回溯，报错精确到 Token 行列 |

### 4.2 深度借鉴 `ChibiRuby` 的 7 大工程设计

1. **全链路纯 C# 托管、零原生脚本 DLL（首选 `Lua-CSharp` 作为 Lua 后端）**：
   - `EraScript` 编译器（`Pidgin`）与运行时通过 `IEraLuaBackend` 抽象解耦；**默认首选纯 C# 托管 Lua VM（`LuaCSharp`）**，使整个脚本编译+运行链路实现和 `ChibiRuby` 一样的 **100% 纯托管零原生库**——全进程仅保留 `ocgcore.dll` 一份原生库，从根上消除两份原生 Lua 动态库符号冲突与跨平台打包负担（同时支持切换 `NLuaBackend` / `MoonSharpBackend`）。
   - **编译与运行双轨分发**：开发与 Mod 期实时编译 `.ers` 热重载；发布期 CLI 支持将官方核心脚本离线预编译为字节码或嵌入式 C# `ReadOnlySpan<byte>`（`.g.cs`），实现启动零 IO、零编译开销。
2. **零装箱标记值 `EraValue` + UTF-8 键驻留（借鉴 `MRubyValue.cs`）**：
   - C# ↔ Lua 边界传值采用轻量值语义与 `[MethodImpl(AggressiveInlining)]`，热路径传值尽量零装箱、零堆分配；高频成员名使用预驻留，避免 UTF-16 ↔ UTF-8 反复转码。
3. **零闭包 `Await<TState>` + One-Shot `EraContinuation`（借鉴 `MRubyFiberScheduler.cs`）**：
   - **`EraCoroutineScheduler.Await`** 及零闭包重载 **`Await<TState>(state, static (rt, s) => ...)`**：将等待点击、选项、`YGOProSharp` 整局决斗等 C# 异步任务无缝映射为 `.ers` 里的同步直写调用（写手零 `await` 负担，热路径零闭包分配）。
   - **`Suspend()` → One-Shot `EraContinuation`**：先在 `ConcurrentDictionary` 登记停靠槽再立即 `Yield`，通过原子 `TryRemove` 结算 `Resume(val)` / `SetCancelled()` / `SetException(ex)`，彻底杜绝“先 Resume 后 Suspend”竞态与双挂起（No double-parking）；切场景或热重载释放时通过 `DisposalToken` 自动安全取消所有挂起协程。
4. **零 Lua 内置标准库 + 全 C# Opt-In 宿主库（借鉴 `ChibiRuby` vs `ChibiRuby.NIO` 最小权限思想）**：
   - Lua VM **纯粹作为轻量的字节码与协程执行底座**，启动时不加载 Lua 内置标准库（不向脚本暴露 `os` / `io` / `package` / `debug` / `dofile` / `loadfile` / `string` / `table` / `math` / `utf8`），仅保留极小内部原语给编译器生成的 `__era_*` 运行时使用。
   - **全部面向脚本的标准库统一由 C# (.NET 10) 按 Opt-In 方式提供**：
     - `UseCoreStd()`：C# 提供的安全数学（`Math.clamp`/`floor`/`lerp`）、UTF-8 中文安全的字符串操作（告别 Lua `string.sub` 切烂中文的问题）、可序列化确定性随机数（`Rng.next_int`/`Rng.chance`/`Rng.pick`）；
     - `UseEra()` / `UseDuel()`：Era 世界/角色/卡库/演出/决斗 API。
   - **热路径性能守则**：算术/逻辑运算、局部表读写、列表推导 `for` 循环与 `switch` 分支仍直接编译为原生 Lua 指令（避免高频跨 C#/Lua 边界封送）；语义化能力与状态访问才经零反射绑定进入 C#。
   - **天然收益**：安全性拉满、彻底摆脱 Lua 1-based / 字节截断 / 全局随机种子污染，且所有标准库签名与 **`---@meta` Lua 声明文件 + `.luarc.json`** 100% 自动同源产出！
5. **零反射、AOT 友好的双向绑定与序列化（借鉴 `ChibiRuby.Serializer` + `SourceGenerator`）**：
   - 通过 `[EraModule]` / `[EraGlobal]` / `[EraHostType]` / `[EraName]` / `[EraIgnore]` 增量源生成零反射 Lua 绑定与双向 `Formatter`，并用 `[ModuleInitializer]` 自动静态注册，全面兼容裁剪与 NativeAOT。
6. **原生 EmmyLua / LuaLS 双向融合（零 `.d.ers`，内置到 `.lua` 与 `.luarc.json`）**：
   - `EraScript` 原生读取 `.luarc.json`、任意 `.lua`（EmmyLua/LuaLS `---@meta` 或无注解模块）与 Lua 内置标准库，并反向导出 `meta/*.meta.lua`、`.luarc.json` 与内联注解的 `.lua` 产物，保证 C# 后端 API 变更与脚本静态检查 100% 同步。
7. **协议无关调试内核 + 断连防卡死 + 极薄 DAP（借鉴 `MRubyDebugger.cs` + `ChibiRuby.Debugger.Dap`）**：
   - 调试器严格分层：`EraDebugger` 内核（跨线程 `BlockingCollection<DebugCommand>` 队列，不绑定任何传输协议，内建 `hadAttachedClient` 断连保护——IDE 中途断开时自动唤醒阻塞队列并把后续 `debugger` 变为 no-op，防止卡死游戏线程）+ 极薄本地 TCP DAP 壳（如 `127.0.0.1:4711`）。
   - 后期（M5/M6）仅在开发模式启用，依托 `EraSourceMap` 直接在 **VS Code / Rider（LSP4IJ）** 里给 `.ers` 打断点、单步、看局部变量与执行 `debugger`。

### 4.3 关键编译降级规则（EraScript → 标准 Lua）

| EraScript 源码 | 编译出的 Lua | 关键语义保障 |
| :--- | :--- | :--- |
| `let x = 10` / `const y = 20` | `local x = 10` / `local y = 20`（Lua 5.4 为 `local y <const> = 20`） | `const` 重赋值在 TypeChecker 期直接报编译错 |
| `a != b` / `a && b` / `!x` | `a ~= b` / `a and b` / `not x` | 完整遵循 C#/JS 运算符优先级 |
| `a += b` | `a = a + b`（Luau 为原生 `a += b`） | 复合赋值目标若含副作用表达式则自动暂存局部临时变量，防止重复求值 |
| `a?.b` / `fn?.(x)` | `__era_opt(a, "b")` / `__era_opt_call(fn, x)` | `nil` 时安全短路返回 `nil`，不抛异常 |
| `a ?? b` / `a ??= b` | `__era_coalesce(a, b)` / `if a == nil then a = b end` | **严格只判断 `a == nil`**（`false ?? true` 结果为 `false`，修掉 Lua `or` 的经典坑！） |
| `x switch { ... }` | `if / elseif / else` 链（属性模式与关系模式静态展开） | 零运行时模式解析开销，编译期检查通配 `_` 或 `#complete` 穷尽 |
| `record R(...)` / `r with { k: v }` | 构造表 / `__era_with(r, { k = v })` | 轻量浅拷贝不可变更新，值相等语义 |
| `class C(...)` / `obj.method(x)` / `let f = obj.method` | 共享元表类 / `obj:method(x)` / `function(...) return obj:method(...) end` | 写手始终用 `.` 零 `\`；直接调用走零分配元表分派，脱离调用点自动绑定 `this` 防丢失 |
| `interface I { ... }` | *(完全擦除，0 字节输出)* | 仅在 `TypeChecker` 阶段做结构化/显式契约校验 |
| `const { a, b } = obj` / `[...xs, y]` | `local a, b = obj.a, obj.b` / `__era_spread(...)` | 解构与展开编译为直观局部赋值与轻辅助函数 |
| `arr[i]` / `arr[^1]` / `arr[a..b]` | `arr[(i) + 1]` / `arr[#arr]` / `__era_slice(arr, a, b)` | 统一 0-based 索引与 C# 范围语义，Emitter 自动转换（`Map<K, V>` 整数键不 `+1`） |
| `arr.filter(fn).map(fn)` | `__era_filter` / `__era_map`（或直接内联 `for` 循环） | 统一现代 JS 链式集合操作，可做简单融合减少中间表分配 |
| `x \|> f(a) \|> g()` | `g(f(x, a))` | 编译期零开销静态展开，不产生任何运行时包装 |
| `50 <= x < 200` | `local _t = x; (50 <= _t and _t < 200)` | 链式比较保证中间表达式仅求值一次 |
| `x in [1, 2, 3]` | `x == 1 or x == 2 or x == 3`（非常量则走 `__era_in`） | 常量卡号/时段列表零临时表分配 |
| `with (aria) { .smile("Hi"); .favor += 5 }` | `local _w = aria; _w.smile("Hi"); _w.favor = _w.favor + 5` | 零闭包分配，无点号调用正常访问外部/全局作用域 |
| `[c.name for c of xs if c.ok]` | 单趟 `for _, c in ipairs(xs) do if c.ok then _r[#_r+1] = c.name end end` | 零闭包、零中间表，热路径极速 |
| `import { f } from "./m.ers"` | `local _m = __era_import("m"); local f = _m.f` | 隔离模块作用域，编译期检测循环依赖 |
| `cond ? a : b` | `(function() if cond then return a else return b end end)()`（Luau 为 `(if cond then a else b)`） | 同样避免 `a == false` 时 Lua `and/or` 误判 |
| `for (let x of arr)` | `for _, x in ipairs(arr) do ... end` | 零心智负担遍历 |
| `aria.smile("你好")` | `__era_say(aria, "smile", "你好", ...)` | **编译期直接注入稳定文本 Key**，运行时零哈希开销直查 ParaTranz 翻译表！ |
| `@Talk(priority: 250) function first_meet() { ... }` | `local function first_meet() ... end; __era_register_hook("Talk", "first_meet", { priority = 250 }, first_meet)` | 对接 `EraHookRegistry` 优先级与分发，同时保留函数名供 ParaTranz / `once` / 调试器使用 |

> **编译器自身的现代 C# 14 工程规范**：`EraScript` 内部实现同样贯彻现代 .NET 10 实践——不可变 `sealed record` AST 节点 + C# `switch` 模式匹配遍历、`ReadOnlySpan<char>` 零分配分词、`FrozenDictionary` 关键字查找、Primary Constructors、Collection Expressions `[...]`、全链路 `<Nullable>enable</Nullable>` 与 0 警告构建。

### 4.4 SourceMap 与诊断体验
- 每个编译单元生成精确的 `LuaLine -> (EraFile, EraLine, EraColumn)` 映射表（`EraSourceMap`）。
- 编译期报错支持多错误收集（计划于 v0.2 强化 Parser 错误恢复）。
- 运行期 Lua 异常自动经 `EraSourceMap.RewriteErrorMessage` 翻译回 `.ers` 源文件的真实行号与代码片段，推送到 Godot 调试浮窗。

---

## 5. 与本地上游仓库的复用与边界

| 上游仓库 | 复用策略 |
| :--- | :--- |
| **`EraScript` (`v1.0.0`)** | 单向引用 `EraScript`、`EraScript.Generators`（含 `[EraSerializable]`）与 `EraScript.Runtime`（零 Lua 标准库 `LuaCSharp` 默认后端，按需可切 `NuLuaBackend` Lua54+Luau / `NLua` / `MoonSharp`）；开发期直接配套 `ers` CLI、`EraScript.Lsp` 与 `EraScript.Studio`。 |
| **`YGOProSharp`** | 单向引用 `Abstractions / Generators (Analyzer) / Core / Protocol (InMemoryNetworkTransport + YGOClient) / NativeApi / Native / Server / WindBot / AgentBridge (AgentDuelSession)`。 |

---

## 6. ParaTranz、LSP、DAP 与 Studio 完整工具链（`EraScript v1.0.0` 已全部就绪）

1. **ParaTranz 与多格式 i18n 一级原生支持**：
   - 由于 `EraScript` 编译器直接解析所有配置块与演出调用（`aria.smile("...")`、`.erk` `aria.smile: ...`、`ask([...])`、`nar("...")`），**`ParaTranzExtractor` 直接遍历 AST 即可 100% 精准生成 ParaTranz JSON**（自动填满 `key`、`original`、`context(speaker, expr, file:line)`、`stage`），并静态校验 `{player}` 占位符与 `[-]` / `[>]` / `[shake]` 标签。
   - 运行时 `I18nService` 原生直读 ParaTranz JSON、`.po`、`.csv`、`.tsv` 与 Godot `.csv`。
2. **全套创作者工具链（已在 `EraScript` 独立仓库实现）**：
   - **`EraScript.Cli`（`ers`）**：支持 `ers check | build | fmt | pack | run | i18n | dap | studio`，含 `EraFormatter` 格式化与 `EraBundle` 零 IO 预编译包；
   - **`EraScript.Lsp` + `vscode-erascript`**：纯 C# LSP 3.17 服务器（实时红线报错、悬停与内联 `InferredTypeHint`、补全、定义跳转）及单点真源语法生成（TextMate / CodeMirror 6 / highlight.js）；
   - **`EraDebugger` + `EraDapSession`**：内置断连防卡死保护与本地 TCP DAP 调试器；
   - **`EraScript.Studio`**：本地可视化工作台（`http://127.0.0.1:5270`），支持 `.erk` 积木/流图双视图编辑、`.erc` 表单编辑、实时试跑与 i18n 矩阵。


---

## 13. 借鉴 Jai 语言的核心特性与 Roslyn 源生成器（已实现）

### 13.1 Jai 风格四大核心特性

1. **`defer` 作用域退出清理（LIFO 逆序执行）**：
   - 支持单语句 `defer camera_reset()` 或块级 `defer { ... }`；
   - 离开当前词法块、循环 `break`、或函数提前 `return expr` 时自动按 **后进先出（LIFO）** 逆序展开；`return expr` 会先暂存返回值再执行 `defer`，确保返回值不被副作用破坏。
2. **`using` 无缩进作用域成员引入**：
   - `using aria` 将目标的已知属性与角色表情直接引入当前作用域（零大括号嵌套）；
   - 若多个 `using` 目标暴露同名成员，编译器直接报静态歧义错误 **`ERA209`**。
3. **Jai 风格增强 `for` 循环**：
   - 区间迭代：`for (0..5)`（半开）、`for (0..=5)`（闭区间）、`for (i of 0..=5)`；
   - 隐式迭代变量：`for (cards)` 自动提供 `it` 与 0-based `it_index`；
   - 逆序迭代：`for (< cards)`、`for (< 0..4)`，编译为原生 Lua 数值倒序循环。
4. **`#assert` 与 `#run` 编译期求值（Comptime）**：
   - `#assert(cond, "msg")` 在编译期由纯 C# `ComptimeEvaluator` 校验（失败报 **`ERA210`**，运行期 0 字节输出）；
   - `#run expr` 在编译期执行纯函数/常量表达式并将结果直接折叠为 Lua 字面量（运行期零调用开销）。

### 13.2 Roslyn 零反射源生成器（`EraScript.Generators`）

为了彻底消除"在 C# 运行时手写 `new LuaFunction(...)` + 在 `HostTypeCatalog` 再抄一遍类型签名"以及"逐个成员手填蛇形名"的重复代码，通过 `IIncrementalGenerator`（[EraBindingGenerator.cs](../../EraScript/src/EraScript.Generators/EraBindingGenerator.cs)）实现单点真源：

- `[EraModule]` / `[EraGlobal]` / `[EraHostType]`：类级单特性自动扫描全部兼容的 `public` 方法与属性并转为 `.ers` `snake_case`（自动剥离 `Async` 后缀与常见 `Era`/`Module` 词缀），生成零反射 `InstallToLua(LuaState)`、`RegisterToCatalog(HostTypeCatalog)` 与 `ToLuaTable()`；
- `[EraName("custom")]` / `[EraIgnore]`：仅在个别成员需要自定义名或排除暴露时使用。


### 13.3 Jai 风格编译工作台（`EraWorkspace` + `build.ers` 元编程）

对齐 Jai 的 `compiler_create_workspace` / `add_build_file` / `add_build_string` / 消息拦截流水线：

- **纯 C# API（[EraWorkspace.cs](../../EraScript/src/EraScript/Workspace/EraWorkspace.cs)）**：
  - `EraWorkspace.Create("core_mod", options)` 创建相互隔离的编译工作台；
  - `ws.Define("MASTER_LP", 8000)` 注入编译期常量（供 `#assert` / `#run` 使用）；
  - `ws.AddBuildFile` / `ws.AddBuildDirectory` / `ws.AddBuildString` 添加 `.ers` 源码；
  - `ws.OnMessage(...)` 订阅 `FileParsed` / `TypeChecked` / `CodeEmitted` / `ParaTranzExtracted` / `Diagnostic` / `Complete` 消息流，且允许在编译过程中动态调用 `AddBuildString` 注入新生成的 `.ers` 代码；
  - 统一输出 `.lua` 产物与聚合 `*.paratranz.json`。
- **脚本侧元编程模块（[EraWorkspaceModule.cs](../../EraScript/src/EraScript.Runtime/Workspace/EraWorkspaceModule.cs)）**：
  - 通过 `EraRuntime.UseWorkspace()` 按需注入（同样由 Roslyn 源生成器 `[EraModule]` 零反射生成），支持直接编写 `build.ers` 自行创建并编排工作台构建。


### 13.4 Jai 风格模式匹配（`enum` + `#complete` + `#through` + 区间/`|` 模式）

- **声明 `enum`**：`enum DuelPhase { Draw, Standby, Main1, Battle, Main2, End }`（支持显式值与 `export enum`）；
- **表达式 & 语句双形态**：同时支持 `phase switch #complete { ... }` 表达式与 `switch #complete (phase) { case ...: ... }` 语句；
- **默认无隐式穿透 + 显式 `#through`**：`switch` 语句分支默认不穿透（无需手写 `break`），需要级联时显式写 `#through`（在 `switch` 外误用报 **`ERA213`**）；
- **`#complete` 枚举穷尽校验**：编译期验证是否覆盖全部枚举成员，遗漏直接报 **`ERA212`** 并列出缺失成员名；
- **丰富模式**：支持区间模式（`0..50` / `80..=100`）、多值或模式（`"B" | "C"`、`DuelPhase.Draw | DuelPhase.Standby`）、关系模式（`>= 500`）、属性模式（`{ dp: >= 200 }`）与 `when` 守卫。


### 13.5 多格式本地化导出/导入（ParaTranz JSON / GNU Gettext `.po` / `.csv` / `.tsv` / Godot `.csv`）

通过 [LocalizationFormats.cs](../../EraScript/src/EraScript/Localization/LocalizationFormats.cs) 的 `LocalizationCodec` 与 `EraWorkspace` 无缝打通：

- **ParaTranz JSON**（`.paratranz.json`）：原生对接 paratranz.cn 协作翻译平台；
- **GNU Gettext `.po`**（`ToPo` / `FromPo`）：使用 `msgctxt` 承载唯一 key、`#.` 承载语境注释，兼容 Poedit / Weblate / Crowdin 与 Godot 4 原生 PO 导入；
- **RFC 4180 `.csv` & `.tsv`**（`ToCsv` / `FromCsv` / `ToTsv` / `FromTsv`）：完整支持跨行文本、引号、逗号与制表符转义；
- **Godot 4 原生多语言 `.csv`**（`ToGodotCsv` / `FromGodotCsv`，格式 `keys,zh_CN,en`）：可直接拖入 Godot 4.7 生成 `.translation` 资源；
- **译文一致性校验**：`LocalizationCodec.ValidateTranslations` 自动比对原文与译文的 `{placeholder}` 与 `[tag]` 集合（不一致报 `ERA302` / `ERA303`）；
- **工作台与 `build.ers` 联动**：在 `EraWorkspaceOptions.ExportLocalizationFormats` 添加格式，或在 `build.ers` 中调用 `Workspace.export_localization(ws, "po")` / `"csv"` / `"tsv"` / `"godot_csv"` 即可一次构建多格式同步导出。
