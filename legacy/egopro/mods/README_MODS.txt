EgoPro 外部 Mod

每个 Mod 使用独立子目录。下面在 mods/garden/mod.ers 中建立一个默认启用、只供本地使用的示例。

mod("garden")
    set_name("庭院")
    set_version("1.0.0")
    set_kind("content")
    set_api_version("1")
    set_enabled(true)
    set_load_order(120)
    set_bundle(false)

工坊优先读取根目录 mod.ers。只有 mod.json 的旧包仍可读取，保存时生成新清单并保留旧文件。清单不执行代码，出错时禁用该包。标签和依赖可重复写 add_tag("shop") 与 add_dependency("basic")。

按需在同一目录建立子目录。

  data/           .erc 配置和 ui_text 原文，可用同类型同 ID 的声明覆盖部分字段。
  scripts/        .ers 数值与事件函数、.erk 对话。自定义行动示例见项目 scripts/README_SCRIPTS.txt。
  localization/   译文散文件或 ZIP 语言包，保留原文键与命名占位。
  package/        可选的 Godot .pck，替换已挂载包后重启。
  portraits/      按 <角色 ID>/<标签>.png 组织立绘。
  cg/             事件插画。配置条目用 set_mod_id 指向清单 ID。

角色专属剧场可声明 vn_scene("npc.<角色 ID>")，用 set_script("mods/garden/scripts/kojo/visit.erk") 和 set_entry 指定脚本、事件。更名时同步检查脚本路径。在停用或更新 Mod 前先结束对话并另存，续读依赖原来源与源码摘要。

启用和导出分别控制。工坊将本地顺序写入 mods/mod_load_order.json。禁用列表优先，已排序的其余目录启用并先加载，剩余目录按 load_order 和目录名排序。Godot 项目导出插件只收集 bundle 为 true 的 Mod 及白名单文件，需随其导出的译文使用 JSON、PO、CSV 或 TSV 散文件。

启用后在隔离工作区重载，并检查诊断、覆盖字段和读档结果。示例项目包含 era_training、harbor_opening 和 ryugu_sisters，实际分发内容取决于导出方式。
