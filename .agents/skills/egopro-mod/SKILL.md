---
name: egopro-mod
description: 为新版 EgoPro 创建并检阅随包住民 Mod、人物立绘、问候、初遇和 EraScript 会话。用于排查工作台能看到但游戏未加载、角色混淆、立绘缺失等问题。新增宿主能力或修改本体用 egopro-dev。
---

# EgoPro 住民 Mod

从含 [EgoPro.slnx](../../../EgoPro.slnx) 的仓库根执行命令。先核对 [AGENTS.md](../../../AGENTS.md) 和[真实示例](../../../content/mods/ryugu_sisters/)。新版 Mod 可新增住民、会话、场景图、纪念卡、受限联动怪兽与自由预组，参考[龙宫示例](../../../content/mods/ryugu_sisters/README.md)。两位开局宿敌仍由本体定义。

立绘与卡图先查[NAI 5 工具](../../../tools/nai/README.md)。`python -X utf8 tools/nai5.py list` 查看尺寸，默认预览不联网。龙宫角色先读[旧版美术档案](../../../legacy/egopro/mods/ryugu_sisters/ART_PROMPTS.md)，共用画风和独立人物框。住民通过 `set_monster` 关联扩展怪兽，`set_full_portrait` 指定同包的透明全身图 ID。发布前检查边距与游戏内三种卡面。[新增界面主题](../../../modules/content/README.md#界面主题)用 `data/themes/*.erc`，每份一项 `ui_theme`，三色为 `#RRGGBB`，`custom` 保留给玩家。新增效果模板、活动、技能、翻译包或覆盖现有实体需要另做宿主开发，按 [egopro-dev](../egopro-dev/SKILL.md) 追踪支持范围。

## 创作顺序

1. 使用独立前缀和未占用的目录，如 `content/mods/harbour/`。克隆示例结构时更换目录、清单、文件名、角色和事件 ID，重写对白，使用原创或获授权图像。不要改用户已有 Mod 的开关或个人档案。
2. 保存 UTF-8 的 `mod.ers`。清单固定为以下四行字面量，第一行参数与目录一致。只有两个布尔值都为 `true` 时才加载。禁止加入任意脚本、注释、额外字段或其它求值表达式。

```text
mod("harbour")
set_name("港口的朋友")
set_enabled(true)
set_bundle(true)
```

3. 添加 `data/residents/*.erc`、`scripts/scenes/*.erk` 和 `art/scenes/<立绘ID>.webp`（也可用 PNG）。完整示例见[人物与对白](references/content.md)。一个声明一个文件，个人会话在顶层用 `@TEXT greeting` 写问候，纪念卡可用 `@TEXT inscription` 写题词。`@KOJO` 仍需要本人发言。可另写多人初遇。场景不包含分支、扣款或状态写入。 可另附 `scripts/duel/` 口上文件，与该住民 ERC 文件主名一致。
4. 阅读[装载与验收](references/loading.md)。工作台扫描多个扩展目录，游戏构建单独使用[白名单](../../../apps/game/Resources.targets)。目前内置 `ryugu_sisters`。在工作台可预览的新包仍需加入游戏构建白名单并重新构建、导入，才能进入游戏。只创作内容时不要擅自修改项目文件。
5. 交付时说明源目录、依赖、是否已纳入白名单、入口、实际检查结果与未验证项目。检查上游语法用 [erascript](../erascript/SKILL.md)，判定可用命令以[当前宿主](../../../modules/content/README.md)为准。

## 直接检阅

```powershell
dotnet run --project apps/workbench -- --resident ryugu_aori --preview
dotnet run --project apps/workbench -- --project content/projects/starcity --mods content/mods --resident ryugu_aori --scene talk_ryugu_aori --preview
```

换用新包时替换 `--resident` 和 `--scene` 的稳定 ID。支持外部项目，`--mods` 指向放有多个 Mod 的父目录。详见[工作台](../../../apps/workbench/README.md)。

[旧模组系统](../../../legacy/egopro/.agents/skills/egopro-mod/SKILL.md)仅供历史对照。旧版 `signal_post`、`check_mod.py`、`Probe.cs.txt`、工坊清单、项目 JSON 和 CardForge 不适用于新版。禁止把旧工具用于新版，包括技能目录内留存的旧副本。
