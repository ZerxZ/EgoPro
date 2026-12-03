# EgoPro 本地化指南与多语种示例（`localization/` + `.zip` 语言包）

> **定位说明**：EgoPro 外部游戏工程统一采用类 RPG Maker 开放 5 目录规范——`scripts/`（EraScript 脚本）、`data/`（静态数据）、`localization/`（本地化散文件与 `.zip` 语言包）、`package/`（可选 `.pck` 资产包）、`mods/`（开放模组），全目录支持 `FileSystemWatcher` 自动热重载与 `F5` 手动热载。

---

## 1. 标准目录结构（散文件 + `.zip` 压缩包 + Mod 覆盖）

```text
MyExternalGame/
├── egopro.project.json
├── scripts/                      # 全部游戏 EraScript 脚本（.ers / .erk）
├── data/                         # 全部游戏静态数据（.erc / .json / monster_genders.json）
├── localization/                 # 本地化语言包（支持散文件 + .zip 免解压直读 + 热重载）
│   ├── README_LOCALIZATION.md    # 本地化速查指南
│   ├── common.csv                # 多语种矩阵表格（keys,zh-CN,en-US,ja-JP）
│   ├── zh-CN/
│   │   └── ui.json               # 扁平 Key-Value JSON
│   ├── en-US/
│   │   └── ui.json               # ParaTranz JSON（英语示例）
│   ├── ja-JP/
│   │   └── ui.po                 # GNU Gettext .po（日语示例）
│   ├── en-US-community.zip       # 社区英语 .zip 压缩语言包（免解压直接识别）
│   └── ja-JP-pack.zip            # 社区日语 .zip 压缩语言包（免解压直接识别）
├── package/                      # 可选 Godot .pck 资产包（原创模型/立绘/音频）
└── mods/
    └── my_translation_mod/
        └── localization/         # Mod 级翻译覆写（同样支持散文件与 .zip）
            └── ja-JP-patch.zip
```

---

## 2. 支持的 4 种本地化格式与英/日完整示例

`ExternalLocalizationManager` 同时在**磁盘散文件**与 **`.zip` 压缩包内部**原生解析以下 4 种格式：

### 2.1 扁平 Key-Value JSON（推荐快速起步：`localization/zh-CN/ui.json`）

```json
{
  "ui.start_duel": "开始决斗",
  "ui.hot_reload": "热重载",
  "ui.settings": "设置",
  "duel.welcome": "外部项目脚本已载入！祝决斗顺利！",
  "duel.turn_banner": "我方回合"
}
```

### 2.2 ParaTranz JSON（推荐众包翻译协作：`localization/en-US/ui.json`）

未翻译词条可将 `"translation"` 留空，引擎会自动按回退链兜底，绝不显示空白：

```json
[
  { "key": "ui.start_duel", "original": "开始决斗", "translation": "Start Duel", "stage": 1 },
  { "key": "ui.hot_reload", "original": "热重载", "translation": "Hot Reload", "stage": 1 },
  { "key": "ui.settings", "original": "设置", "translation": "Settings", "stage": 1 },
  { "key": "duel.welcome", "original": "外部项目脚本已载入！祝决斗顺利！", "translation": "External project scripts loaded! Have a great duel!", "stage": 1 },
  { "key": "duel.turn_banner", "original": "我方回合", "translation": "YOUR TURN", "stage": 1 }
]
```

### 2.3 GNU Gettext `.po`（日语示例：`localization/ja-JP/ui.po`）

支持 `Language:` 头自动识别语种，支持 `msgctxt`（作为稳定 Key）与多行拼接字符串：

```po
msgid ""
msgstr ""
"Language: ja-JP\n"
"Content-Type: text/plain; charset=UTF-8\n"

msgctxt "ui.start_duel"
msgid "开始决斗"
msgstr "デュエル開始"

msgctxt "ui.hot_reload"
msgid "热重载"
msgstr "ホットリロード"

msgctxt "ui.settings"
msgid "设置"
msgstr "設定"

msgctxt "duel.welcome"
msgid "外部项目脚本已载入！祝决斗顺利！"
msgstr "外部プロジェクトのスクリプトを読み込みました！良いデュエルを！"

msgctxt "duel.turn_banner"
msgid "我方回合"
msgstr "自分のターン"
```

