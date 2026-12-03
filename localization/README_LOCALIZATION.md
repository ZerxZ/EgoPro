# localization/ 本地化与 `.zip` 语言包示例目录

本目录展示 EgoPro 的标准多语种本地化结构（**100% 中立 UI 与四性别词条，零科乐美素材**）：

- `common.csv`：中 (`zh-CN`) / 英 (`en-US`) / 日 (`ja-JP`) 多语种矩阵示例（含玩家身份、四性别与默认怪兽无性别规则）。
- `zh-CN/ui.json`：简体中文扁平 Key-Value JSON 示例。
- `en-US/ui.json`：英语 ParaTranz JSON 数组格式示例。
- `ja-JP/ui.po`：日语 GNU Gettext `.po` 格式示例。
- **`.zip` 语言包支持**：直接将任意语言压缩包（例如 `en-US-pack.zip`、`ja-JP-pack.zip`）放入本目录或 `mods/<mod_id>/localization/` 即可免解压直读，并自动触发热重载（也可在 EgoProMaker「数据库与规则」中一键打包导出 `.zip`）。

完整指导请参阅仓库文档：`docs/LOCALIZATION_GUIDE.md`。
