# 装载与验收

## 三个独立步骤

1. **工作台发现**。[ProjectFiles](../../../../modules/authoring/ProjectFiles.cs) 读取项目、指定 Mod 父目录的直接子目录，跳过没有 `mod.ers` 的子目录。默认星辉城自动扫描 `content/mods/`。检阅外部项目需显式指定 `--mods` 才会合并。测试时可将待测包放在独立的父目录，避免其他包干扰。
2. **游戏构建**。[Resources.targets](../../../../apps/game/Resources.targets) 在 .NET 构建时把明确允许的内容复制到 `apps/game/generated/`。当前白名单包含龙宫三姐妹。新增随包 Mod 要在获准变更构建时按对应目录配置清单、ERC、ERK、WebP 和 PNG 的输入和 `generated/mods/<id>/` 目标。避免整个复制本机所有扩展和私有素材。改源后重新构建并让 Godot 导入，禁止手改生成物。
3. **运行时合并**。[PackFiles](../../../../apps/game/bridge/PackFiles.cs) 读取游戏内的源副本。工作台与游戏共用 [ContentAddons](../../../../modules/content/ContentAddons.cs) 解析固定清单。目录名不匹配或清单非法会报错。关闭 `enabled` 或 `bundle` 会跳过装载，不能据此认定文件已经排除在发行包外。

基础扩展接纳 `data/residents/*.erc` 和 `scripts/scenes/*.erk` 的直接子文件。可选 `data/cards/<八位原创卡号>.erc`、`art/cards/<卡号>.png`、`data/free_decks/*.erc`，严格使用[内置三人联动模板](../../../../content/mods/ryugu_sisters/README.md)。禁止把 Lua 或 Shader 放入住民包执行。文件名使用 ASCII 字母、数字、下划线或连字符。禁止与项目或其他包重名覆盖，连大小写变体也应避免。图片映射保留精确大小写。工作台开启时会检查所有已启用的内容，筛选项只影响展示。

## 从仓库根验证

```powershell
dotnet run --project apps/workbench -- --mods content/mods --resident ryugu_aori --preview
dotnet run --project apps/workbench -- --scene welcome_ryugu --preview
dotnet test tests/EgoPro.Content.Tests/EgoPro.Content.Tests.csproj -m:1
dotnet test tests/EgoPro.Workbench.Tests/EgoPro.Workbench.Tests.csproj -m:1
```

检阅独立包时把父目录、角色与事件 ID 换为对应值。确认住民身份、问候、个人会话、同组初遇、头像和预组席位。副本中分别测试缺图、清单停用和重复发言人。工作台返回 0 表示验证成功，1 为内容问题或无匹配，2 为参数错误。

需要验证游戏时先按[开发说明](../../egopro-dev/SKILL.md)隔离档案。实测进入大厅、点选单人、组合不同住民、切换会话与返回。改动资源投影需额外检查导出后的文件和运行日志。只有工作台通过时，交付应明确尚未验证游戏或发行版。

[旧装载流程](../../../../legacy/egopro/.agents/skills/egopro-mod/references/loading.md)仅供历史对照。新版不使用旧工作区的 `EGOPRO_PROJECT_DIR`、ZIP 工坊、`mod_load_order.json`、增量覆盖或旧版隔离脚本。
