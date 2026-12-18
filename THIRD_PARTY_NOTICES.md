# EgoPro 授权范围与第三方声明

EgoPro 自有源码及随附说明采用 [AGPL-3.0-or-later](LICENSE)。[COPYING](COPYING) 是许可证全文。本项目与 [EDOPro](https://github.com/edo9300/edopro/blob/master/LICENSE) 采用相同的主许可证。两者各有作者、依赖和素材，EDOPro 客户端的图标和其他资源不在本授权范围内。

本项目由社区独立开发，与原作作者、集英社、KONAMI、Project Ignis 和其他上游维护者无官方关联。商标和原作权利归各自权利人。项目使用者需自行确认外部项目、Mod、卡库、卡片脚本、图片、字体、音频和其他资源的使用及分发许可。

## 新版与归档的范围

当前 [Godot 应用](apps/game/) 使用随包字体及系统回退、Godot .NET、EraScript、YGOProSharp 与原生 OCGCore，复用了仓库中带有 [Lucide 声明](notices/Lucide.txt)的图标和项目既有美术。下列清单也保留[归档工程](legacy/egopro/)所用组件的出处。新版使用传统 OCGCore。EDO、KCG、EgoOCG、Spine、旧插件和本地卡面包仅保留历史出处。各平台发行范围以随包文件为准。

3D 牌桌使用 [Phantom Camera](https://github.com/ramokz/phantom-camera) 0.12 的 GDScript 运行时及节点图标，版权归 Marcus Skov 等贡献者，按 [MIT 许可](notices/PhantomCamera.txt)分发。宿主已移除编辑器取景器的加载逻辑。未引入编辑器面板、更新器、示例工程、字体和 C# 封装。

## 音效与决斗配乐

[《子午线》](apps/game/features/duel/music/meridian.ogg)由 EgoPro 原创作曲、编曲与混音，成曲采用 AGPL-3.0-or-later。管弦乐器、钢琴、竖琴和打击乐使用 Versilian Studios 的 [VSCO 2 Community Edition](https://versilian-studios.com/vsco-community/)（[采样库版本](https://github.com/sgossner/VSCO-2-CE/tree/440300901dfe9275fd84e0b7763af1f8443ae62e)，CC0 1.0）。仅随游戏提供合成后的乐曲，不包含采样库或其他游戏录音。

[短音效](apps/game/audio/clips/)由项目使用 [Live Coding Music MCP](https://github.com/williamzujkowski/live-coding-music-mcp) 4.1.1 在 [Strudel](https://strudel.cc/) 编写合成声部，再与同一 VSCO 2 CE 乐器库混音。随包成品采用 AGPL-3.0-or-later。游戏无需联网，不分发制作工具或第三方游戏音效。

## 新版卡面与字体

大厅底栏使用本项目原创的[六枚单色导航图标](content/projects/starcity/art/icons/horizon.svg)。旧版[彩色插画](content/projects/starcity/art/icons/harbor_dock.png)由本项目用 OpenAI 图像生成工具创作，保留源图，构建时排除。备战的[对阵标记](content/projects/starcity/art/icons/faceoff.svg)、席签、光纹、开关、返回和前进箭头为项目原创 SVG，背景沿用项目已有的[学院场景](content/projects/starcity/art/scenes/academy.jpg)。其他导航与剧情的线性功能图标沿用随包 Lucide 素材。

201 住宅使用本项目通过 OpenAI 图像生成工具创作的[走廊与卧室 1–2](content/projects/starcity/art/scenes/flat_east.webp)、[卧室 3–6](content/projects/starcity/art/scenes/flat_west.webp)和[公共房间](content/projects/starcity/art/scenes/flat_common.webp)三张 WebP 图集。[住宅摆件](content/projects/starcity/art/scenes/room_shelf.webp)是本项目用 OpenAI 图像生成工具创作的透明图集。住宅 [room_ 系列图标](content/projects/starcity/art/icons/)为本项目原创 SVG。

街区的[旧港](content/projects/starcity/art/scenes/old_pier.webp)和[星光卡牌咖啡馆](content/projects/starcity/art/scenes/star_cafe.webp)是本项目用 OpenAI 图像生成工具创作的场景。[码头图标](content/projects/starcity/art/icons/pier.svg)是本项目原创 SVG。

星辉城原创卡按各卡的 `set_credit` 显示署名，`SC` 收录编号由本项目编排。卡背 `astral_frame.png` 为本项目生成的美术。[潮汐星盘卡套](content/projects/starcity/art/scenes/tide_sleeve.png)、[工坊桌布](content/projects/starcity/art/scenes/tide_table.png)、[潮汐牌桌](content/projects/starcity/art/scenes/tide_shrine.png)、[场区石板](content/projects/starcity/art/scenes/tide_slate.png)和[旋涡](content/projects/starcity/art/scenes/tide_well.png)为本项目用 OpenAI 图像生成工具创作的图片。[属性章](modules/egogui/godot/cards/icons/orb.png)和[星章](modules/egogui/godot/cards/icons/star.png)为本项目用 OpenAI 图像生成工具创作的透明灰度底图。字形和数字由随包字体实时绘制。卡面排版与闪箔由项目自行绘制，未引入外部卡框、游戏标志或外站着色器源码。底印不替代随包许可文件。

| 用途 | 随包字体与来源 | 随附声明 |
|---|---|---|
| 人物纪念卡标题 | [Noto Serif SC](https://github.com/google/fonts/tree/main/ofl/notoserifsc) | [SIL OFL 1.1](notices/notoserifsc-OFL.txt) |
| 人物纪念卡题词 | [霞鹜文楷 GB 屏幕阅读版 v1.530](https://github.com/lxgw/LxgwWenKai-Screen/releases/tag/v1.530) | [SIL OFL 1.1](notices/lxgwwenkaiscreen-OFL.txt) |
| 对战卡名、印刷数值、卡文、界面和缺字回退 | [Noto Sans SC](https://github.com/google/fonts/tree/main/ofl/notosanssc) | [SIL OFL 1.1](notices/notosanssc-OFL.txt) |
| 牌桌 LP、阶段和场上即时数值 | [Barlow Semi Condensed Bold](https://github.com/google/fonts/tree/main/ofl/barlowsemicondensed) | [SIL OFL 1.1](notices/barlowsemicondensed-OFL.txt) |

## 决斗核心及语言运行时

| 组件 | 用途 | 随附声明 |
|---|---|---|
| [YGOProSharp](https://github.com/ZerxZ/YGOProSharp) | 托管接口、服务器、协议、WindBot 和 AgentBridge | [AGPL-3.0-or-later 及上游清单](notices/YGOProSharp.txt) |
| [IceYGO/windbot](https://github.com/IceYGO/windbot/blob/6704e85425f7a6fad74635ec4f12ad9c3473b9a3/LICENSE) 与 [IceYGO/ygosharp](https://github.com/IceYGO/ygosharp/blob/65533cacf8b8a6b21496968a24d8b213eba52d32/LICENSE) | WindBot 及原始服务端参考 | [MIT，IceYGO](notices/IceYGO.txt) |
| [Fluorohydride/ygopro-core](https://github.com/Fluorohydride/ygopro-core) | 传统原生核心 `ocgcore` | [MIT](notices/OCG-Classic.txt) |
| Android NDK 27.2.12479018 | Android 版 `libocgcore.so` 静态链接的 libc++ 和 libc++abi | [NDK 的 NOTICE.toolchain 对应原文，含 LLVM 例外条款](notices/Android-libcxx.txt) |
| [Lua 5.4.8](https://www.lua.org/ftp/lua-5.4.8.tar.gz) | 传统原生核心静态链接的 Lua | [MIT，Lua.org、PUC-Rio](notices/Lua-5.4.8.txt) |
| [EraScript](https://github.com/ZerxZ/EraScript) | 数据、脚本、对话和本地化 | [MIT](notices/EraScript.txt) |
| [Pidgin 3.5.1](https://github.com/benjamin-hodgson/Pidgin/blob/fac0f6f59d9c1197a56b412091992472c99b6b4c/LICENSE) | EraScript 解析器 | [MIT，Benjamin Hodgson](notices/Pidgin.txt) |
| [Lua-CSharp 0.5.8](https://github.com/nuskey8/Lua-CSharp/blob/c735770a21407226cfd1204bbe11a25de27cddf9/LICENSE) | EraScript.Runtime 的 LuaCSharp 与 LuaCSharp.Annotations | [MIT，Yusuke Nakada](notices/Lua-CSharp.txt) |
| [SevenZip 19.0.0](https://www.nuget.org/packages/SevenZip/19.0.0) | YGOProSharp.Server 的录像压缩 | [LZMA SDK](https://www.7-zip.org/sdk.html) 原始代码由 Igor Pavlov 置于公有领域 |
| [edo9300/ygopro-core](https://github.com/edo9300/ygopro-core/blob/master/LICENSE) | EDO OCG，`ocgcore_edo` | [AGPL-3.0-or-later，含原始引擎和 Lua 声明](notices/OCG-EDO-KCG.txt) |
| [knight00/ocgcore-KCG](https://github.com/knight00/ocgcore-KCG/blob/master/LICENSE) | KCG OCG，`ocgcore_kcg` | [AGPL-3.0-or-later，含原始引擎和 Lua 声明](notices/OCG-EDO-KCG.txt) |

本次核对的 EDO 与 KCG 的 LICENSE 内容相同，合并附一份原文。升级任一核心都要重新核对。传统核心所用的 Lua 许可取自 5.4.8 源码的 `src/lua.h`。

YGOProSharp 的 [WindBot 说明](https://github.com/ZerxZ/YGOProSharp/blob/b8d136f1a72f761cdfe5d8b9e79dcab3c77ad5eb/YGOProSharp.WindBot/README.md)列明其改编来源包括 [MDPro3](https://code.moenext.com/sherry_chaos/MDPro3)。IceYGO 原始代码附 MIT 声明。另按 [MDPro3 源码镜像](https://github.com/SethPDA/MDPro3/blob/1d106cc4919f6996209215441035781f6f85203b/LICENSE)补附 [GPL 第 3 版](notices/MDPro3-GPL-3.0.txt)。未打包 MDPro3 客户端、卡库、卡片脚本和美术。[SevenZip 包装项目](https://github.com/chrishaly/SevenZip)的 NuGet 元数据指向原始 LZMA SDK，未另列包装项目修改的授权条款。

## Windows 和 Android 的托管依赖

| 组件 | 用途 | 随附声明 |
|---|---|---|
| [.NET 10.0.7](https://github.com/dotnet/dotnet/tree/b16286c2284fecf303dbc12a0bb152476d662e44/src/runtime) | `win-x64` 与 `android-arm64` 运行时 | [MIT](notices/DotNet-MIT.txt) · [运行时第三方声明](notices/DotNet-10.0.7-Third-Party.txt) |
| [Microsoft.Data.Sqlite 和 Microsoft.Data.Sqlite.Core 11.0.0](https://github.com/dotnet/dotnet/blob/297acf930fb0f5c07fd4e51d78e521b4ad2e5d1f/src/efcore/LICENSE.txt) | 托管 SQLite 接口 | [MIT](notices/DotNet-MIT.txt) |
| [Microsoft.Extensions 与 System.Diagnostics 11.0.0](https://github.com/dotnet/dotnet/blob/297acf930fb0f5c07fd4e51d78e521b4ad2e5d1f/src/runtime/LICENSE.TXT) | DependencyInjection.Abstractions、Logging.Abstractions、DiagnosticSource | [MIT](notices/DotNet-MIT.txt) · [依赖包第三方声明](notices/DotNet-Packages-11.0.0-Third-Party.txt) |
| [SQLitePCLRaw 3.0.5](https://github.com/ericsink/SQLitePCL.raw/tree/ed046114d5a30534e13294d94d78eb73de896ad4) | core、provider.e_sqlite3、bundle_e_sqlite3 和 [config.e_sqlite3](https://github.com/ericsink/SQLitePCL.raw/tree/96043b8cff323f21919df86a431c136655d81b4a) | [Apache-2.0](notices/SQLitePCLRaw-Apache-2.0.txt) · [NOTICE](notices/SQLitePCLRaw-NOTICE.txt)，Copyright 2014–2026 SourceGear, LLC |
| [SQLite 3.53.4](https://sqlite.org/copyright.html) | `e_sqlite3.dll` 或 `libe_sqlite3.so` | [SQLite 包内公有领域声明](notices/SQLite.txt) |

Microsoft.NETCore.App.Runtime 的 Windows、Android 和 Android Mono 运行时包在 10.0.7 版的许可与第三方声明仅换行不同，各保留一份。11.0.0 版微软依赖包使用相同的 MIT 正文，另附该版本的第三方声明。升级运行时或依赖时按实际发布清单重新核对。

## 独立实验与插画

- [Arch 3.2.0](https://www.nuget.org/packages/Arch/3.2.0) 采用 Apache-2.0，仅供 [EgoPro.WorldLab](labs/arch/) 对照测试。正式游戏没有引用该工程。分发实验二进制时须另核对包内许可及其传递依赖。
- [星摆灵狐](content/projects/starcity/art/cards/90000216.png)和[双轨巡隼](content/projects/starcity/art/cards/90000217.png)为本项目用 OpenAI 图像生成工具创作的卡图。卡框、箭头与刻度由 EgoGui 自绘，未分发外部卡框贴图。
- [星讯插画来源](legacy/egopro/docs/CITY_LINK.md)和[原创卡图](legacy/egopro/docs/CARD_AUTHORING.md)分别记录在对应功能说明中。插画、项目原型和用户挂载的外部资源单独核对授权。实机走查截图只保存在本地。

## 渲染、插件及工具

- [Godot Engine](https://godotengine.org/license/) 使用 [MIT 许可](notices/Godot.txt)。随附的[引擎第三方声明](notices/Godot-Third-Party.txt)取自官方 Godot 4.7.2 .NET 编辑器的内置清单。更新版本或使用自定义导出模板时，需按实际构建重新核对。
- [Lucide](notices/Lucide.txt) 含 ISC 及 Feather 来源说明。[At-Icons](notices/At-Icons.txt)、[Phantom Camera](notices/PhantomCamera.txt)、[gdUnit4](notices/gdUnit4.txt) 保留各自的声明。测试工具不一定进入运行包。
- EgoGui 的 Spine 适配器引用两个版本的 Spine C# Runtime。本次核对的两份 [Spine Runtimes License Agreement](notices/Spine-Runtimes.txt) 一致。其条款单独适用。发布包含该运行时的组合产物之前，需核对授权资格与分发条件，不能仅凭 EgoPro 的许可证推定可以分发。

## 归档版字体与本地卡面资源

- 备战标题使用 Accademia di Belle Arti di Urbino 和视觉设计硕士课程学生设计的 [Titillium Web Bold](https://github.com/google/fonts/tree/main/ofl/titilliumweb)，随附 [OFL 1.1 原文](notices/TitilliumWeb-OFL.txt)。
- Phantom Camera 插件附带 The Nunito Project Authors 的 [Nunito](https://github.com/googlefonts/nunito) Regular 与 Black，随附 [OFL 1.1 原文](notices/Nunito-OFL.txt)。
- 本地卡面包来自用户提供的 DataEditorY Extra 兼容目录。包含 179 张 PNG、16 张 SVG、19 个 WOFF2 和 1 个字体清单。程序作者和素材作者需分别署名，参见[逐项出处与条款](legacy/egopro/docs/CARD_SKIN_CREDITS.md)。其中 58 张附加图层来源尚未核实。简中字体含单机及转赠限制，不能由程序许可证推定资源获准再分发。对外发布前应获得相应授权或移除、替换受限项并更新清单。

## 发布前核对

按实际构建记录 EgoPro、EraScript、YGOProSharp 和各原生核心的源码版本、补丁及构建脚本。发布二进制时按 [AGPL 第 6 节](https://github.com/edo9300/edopro/blob/master/COPYING) 提供该版本的对应源码。仅指向会移动的默认分支无法标明实际构建版本。修改后的程序允许用户通过网络远程交互时，按第 13 节向这些用户显著提供免费获取对应源码的途径。

Windows 和 Android 发行包均须随附 LICENSE、COPYING、本文件及 notices/。请分别检查 Godot 资源包、托管发布目录和 APK 内的文件清单。发行包排除上游附带的 Decks、Dialogs、非目标平台的原生库、玩家挂载内容、个人存档、测试文件和本机参考资料。发布前逐项核实代码与素材的分发许可，补齐对应源码及构建说明。
