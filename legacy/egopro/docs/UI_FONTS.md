# 界面字体与排版验证

备战页模式缩写采用 Titillium Web Bold，卡片按内容选择标题、分类、正文和数值字体。灯箱详情、输入法与系统正文保持设备字体。随本地构建提供的卡面包单独列在[来源与分发限制](CARD_SKIN_CREDITS.md)。

## 当前绑定与回退

| 位置 | 从哪里选字形 |
| --- | --- |
| 备战模式标记 | [DuelHubShowcase](../bridge/ui/lobby/DuelHubShowcase.cs) 以 [`.DisplayFace()`](../egogui/src/EgoGui.Core/EgoUi.cs) 标记 `1v1`、`BO3`、`2v2`、`AI`。[EgoGuiDisplayFont.Resolve](../bridge/ui/EgoGuiDisplayFont.cs) 只为整段都在可打印 ASCII 范围内的文字选择专用字体。含中文、日文、换行或其他符号时，整段使用宿主粗体。资源缺失也回退到宿主粗体。 |
| EgoGui 正文、粗体与原生输入 | [EgoGuiCanvasHost.EnsureFonts](../bridge/ui/EgoGuiCanvasHost.cs) 创建系统 400 / 700 两档。按平台可用性尝试微软雅黑、苹方、Noto、思源等。移动端额外探测 `/system/fonts/` 下的 CJK 文件，最后加入 `ThemeDB.FallbackFont`。宿主创建的 `LineEdit` 也使用正文字体。 |
| 可选正文覆盖 | 同一文件的 `TryLoadBundledCjkFont` 依次探测 `res://assets/fonts/egopro_cjk.ttf`、`egopro_cjk.otf`、`NotoSansSC-Regular.ttf`。仓库没有这些文件。直接放入一份会让常规和粗体指向同一资源，也不会自动改变 GDScript 控件。 |
| LP、卡片数值与编辑器 | [决斗 HUD](../bridge/ui/duel/DuelHudViews.cs) 的 LP 使用粗体。[卡牌放大页](../bridge/ui/components/CyberCardLightbox.cs) 和[程序绘制卡面](../bridge/ui/components/CyberProceduralCardRenderer.cs) 的卡片字段遵循下表，详情面板的部分数值仍使用 `.Monospace()`。宿主依次尝试 Cascadia Mono、JetBrains Mono、Consolas 等。保留[代码编辑器](../egogui/src/EgoGui.Widgets/CodeEditor/)的等宽字格。 |
| Godot 决斗表现 | [CardTextureCache.get_ui_font](../frontend/autoload/card_texture_cache.gd) 缓存常规与粗体系统字体，供 [3D 区域标签](../frontend/duel/components/duel_zone_grid.gd)、召唤演出等使用。[2D 棋盘](../frontend/duel/duel_board_2d.gd) 和[扇形手牌](../frontend/duel/hand_card_fan.gd) 在编辑器或缓存不可用时自行创建 `SystemFont`。 |
| Godot 剧场面板 | [地图](../frontend/rpg/world_map.gd)、[角色立绘选择器](../frontend/rpg/portrait_picker.gd)和[怪兽互动](../frontend/duel/duel_monster_panel.gd)在各自的主题中设置或继承 `default_font`。[通用面板](../frontend/rpg/stage_panel.gd)用 `FontVariation` 加粗。 |

[布局](../egogui/src/EgoGui.Core/EgoLayoutSolver.cs)把文字、粗细、宽度和 `EgoFontRole` 交给 [MeasureStyledText](../bridge/ui/EgoGuiCanvasHost.cs)，[绘制](../bridge/ui/EgoGuiLowLevelDrawer.cs)从命令读取相同角色。缓存按实际字体、字号、可用宽度和字符串分开，多行绘制还区分省略行数，避免标题测量、正文换行和切换字库时串用旧值。其他宿主可用[默认接口](../egogui/src/EgoGui.Core/EgoInput.cs)保留原来的粗体或常规字重。

## 卡片的文字层次

[合成卡面](../bridge/ui/components/CardSkinPreview.cs)、[程序化回退](../bridge/ui/components/CyberProceduralCardRenderer.cs)和[高清导出](../bridge/ui/components/CardExportTypography.cs)共用同一套[字形选择](../bridge/ui/components/CardSkinFonts.cs)。字库文件后缀均为 `.woff2`。

| 角色 | 区域与排版 | 字库 |
| --- | --- | --- |
| `Heading` | 卡名预留属性徽章，长名按实际宽高收缩 | 英文 `ygo-en-name`，简中 `ygo-sc`，繁中 `ygo-tc`，日文 `ygo-jp`，韩文 `ygo-kr-name` |
| `Subtitle` | 种族、类型独占一行，与正文分开 | 英文 `ygo-en-race`，中日韩用系统粗体 |
| `Body`、`Italic` | 效果常规字重，通常怪兽的英文说明用斜体，灵摆说明与怪兽效果分开 | `ygo-en`、`ygo-en-italic`，中日韩用系统正文 |
| `Numeric`、`Rating` | 底部数值区分别排攻守与 LINK | `ygo-atk-def`、`ygo-link` |
| `Serial` | 左下卡号，与效果框留间距 | `ygo-password` |

