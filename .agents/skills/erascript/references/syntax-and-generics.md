# EraScript Syntax, Gradual Inference & Generics Reference

## 1. Gradual Type Inference (Types Are Always Optional)

Every type annotation in EraScript is optional. The compiler infers types across:
- Variables: `let hp = 100` (`int`), `const title = "Hero"` (`string`).
- Untyped `record` & `class` fields/getters/methods:
  ```ers
  record Reward(dp = 100, rank = "A")
  class Counter(public count = 0) {
      public get doubled => this.count * 2
      public add(step = 1) {
          this.count += step
          return this.count
      }
  }
  ```
- **Call-site polymorphic untyped functions**:
  ```ers
  function wrap(x) {
      return { item: x, count: 1 }
  }
  const w1 = wrap(aria)  // inferred { item: Chara, count: int } -> w1.item.smile(...) checked!
  const w2 = wrap(42)   // inferred { item: int, count: int }
  ```
- **Object literal shape inference + dynamic extension**:
  ```ers
  let bag = { hp: 100 }
  bag.mp = 50                 // shape extends to { hp: int, mp: int }
  const total = bag.hp + bag.mp // inferred int
  const typo = bag.hpp        // non-blocking Warning ERA214 listing known properties
  ```
- **Compile metadata**: `EraCompileResult.TypeInfo` exposes `TopLevelSymbols`, `Functions`,
  `ExprTypes`, and `TypeHints` (`InferredTypeHint`) for IDE Inlay Hints & hover tooling.

## 2. Readability-First Type Guard (`ERA223`) & Built-In Containers

To keep game scripts readable and prevent type/metatable gymnastics:
- **Built-in container & function types supported**: `T[]`, `T?`, `Map<K, V>` (integer keys do NOT undergo Lua `+1` shifting), `(x: A, y: B) => R`, concrete `enum`, `record`, `class`, and `interface`.
- **Forbidden (`ERA223`)**: User-defined `<T>` generic declarations/call-site `<T>` arguments and low-level metatable/reflection operations (`setmetatable`, `getmetatable`, `rawget`, `rawset`, `rawequal`, `rawlen`, `typeof`, `keyof`). Use gradual type inference or concrete domain records/interfaces instead.

## 3. C# 12-14, JS/TS & YueScript Idioms

- **Null safety & flow narrowing**: `T?`, `?.`, `?.()`, `??`, `??=`, `if (x is null) return`, `if (x is not null) { ... }` (works inside functions and at top level).
- **Immutable `record` + `with`**: `let next = reward with { dp: reward.dp + 50 }`.
- **Primary-constructor `class`**: `public` / `private` / `readonly` fields, `static` methods, `get`/`set` computed properties, `implements IContract` (no deep `extends` chains). Detached methods (`let f = obj.method`) auto-bind `this`.
- **0-based slicing & from-end indexing**: `arr[0]`, `arr[^1]`, `arr[1..4]`.
- **Collection helpers**: `filter`, `map`, `find`, `some`, `every`, `count`, `sort_by`, `push`, `length`.
- **Destructuring & spread**: `const { dp, rank } = reward`, `const [head, ...tail] = list`, `[...a, ...b]`, `{ ...defaults, lp: 4000 }`.
- **YueScript ergonomics**:
  - Pipe: `hand |> filter(c => c.level == 4) |> take(3)`
  - Chained comparison: `50 <= aria.favor < 200` (middle expression evaluated once)
  - Membership: `code in [90000101, 90000102]` (constant list expands to `== or ==`, zero table allocation)
  - List comprehension: `[c.call_name for c of party if c.stamina >= 200]`
  - `with (obj) { .smile("Hi"); .favor += 5 }`
  - `if` / `switch` expressions.

## 4. Jai-Inspired Features

- **`defer`**: LIFO cleanup on scope exit, loop `break`/`continue`, or early `return expr` (return value is saved before running deferred statements):
  ```ers
  camera_zoom(1.3)
  defer camera_zoom(1.0)
  ```
- **`using`**: un-indented scoped member import (`using aria` brings properties & character expressions into scope; ambiguity across multiple `using` targets emits `ERA209`).
- **Enhanced `for`**:
  - Exclusive / inclusive ranges: `for (0..5)`, `for (0..=5)`, `for (i of 0..=5)`
  - Implicit `it` and 0-based `it_index`: `for (cards) { ... }`
  - Reverse iteration: `for (< cards)`, `for (< 0..4)`
