# 用 EraScript 管理 Mod 和制作 DIY 卡

内置原创卡的主卡组与额外卡组构成、三条召唤路线、Lua 片段声明和原生测试见[原创预组与原生 AI 观战](ORIGINAL_DECKS.md)。

## 给已注册的卡换图

在活动项目的 `data/cards/art/` 或 `mods/<id>/data/cards/art/` 放入按十进制卡号命名的方形插画，例如 [90000301.png](../data/cards/art/90000301.png)。原文、卡名、效果和数值仍由卡片声明提供。随附的 59 张原创插画由 NAI 5 制作，按卡号对应[星钢、星咏和宙隙](../data/cards/10_triad/)以及[星光和箱庭](../data/cards/20_starter/)。

- 同一目录按 PNG、WebP、JPG、JPEG 顺序选图。Mod 按启用顺序覆盖项目，禁用后回退。项目和 Mod 没有同号图时再查询外部卡库，最后尝试别名。编号为零的暗置卡始终不取图。
- [索引](../backend/EgoPro.Backend/Content/WorkspaceCardArt.cs)在启动和成功热载时重建。新图写完后可从工坊重新加载，再打开检视确认。并非所有正在播放的对战动画都会即时换图。空文件或无效命名不会注册。无法解码的图使用占位图。
- 项目卡图的 `.png.import` 保持 `importer="keep"`，这样包内仍有原始图像可供首次运行释放。外置 Mod 无需生成导入文件。外部扫描卡库仍放在自备目录，不要把它复制到本目录。分发前单独核对图片授权。

## 清单从 mod.ers 开始

新建包可以复制[信号台](../.agents/skills/egopro-mod/assets/signal_post/mod.ers)。用普通 UTF-8 文件。清单放在 Mod 根目录，单独读取，不会被当作事件脚本执行。

```ers
mod("coast_workshop")
    set_name("海岸工作间")
    set_author("工坊示例")
    set_description("两张原创试车卡")
    set_kind("diy_cards")
    set_version("1.0.0")
    set_api_version("1")
    set_load_order(120)
    set_enabled(true)
    set_bundle(false)
    add_tag("racing")
```

- 第一条为 `mod("稳定 ID")`，名称 `set_name` 必填。每个字段写一次。标签用 `add_tag`，依赖用 `add_dependency("包 ID")`，两者可重复。依赖记录供工坊查看，当前仍需手动安排加载顺序。
- [解析器](../backend/EgoPro.Backend/Scripting/EraLiteralCall.cs)使用上游 EraScript 的语法树。只接收声明和字面量，不执行清单、不开放脚本权限。每份最多 65,536 字符。未知设置、重复设置和计算表达式均报错。
- [工坊](../backend/EgoPro.Backend/Studio/StudioManifestService.cs)扫描、新建、编辑、ZIP 导入与 [Godot 导出](../addons/project_mods/plugin.gd)都优先读 `mod.ers`。只有 `mod.json` 的旧 Mod 可继续读取，保存时写出新清单，旧文件保留。损坏的新清单禁止加载或导出，修好后重新扫描。没有任何清单的历史目录保持按文件夹名识别。ZIP 可直接放根，也可以多一层包名目录。
- [加载顺序](../.agents/skills/egopro-mod/references/loading.md)是本机用户状态，仍写 `mod_load_order.json`。工程定位、存档、已有语言包与上游独立工具沿用各自格式。剧情和配置继续按[内容分层](ERASCRIPT_ARCHITECTURE.md)使用 `.erk`、`.erc` 和 `.ers`。更改清单后重新扫描，替换已挂载 PCK 或卡库时重启对应会话。

## 制作第一副试验卡

准备独立的 `cards/` 目录，每张卡一个 `.ers` 文件。目录可以放在 Mod 下，但不能放入自动执行的 `scripts/`。先看[海风试车券](../examples/coast_workshop/cards/01_90107101.ers)与[巡海检修员](../examples/coast_workshop/cards/02_90107102.ers)。

```ers
card(90107101)
    set_name("海风试车券")
    set_kind("spell")
    set_text("自己抽1张卡。")
    set_trigger("activate")
    draw(1)
```

