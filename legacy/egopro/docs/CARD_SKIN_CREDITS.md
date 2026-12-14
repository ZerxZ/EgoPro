# 卡面资源来源与署名

**本地构建包含用户提供的 215 个卡面资源文件。当前未对外发布，以下记录不构成使用或再分发许可。** 其中 `ygo-sc.woff2` 的内嵌条款明确限制安装和转交。不能仅凭可下载、程序开源或已列出署名，就将资源包公开发布。

## 来源与核对范围

- 提供目录为 `DataEditorY-Extra-windows-portable (1)/resources/yugioh-card/yugioh/`。本地 [卡面资源目录](../assets/card_skins/dataeditory/yugioh/) 保留相对路径。核对时 215 个文件共 106,460,515 字节，逐文件 SHA-256 与提供目录一致。这里统计的是资源源文件，不计 Godot 导入产物。
- 提供目录旁的 Windows 可执行文件版本信息为 `DataEditorY Extra` 3.6.1，`CompanyName` 为 `kkr223`。可查 [DataEditorY v3.6.1 发布页](https://github.com/kkr223/DataEditorY/releases/tag/v3.6.1)、[该版本的 package.json](https://github.com/kkr223/DataEditorY/blob/v3.6.1/package.json) 和[资源目录映射](https://github.com/kkr223/DataEditorY/blob/v3.6.1/src-tauri/tauri.conf.json)。这里确认了程序署名和版本，未对整个便携包做发行签名验证。
- 与 [DataEditorY v3.6.1 的资源目录](https://github.com/kkr223/DataEditorY/tree/v3.6.1/static/resources/yugioh-card/yugioh)比对，19 份 WOFF2 和 121 张 PNG 的原始字节匹配。将 CRLF 统一为 LF 后，16 张 SVG 和 1 份 JSON 也匹配。另有 58 张 PNG 未出现在该版的对应目录中，不能归到该项目名下。
- [DataEditorY 的说明](https://github.com/kkr223/DataEditorY/blob/v3.6.1/README.md)将卡图编辑列为 Extra 功能。该版本依赖的 [yugioh-card-ts 包](https://github.com/kkr223/yugioh-card/blob/package-v2.1.0/package.json)标注作者 `kooriookami`，[kkr223 的仓库](https://github.com/kkr223/yugioh-card)由 [kooriookami/yugioh-card](https://github.com/kooriookami/yugioh-card) 派生。两份程序包清单中的 `MIT` 字段不能证明下列每项素材的权利归属或嵌入许可。

## 字体

[本地字体清单](../assets/card_skins/dataeditory/yugioh/font/font-list.json)与[上游清单](https://github.com/kkr223/DataEditorY/blob/v3.6.1/static/resources/yugioh-card/yugioh/font/font-list.json)均列出 19 个名称。表中省略 `.woff2` 后缀。按 SHA-256 去重后有 17 份内容，两对重复文件分别列在同一行。

依据 [OpenType 名称表定义](https://learn.microsoft.com/en-us/typography/opentype/spec/name)检查内嵌 `name` 表的版权、字族、全名、商标、厂商、设计者、许可说明和许可链接。表中人名、公司名及字族均为**文件内记载**。部分文件包含重命名、编辑工具记录或占位字段，不能据此确认原版、衍生版本或完整授权链。仅出现厂商网址或内部编号时不推断其条款。

| 文件名 | 内嵌名称或署名 | 许可线索与限制 |
| --- | --- | --- |
| `custom1` | `ygo-custom1`、`YGO-DIY-GB` | 未见有效版权或许可说明 |
| `custom2` | 文鼎中粗隶简繁，Arphic Technology Co., Ltd.，1994–2021，Arphic Font Design Team | 仅有权属表述，未见转授权范围 |
| `ygo-sc` | 华康楷体A Std W5，DynaComware Taiwan Inc.，2016 | **内嵌条款仅允许单机安装，禁止出售或转赠他人** |
| `ygo-jp` | DF 隷書体 3，DynaLab Inc.，1997 | 有版权与商标字段，未见许可说明 |
| `ygo-tc` | Dr. Hann-Tzong Wang，2002–2004，商标字段为 HanWangLiSuMedium，描述提及 CLE Project | 许可字段提到 GPL 第 2 版或以后版本。仍需核对转换来源、对应源文件和履约条件，不能扩展到整包 |
| `ygo-kr`、`ygo-kr-race` | 산돌북 L、산돌북B，SandollTypeBank，1998 | 未见许可说明 |
| `ygo-kr-name` | a예서체，AsiaSoft Inc.，1992–2012 | 字体内提示向厂商查询许可 |
| `ygo-en`、`Yu-Gi-Oh! Matrix Book` | MatrixBook，Emigre Graphics，1988，设计者 Zuzana Licko | 两文件相同。许可字段指向 Emigre 的 EUL 页面，没有列出授权范围 |
| `ygo-en-name`、`ygo-atk-def` | Emigre Graphics，1991 | 两份不同字体，未见许可说明，不据此推断原字族 |
| `ygo-en-italic`、`ygo-password` | Adobe Systems Incorporated，1987、1990、1992，字段另提及 International Typeface Corporation 的 ITC Stone 商标 | 两份不同字体，未见许可说明 |
| `ygo-en-race`、`Stone Serif Sem SC ITC TT` | Stone Serif Sem SC ITC TT Semi，International Typeface Corporation，1997 | 两文件相同，未见许可说明 |
| `ygo-astral` | Umihotaru，商标字段为 NKF19 Astral | 字形题材说明未给出许可范围 |
| `ygo-tip` | FOT-ロダン Pro M，Fontworks Japan, Inc.，2002 | 仅见许可标识和厂商网址 |
| `ygo-link` | GSan Serif / G2サンセリフ，TypeBank Co., Ltd.，2010，设计者 Motoaki Okuizumi | 仅见许可标识和厂商网址 |

## 图片与图层

以下路径相对于 [image/](../assets/card_skins/dataeditory/yugioh/image/)。表中“匹配”只表示与上一节所述源仓库的文件内容一致。图片元数据中的制作软件、工具版本和图层名均不足以确认创作者。

| 来源 | 目录与文件数 | 内容 |
| --- | --- | --- |
| 匹配 | `card/` 16、`card-border/` 4、`art-border/` 4、`effect-border/` 3、`pendulum-frame/` 8 | 35 张 PNG，卡底、边框、插画框、效果栏与灵摆组件 |
| 匹配 | `attribute/` 46、`icon/` 6、`level/` 3、`linkmarker/` 16 | 71 张 PNG，属性、类别、等级和方向标记 |
| 匹配 | `fp-mark/` 4、`rare-effect/` 7、`watermark/` 2、`other/` 2 | 15 张 PNG，印记、特效、水印、卡背和名称栏 |
| 匹配 | `copyright/` 12、`text/` 4 | 16 张 SVG，版权行及数值标签 |
| 额外收录，来源待核 | `frames/` 34 | 34 张 PNG，卡框与渐变变体 |
| 额外收录，来源待核 | `rd frame/frame/` 16、`rd frame/mask/` 8 | 24 张 PNG，卡框与蒙版 |

`copyright/` 中 6 个带 `en-2020` 的 SVG 可读到 Studio Dice、SHUEISHA、TV TOKYO 和 KONAMI 的 2020 年版权行。这是卡面显示内容，不能据此认定这些组织制作了每个图层、许可本项目使用或认可本项目。

对外发布前应按字体、卡框、图标、文字图层和其他图像分别核实来源、使用范围及再分发条件。缺少明确分发依据的文件，先取得许可或换用具备相应权利的素材。