卡面预览按实际字形、可用宽度和行距测量正文。放大时先尝试完整显示，空间不足才逐档缩小，最低保留首选字号的 75%。原本小于等于 12 像素的缩略图正文不再缩小。仍放不下时只显示完整行，灯箱滚动区保留全文并响应字号设置。

字库按需读取，首次加载大字库时先用系统字体。图片解码完成后由主线程逐帧上传。合成导出等待标题字体准备完毕，按 720 × 1048 绘制。保存原图保留其原来样式。

### 卡面包切换

默认使用[本地清单](../assets/card_skins/index.json)。可把同结构目录放在项目的 `external_data/card_skin/` 或在启用的外部来源中指定。也可在启动前用 `EGOPRO_CARD_SKIN_DIR` 强制选择单一目录，设为 `builtin` 时强制使用随附包，设为 `off` 时禁用模板和专用卡面字体。指定目录优先，其次为启用的外部目录、当前项目的外部卡面包，最后使用内置包。外部包以第一套匹配项为准，缺图回退程序化绘制，避免跨版本混合。更换目录后重启验证。各层资源均按当前席位可见信息绘制。

更换字体或语言导致字形变化时，要重新测量、清理段落缓存、刷新已打开的面板和输入框。简体中文和日文可能共用同一个汉字码点，仅靠[补缺字体](https://docs.godotengine.org/en/stable/tutorials/ui/gui_using_fonts.html)可能命中另一种地区字形。

## 随包字体与许可

[字体文件](../assets/fonts/TitilliumWeb-Bold.ttf)是 Google Fonts 提供的 700 静态 TTF，设计方为 Accademia di Belle Arti di Urbino。上游固定版本包含[元数据](https://github.com/google/fonts/blob/9e135c84ab86370cbb9f06fe4c583b6df979798a/ofl/titilliumweb/METADATA.pb)、[原始字体](https://github.com/google/fonts/blob/9e135c84ab86370cbb9f06fe4c583b6df979798a/ofl/titilliumweb/TitilliumWeb-Bold.ttf)和[许可原文](https://github.com/google/fonts/blob/9e135c84ab86370cbb9f06fe4c583b6df979798a/ofl/titilliumweb/OFL.txt)。本地副本均按 SHA-256 核对。

| 文件 | 字节 | SHA-256 |
| --- | ---: | --- |
| `TitilliumWeb-Bold.ttf` | 59,884 | `e2e8e1812041e2c5868f1d03ac24994312052c5381cca2e80748f08cb7e13093` |
| [TitilliumWeb-OFL.txt](../notices/TitilliumWeb-OFL.txt) | 4,523 | `c0562e066174197902a4a10606673d189f067970ef89c6013943b9cf182aadbc` |

SIL OFL 1.1 允许嵌入游戏、修改和随软件再分发，包括商业软件。字体或其组件不得单独出售。分发字体时保留版权声明和完整许可证，字体仍按 OFL 授权，应用代码沿用自身许可。子集化、转格式或修改字形前，应核对该版本的保留字体名条款。不得以原作者名义宣传修改版。详见 [SIL 官方 FAQ](https://openfontlicense.org/ofl-faq/)。[发布流程](../.github/workflows/release.yml)将 `notices/` 复制到桌面包，Android 版另附 `notices.zip`。检查两者是否包含 `TitilliumWeb-OFL.txt`，自行分发 APK 时一并提供声明和许可。

[Phantom Camera 插件](../addons/phantom_camera/fonts/)还带有 Nunito Regular 和 Black 3.602，供插件主题和示例使用。两份文件都标注 The Nunito Project Authors 和 [SIL OFL 1.1](https://raw.githubusercontent.com/googlefonts/nunito/main/OFL.txt)。声明与许可见 [Nunito-OFL.txt](../notices/Nunito-OFL.txt)。游戏正文没有绑定该字体。

## 备选字体

若需要跨设备统一正文，建议先比较下列官方原版。优先为当前语言选择主字体，再按缺字补齐另一种语言。英文界面也可能包含中文角色名和日文卡组名。

| 场景 | 建议与来源 | 本次测试的原始文件大小 |
| --- | --- | ---: |
| 简体中文、混排英文 | [Noto Sans SC](https://github.com/google/fonts/tree/main/ofl/notosanssc)，[OFL](https://raw.githubusercontent.com/google/fonts/main/ofl/notosanssc/OFL.txt)。完整覆盖下述样本中的汉字，已带拉丁字母 | 17,772,300 字节 |
| 日文 | [Noto Sans JP](https://github.com/google/fonts/tree/main/ofl/notosansjp)，[OFL](https://raw.githubusercontent.com/google/fonts/main/ofl/notosansjp/OFL.txt)。日文优先 JP，缺字回退到 SC。中文优先 SC | 9,589,900 字节 |
| 独立英文正文 | [Noto Sans](https://github.com/google/fonts/tree/main/ofl/notosans)，[OFL](https://raw.githubusercontent.com/google/fonts/main/ofl/notosans/OFL.txt)。仅在确需独立西文排版时增加 | 2,049,096 字节 |

以上 SC 和 JP 可变字体以原始文件直接加载时，Godot 返回默认字重 100。需要通过 [FontVariation.variation_opentype](https://docs.godotengine.org/en/stable/classes/class_fontvariation.html) 指定 `wght`，正文可先试 400，标题试 700。不要仅凭文件名推断字重。上述两份 OFL 均声明保留名 `Source`。

### 本机参考目录

本次在 `.external/` 的 8 个原始参考目录中找到 103 个字体文件，按路径计数，包含重复字体。参考工程、测试副本和候选目录不进入运行时查找路径。

- `EraScript/konado` 有 Noto Sans SC、资源圆体及配套许可。`EraScript/WebGAL` 的 `LICENSE-ResourceHanRounded` 区分代码 MIT 与字体 OFL。`liliths-throne-public` 的 Carlito 附 OFL，DejaVu Sans 附独立许可。
- `BDCC` 有 Titillium 和 Source Code Pro，`Slay the Spire 2` 有 Noto CJK 和思源宋体，`YGOProSharp` 中有思源黑体。若后续采用，直接取[思源黑体](https://github.com/adobe-fonts/source-han-sans)、[Source Code Pro](https://github.com/adobe-fonts/source-code-pro)或 [Noto CJK](https://github.com/notofonts/noto-cjk) 正式发行文件及对应版权说明。当前 Titillium Web 取自 Google Fonts。
- `gEmuera`、`YGOProUnity_V2`、`YGOPro3` 和 `YGOProSharp` 的系统字体副本、`AtkDef.ttf`、`FOT-*`、`RenderFont*`、`ygo-*.woff2` 等未确认随本项目分发的授权，均不选用。按名称调用设备已有系统字体与复制字库文件分发需要分别判断。

## 排版实测与回归

在 Windows 的隔离 Godot 4.7.2 .NET 项目中，以默认导入参数读取同一份 Titillium Web Bold，关闭系统补字。按 [Font.get_string_size 和 get_height](https://docs.godotengine.org/en/stable/classes/class_font.html) 测量单行，单位为逻辑像素，表中不含内边距。字号是经过缩放后传给字体的值。

| 实际字号 | 行高 | 1v1 | BO3 | 2v2 | AI | 8000 | 16000 |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 16 | 26 | 26 | 30 | 26 | 15 | 36 | 45 |
| 21 | 33 | 34 | 38 | 34 | 19 | 47 | 59 |
| 22 | 34 | 36 | 40 | 36 | 20 | 49 | 62 |
| 24 | 38 | 39 | 44 | 39 | 21 | 54 | 67 |
| 26 | 41 | 42 | 47 | 42 | 23 | 58 | 73 |
| 30 | 46 | 49 | 55 | 49 | 27 | 67 | 84 |
| 32 | 50 | 52 | 58 | 52 | 28 | 72 | 90 |
| 34 | 53 | 55 | 62 | 55 | 30 | 76 | 95 |
| 37 | 57 | 60 | 67 | 60 | 33 | 83 | 104 |

- 以 `BO3` 校验最大宽度。常规横屏展示区和模式页签的基础字号分别为 30、22 px，`ResolveScaledFontPx` 在桌面默认倍率下算出 34、26 px。倍率达到 150% 时，备战页先将基础字号降到 21、16 px，200% 下实际为 37、32 px。此时 `BO3` 需要 67 × 57 和 58 × 50 px，容器还需预留边距。窄页签只显示代码时使用 16 px 基础字号。
- 24 px 时，`0000`、`1111`、`8888`、`9999` 均宽 54 px。相同字号下本机 Microsoft YaHei Bold 的四位数字宽 59 px、行高 33 px。换用 Titillium 后要额外考虑行高。若未来扩展到数值标签，先测 `ATK 2500` 和 `DEF 2100` 的 99 / 100 px 宽度。它缺少汉字、星形图标 `★` 和方向箭头 `→`。
- 对 `data/text/**/*.erc` 单行 `set_text` 原文去重，本次取得 1,579 个字符，其中 1,372 个位于 U+4E00 至 U+9FFF。以 `FontFile.has_char` 单独测量，SC 覆盖这些汉字，JP 缺 370 个。三款 Noto 正文字体合计仍缺 51 个符号和表情，如 `↩`、`⚙`、`🔒`。关键操作应配文字和[项目图标](../assets/icons/lucide/)，避免只靠表情。样本不涵盖所有语言包、Mod、外部卡名和输入法组合文本。
- 按[隔离回归指南](TESTING.md)分别检查 1280 × 720、2560 × 1080、1080 × 2340 与有安全区的小屏。切换中、英、日、深浅主题和 200% 字号，逐个选中四种备战模式，核对底线、裁切和相邻按钮。再检查中文输入法候选与光标、长卡组名、日文标点换行和带符号的卡片详情。尺寸探针不能替代手机实机验证。
