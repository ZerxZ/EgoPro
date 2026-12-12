=== mods/ 开放模组目录（支持热重载）===
每个模组放在独立子目录 mods/<mod_id>/ 下，可按需包含：
- mod.json       模组元信息与启停配置
- scripts/       模组 EraScript 脚本（.ers / .erk）
- data/          模组角色 .erc 与 monster_genders.json 覆写
- localization/  模组多语种翻译（散文件或 .zip 语言包，自动覆盖基础词条）
- package/       模组 .pck 资源包
- portraits/     角色立绘与可选择差分

原文使用 data/text/*.erc 的 ui_text，译文使用 localization/<locale>/*.json。
按角色单独指定剧场入口时使用 vn_scene("npc.<角色ID>")、set_script 和 set_entry。
引用独立脚本使用 mods/<文件夹名>/scripts/kojo/<文件>.erk。读档需要该 Mod 仍处于启用状态。
只随项目分发清单标记 bundle 的 Mod。普通本地私人目录不进入导出包。
示例见 data/ui/README.md、docs/ERASCRIPT_ARCHITECTURE.md 与 docs/STORY_RUNTIME.md。