- **Comptime `#assert` & `#run`**:
  - `#assert(MASTER_LP == 8000, "LP mismatch")` — checked at compile time (`ERA210` failure, `ERA211` non-constant), 0 bytes in Lua.
  - `#run expr` — folds constant/pure expressions at compile time into Lua literals.
- **Exhaustive `switch` & explicit fallthrough**:
  - `enum E { A, B, C }`
  - `e switch #complete { E.A | E.B => 1, E.C => 2 }` (`ERA212` if any enum member is missing)
  - `switch #complete (e) { case E.A: ... #through; case E.B: ... }` (no implicit fallthrough; `#through` outside `switch` emits `ERA213`).
  - Patterns: literal, `a | b`, ranges `0..50` / `80..=100`, relational `>= 500`, property `{ player_won: true, turns: <= 3 }`, `when` guards, `_` wildcard.

## 5. Declarative Config Blocks (`.erc`) & Modern EraBasic Text-First Kojo (`.erk`)

### `.erc` — Character & Static Config (`EraFileKind.Config`)
```erc
// Supports both brace syntax and Xmake-style scope syntax + directory _defaults.erc
defaults { category: "relationship" }

talent lover {
    kind: "bool"
    name: "恋慕"
    desc: "愿意与你并肩作战的特别存在。"
    order: 20
}

// Xmake-style scope syntax is also supported:
chara("aria")
    set_name("艾莉娅")
    set_talent("lover", false)
    set_expressions("normal", "smile", "surprised", "excited")
```
Built-in core config kinds are `game`, `chara`, `talent`, `item`, `location`, `flag`, plus `defaults`. Game-specific config block kinds (e.g., `card_pack`, `duel_ruleset`) can be registered externally via `HostTypeCatalog.RegisterConfigKind(...)`.

### `.erk` — Modern EraBasic Text-First Kojo (`EraFileKind.Kojo`)
```erk
// Unified @-prefixed ALL-CAPS directives + dot-expression speaker syntax
@TALK(PRIORITY: 250, ONCE: true)
@KOJO first_meet
    @DO trans("fade", { time: 1.5, bg: "night_street" })
    @DO bgm("night_theme")

    > 夜色降临，街道外下起了细雨。
    aria.surprised: 咦？[-]你这么晚还在这里吗？
    leon.smirk: 哼，[shake]别浪费时间了。
    .smile: 一起加油吧，{player}！

    @IF aria.talents.lover
        .blush: 有你在真好！

    @RANDOM
        [WEIGHT: 2] aria.smile: 今天手气一定很好！
        [WEIGHT: 1] aria.excited: 来试试新构筑吧！

    @CHOICE "solo" 独自迎战
        @DO world.dp += 100
    @CHOICE "coop" 和搭档配合 [LOCK: aria.favor < 50, REASON: "需要好感 >= 50"]
        aria.happy: 交给我吧！

    @DO {
        const bonus = Math.floor(aria.favor / 5)
        world.dp += bonus
    }

    @RETURN true
```
- `.erk` compiles directly into standard EraScript AST via `ErkKojoParser`, preserving exact `.erk` line numbers for `ERA206` (expression typos), `ERA207` (talent typos), `ERA218` (config blocks disallowed), and `ParaTranzExtractor`.
- `.erk` uses `@`-prefixed ALL-CAPS English directives (`@KOJO`, `@IF`, `@ELSEIF`, `@ELSE`, `@MATCH`/`@CASE`, `@RANDOM`, `@WHILE`/`@BREAK`/`@CONTINUE`, `@CALL`/`@JUMP`, `@CHOICE`, `@DO`, `@RETURN`, `@IMPORT`) and dot-expression speaker lines (`speaker.expr: text` / `.expr: text`), while dialogue text can be in any language. `.erc` domain config blocks & field keys also accept Chinese/Japanese aliases and always compile to canonical English.
- `.ers` works completely standalone as a typed Lua superset via `EraRuntime.CreateStandalone()` / `HostTypeCatalog.CreateStandalone()`. Standard Lua syntax (`local`, `then...end`, `for ... do ... end`, `repeat...until`, `obj:method()`, `..`, `#`, `--`, `~=`, `nil`, `and`/`or`/`not`) is **valid/legal** for migration compatibility but **not recommended** — emitting non-blocking `ERA401` (`Info`) hints (configurable via `EraDiagnosticOptions`).