### 2.4 多语种 CSV / TSV 矩阵（中/英/日同表维护：`localization/common.csv`）

首列为 `keys`（或 `key` / `id`），后续列为标准 BCP-47 语种标签（如 `zh-CN`、`en-US`、`ja-JP`、`ko-KR`）：

```csv
keys,zh-CN,en-US,ja-JP
role.player,玩家,Player,プレイヤー
gender.male,男性,Male,男性
gender.female,女性,Female,女性
gender.futanari,扶她,Futanari,ふたなり
gender.genderless,无性别,Genderless,無性別
rule.monster_default_gender,默认所有怪兽均为无性别,All monsters default to Genderless,デフォルトではすべてのモンスターが無性別です
notice.free_learning_only,仅供个人学习与免费游玩，零科乐美素材,For personal learning & free play only (Zero Konami assets),個人学習および無料プレイ専用（コナミ公式素材不使用）
```

---

## 3. `.zip` 语言包制作与分发规范

无需让玩家解压文件！直接将打包好的 `.zip` 放入 `localization/` 或 `mods/<mod_id>/localization/` 即可**免解压直接加载并支持热重载**。

### 3.1 `.zip` 内部推荐结构（任选其一）

- **结构 A（多语种或标准子目录，推荐）**：
  ```text
  ja-JP-pack.zip
  ├── manifest.json          # 可选：{ "locale": "ja-JP", "format": "egopro_localization_pack" }
  ├── ja-JP/
  │   ├── ui.po
  │   └── story.json
  └── common.csv             # 可选多语种矩阵
  ```
- **结构 B（单语种直放根目录）**：
  ```text
  en-US-community.zip
  ├── manifest.json          # { "locale": "en-US" }
  └── ui.json                # 自动按 manifest.json 或 zip 文件名前缀识别为 en-US
  ```

### 3.2 一键生成 `.zip` 语言包

1. **在 EgoProMaker 工作台内**：打开中部「**数据库与规则 (RPGMaker)**」→「**本地化中心**」→ 点击「**打包当前语种为 `.zip`**」或「**打包全语种 `.zip`**」，立即在 `localization/` 中生成规范 `.zip` 并触发热重载。
2. **通过 C# / GDScript 桥接调用**：
   - GDScript：`BackendBridge.export_localization_zip("ja-JP", "")`
   - C#：`ExternalLocalizationManager.ExportLocaleToZip(localizationRoot, "ja-JP", outputZipPath)`

---

## 4. 覆盖优先级、回退链与 EraScript 调用

### 4.1 确定性覆盖顺序（后者覆盖前者）

1. `localization/*.zip`（按文件名稳定排序）
2. `localization/**` 散文件（便于译者直接改散文件覆盖 `.zip` 实时预览）
3. `mods/<mod_id>/localization/*.zip`
4. `mods/<mod_id>/localization/**` 散文件（Mod 级翻译补丁最高优先）

### 4.2 查询回退链（永不显示空字符串）

查询 `tr(key, fallback)` 时按顺序查找：
1. 当前精确语种（如 `ja-JP`）
2. 同语言前缀（如 `ja`）
3. 通用回退 `en-US` → `zh-CN`
4. 脚本传入的 `fallback` 默认文本 → 最终回退 `key` 本身

### 4.3 在 EraScript（`.erk` / `.ers`）中使用

```ts
@EVENT("duel_start")
@KOJO on_duel_start
    // 自动读取 localization/ 散文件或 .zip 语言包，切换语言或热重载后立即生效
    player.normal: ${tr("duel.welcome", "外部项目脚本已载入！")} [${current_locale()}]
    @RETURN true
```

---

## 5. 实时热重载与调试工作流

- **自动热载**：保持 `热重载: ON`，在外部编辑器（VS Code / Poedit / ParaTranz 导出）修改保存 `localization/` 下任意 `.json` / `.po` / `.csv` / `.tsv` 或替换 `.zip` 文件后约 180ms 自动完成无锁热重载。
- **手动热载**：在决斗舞台或 EgoProMaker 中按 **`F5`** 立即全量刷新。
- **合规红线**：任何本地化包与 `.zip` 严禁包含科乐美（Konami）官方受版权保护的卡名文本、剧情或卡图；本工具仅供个人学习与免费游玩。
