# EgoPro 授权范围与第三方声明

EgoPro 自有源码及随附说明采用 [AGPL-3.0-or-later](LICENSE)。[COPYING](COPYING) 是许可证全文。本项目与 [EDOPro](https://github.com/edo9300/edopro/blob/master/LICENSE) 采用相同的主许可证。两者各有作者、依赖和素材，EDOPro 客户端的图标和其他资源不在本授权范围内。

本项目由社区独立开发，与原作作者、集英社、KONAMI、Project Ignis 和其他上游维护者无官方关联。商标和原作权利归各自权利人。项目使用者需自行确认外部项目、Mod、卡库、卡片脚本、图片、字体、音频和其他资源的使用及分发许可。

## 新版与归档的范围

当前 [Godot 应用](apps/game/) 使用随包字体及系统回退、Godot .NET、EraScript、YGOProSharp 与原生 OCGCore，复用了仓库中带有 [Lucide 声明](notices/Lucide.txt)的图标和项目既有美术。下列清单也保留[归档工程](legacy/egopro/)所用组件的出处。EDO、KCG、EgoOCG、Spine、旧插件和本地卡面包均不能据此认定已接入新版。当前构建用于本机验证，未完成公开分发的素材审查。

## 新版卡面与字体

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
| [YGOProSharp](https://github.com/ZerxZ/YGOProSharp) | 托管接口、服务器、协议、WindBot、AgentBridge、EgoOCG | [AGPL-3.0-or-later 及上游清单](notices/YGOProSharp.txt) |
| [Fluorohydride/ygopro-core](https://github.com/Fluorohydride/ygopro-core) | 传统原生核心 `ocgcore` | [MIT](notices/OCG-Classic.txt) |
| [edo9300/ygopro-core](https://github.com/edo9300/ygopro-core/blob/master/LICENSE) | EDO OCG，`ocgcore_edo` | [AGPL-3.0-or-later，含原始引擎和 Lua 声明](notices/OCG-EDO-KCG.txt) |
| [knight00/ocgcore-KCG](https://github.com/knight00/ocgcore-KCG/blob/master/LICENSE) | KCG OCG，`ocgcore_kcg` | [AGPL-3.0-or-later，含原始引擎和 Lua 声明](notices/OCG-EDO-KCG.txt) |
| [EraScript](https://github.com/ZerxZ/EraScript) | 数据、脚本、对话和本地化 | [MIT](notices/EraScript.txt) |

本次核对的 EDO 与 KCG 的 LICENSE 内容相同，合并附一份原文。升级任一核心都要重新核对。实际包含的平台库以对应版本包为准。WindBot、Lua、脚本运行时及其他传递依赖见 YGOProSharp 上游声明和各包中的许可。

## 独立实验与插画

- [Arch 3.2.0](https://www.nuget.org/packages/Arch/3.2.0) 采用 Apache-2.0，仅供 [EgoPro.WorldLab](labs/arch/) 对照测试。正式游戏没有引用该工程。分发实验二进制时须另核对包内许可及其传递依赖。
- [星摆灵狐](content/projects/starcity/art/cards/90000216.png)和[双轨巡隼](content/projects/starcity/art/cards/90000217.png)为本项目用 OpenAI 图像生成工具创作的卡图。卡框、箭头与刻度由 EgoGui 自绘，未分发外部卡框贴图。
- [星讯插画来源](legacy/egopro/docs/CITY_LINK.md)和[原创卡图](legacy/egopro/docs/CARD_AUTHORING.md)分别记录在对应功能说明中。插画、项目原型和用户挂载的外部资源单独核对授权。实机走查截图只保存在本地。

## 渲染、插件及工具

- [Godot Engine](https://godotengine.org/license/) 使用 [MIT 许可](notices/Godot.txt)。随附的[引擎第三方声明](notices/Godot-Third-Party.txt)取自官方 Godot 4.7.2 .NET 编辑器的内置清单。更新版本或使用自定义导出模板时，需按实际构建重新核对。[.NET](https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT) 和 NuGet 包按实际发布的运行时及依赖分别处理。
- [Lucide](notices/Lucide.txt) 含 ISC 及 Feather 来源说明。[At-Icons](notices/At-Icons.txt)、[Phantom Camera](notices/PhantomCamera.txt)、[gdUnit4](notices/gdUnit4.txt) 保留各自的声明。测试工具不一定进入运行包。
- EgoGui 的 Spine 适配器引用两个版本的 Spine C# Runtime。本次核对的两份 [Spine Runtimes License Agreement](notices/Spine-Runtimes.txt) 一致。其条款单独适用。发布包含该运行时的组合产物之前，需核对授权资格与分发条件，不能仅凭 EgoPro 的许可证推定可以分发。

## 归档版字体与本地卡面资源

- 备战标题使用 Accademia di Belle Arti di Urbino 和视觉设计硕士课程学生设计的 [Titillium Web Bold](https://github.com/google/fonts/tree/main/ofl/titilliumweb)，随附 [OFL 1.1 原文](notices/TitilliumWeb-OFL.txt)。
- Phantom Camera 插件附带 The Nunito Project Authors 的 [Nunito](https://github.com/googlefonts/nunito) Regular 与 Black，随附 [OFL 1.1 原文](notices/Nunito-OFL.txt)。
- 本地卡面包来自用户提供的 DataEditorY Extra 兼容目录。包含 179 张 PNG、16 张 SVG、19 个 WOFF2 和 1 个字体清单。程序作者和素材作者需分别署名，参见[逐项出处与条款](legacy/egopro/docs/CARD_SKIN_CREDITS.md)。其中 58 张附加图层来源尚未核实。简中字体含单机及转赠限制，不能由程序许可证推定资源获准再分发。对外发布前应获得相应授权或移除、替换受限项并更新清单。

## 发布前核对

按实际构建记录 EgoPro、EraScript、YGOProSharp 和各原生核心的源码版本、补丁及构建脚本。发布二进制时按 [AGPL 第 6 节](https://github.com/edo9300/edopro/blob/master/COPYING) 提供该版本的对应源码。仅指向会移动的默认分支无法标明实际构建版本。修改后的程序允许用户通过网络远程交互时，按第 13 节向这些用户显著提供免费获取对应源码的途径。

此清单用于定位声明，不能代替逐包核对。随包保留 LICENSE、COPYING、本文件及 notices/。若引入其他组件，补齐其声明、源码和资源授权记录后再发布。