从仓库根执行以下命令。输出应选尚不存在且位于输入树外的目录。

```powershell
dotnet run --project backend/EgoPro.CardForge -- examples/coast_workshop/cards .external/CoastCards-demo
```

[CardForge](../backend/EgoPro.CardForge/Program.cs)会递归读入目录，校验卡号与字段，在新目录产出 `cards.cdb` 和 `script/c卡号.lua`。编译失败不发布半个包。请检查目录清单，确认卡号与自己的其他挂载源无冲突。用 EgoPro 的外部数据源选择生成目录，保留原有基础脚本与卡库。**工坊启用 Mod 不会自动加载自制 Lua**。生成物由决斗核心读取，不能把它放进 EraScript 运行时。测试前重新创建对局。

| 声明 | 含义 |
|---|---|
| `card(编号)` | 文件首项，整数 1 到 99,999,999。示例用原创段 90000001 以上，编译时检测本批重号。 |
| `set_name` 与 `set_text` | 字符串。卡名和效果原文写入 CDB，唯一效果复用 `str1`。不会从自然语言猜测脚本。 |
| `set_kind("spell")` | 通常魔法，配 `set_trigger("activate")`。无需怪兽属性。 |
| `set_kind("monster")` | 效果怪兽配 `set_trigger("normal_summon")`，通常召唤成功的场合选发。需要等级 1–12、攻守 0–99,999、属性和种族。 |
| `set_attribute` 与 `set_race` | 属性可用 earth、water、fire、wind、light、dark、divine。种族首批支持 warrior、spellcaster、machine、dragon、cyberse。用带引号的小写名称。 |
| `draw(1)` 或 `recover(600)` | 每张卡仅一个固定对自己的效果，抽 1–60 张或回复 1–99,999 LP。抽卡在发动检查时确认是否能抽。 |
| `set_once_per_turn(true)` | 可选。以卡号限制一回合使用一次，相同卡名不同卡号需要另行设计共享键。 |

[声明校验](../backend/EgoPro.Backend/CardAuthoring/CardDefinition.cs)、[Lua 展开](../backend/EgoPro.Backend/CardAuthoring/OcgLuaWriter.cs)和[卡库生成](../backend/EgoPro.Backend/CardAuthoring/CustomCardDatabase.cs)彼此独立。脚本使用 `GetID()`、`aux.Stringid` 和标准核心常量。目标函数检查时不结算。发动时登记操作信息，结算才抽牌或回复。当前没有通用费用、取对象、目标重定向、多效果或自然语言转 Lua。遇到这些需求先扩充有测试的声明类型。

## 与 DataEditorY 配合

2026-12-13 核对本机 Extra 的文件版本 3.6.1 与 [GitHub 的 v3.6.1 正式发布](https://github.com/kkr223/DataEditorY/releases/tag/v3.6.1)相同。对照 [项目说明](https://github.com/kkr223/DataEditorY)和本地 `resources/ai-skills/script_generation.md`、`script_test.md`、`lua-intel/` 与 `yugioh-card/` 查阅写卡、检查与制图流程。没有覆盖本地工具或导入其资源包。

1. 复制生成目录作为工作副本。在 Extra 打开副本内的 CDB，选择卡号，检查攻击力、类型、描述、脚本提示与效果分类。Lua 的 `CATEGORY_*` 和卡库的 `category` 是两套位表。
2. 在 Extra 的卡图编辑中使用原创或已许可插图，检查语言、注音、字重和换行，将整卡图按卡号导出到工作副本的 `pics/`。保留分层源图和署名。CardForge 只负责规则与文本，不绘制卡图。
3. 改动逻辑时优先改源文件，生成到新目录，手工修改的 Lua 不会反写回声明。发布前核对源目录、生成版本、禁限表和所需核心。不要把本机的素材或购买包发给其他作者。
4. [编译测试](../backend/EgoPro.Backend.Tests/CardPackCompilerTests.cs)读取 SQLite 并检查目录识别。[双核心回归](../backend/EgoPro.Backend.Tests/CardForgeDuelTests.cs)用最小辅助函数和原创牌序，分别驱动 EDO 与 KCG，验证效果消息、数量与返回主要阶段。真实卡库的全局脚本需与核心版本匹配。
