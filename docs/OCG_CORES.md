# 决斗核心的选择与验证

在备战页点核心名，或进入「设置 → 决斗规则 → 下局规则核心」。设置会保存。已开局的房间继续使用原核心，换副、切换视角或重载主题也不会改变本局规则。设置页说明会同时标出正在使用的核心。要比较结果，请退回备战页，用同一卡组重新开局。

| 界面名称 | 配置 ID | 用途 |
|---|---|---|
| 原生 OCGCore | `native` | 默认选项，沿用传统房间协议 |
| EDO OCG | `edo` | 使用 YGOProSharp 的 Edo 原生会话，搭配适用的 EDO 卡片脚本 |
| KCG OCG | `kcg` | 使用 Kcg 原生会话，支持从当前卡库读取卡片归属掩码 `Ot` |
| EgoOCG · 实验 | `ego_ocg` | 开发者模式下的纯 C# 规则实验 |

未识别的设置、普通模式下的实验核心会回到默认选项。明确选择的 EDO 或 KCG 缺少运行库时会报错。此时先检查文件，或主动改回原生 OCGCore。

## 准备库和内容

按[快速开始](../README.md#第一次运行)准备同级 YGOProSharp 工程。三个库的基名依次是 `ocgcore`、`ocgcore_edo` 和 `ocgcore_kcg`。Windows 使用 `名称.dll`，Linux 和 Android 使用 `lib名称.so`，macOS 使用 `lib名称.dylib`。托管接口、原生库、CPU 架构都要匹配。桌面版先检查程序目录和 `runtimes/<rid>/native/`，macOS 再看应用包 Frameworks，Android 检查 APK 内对应 ABI。详见[库解析](../backend/EgoPro.Backend/OcgNativeResolver.cs)和[打包步骤](CI_AND_RELEASE_GUIDE.md)。

先用项目示例牌组确认可以抽牌、操作及结算，再挂载自己的卡库、卡片脚本、禁限表和图片。换核不会自动下载或更换这些文件。能搜到卡片只表示卡库可用。若效果无法发动，请检查同一来源的脚本和公共依赖是否齐全，并检查启动日志中的 Lua 报错。不要将同名的不同版本公共脚本混在一个挂载目录里。

## 一局如何运行

1. [备战请求](../backend/EgoPro.Backend/Duel/DuelBackendService.StartPlan.cs)固定规则、席位、洗牌选项和卡库。当前本地房间使用大师规则 5。单打、双打、AI 观战、单人试手和单打比赛共用房间入口。人机对战的对手与搭档由 WindBot 控制，试手使用被动陪练。[入座流程](../backend/EgoPro.Backend/Duel/LocalDuelSeats.cs)等待服务器确认前一个席位，再连接下一位。观众最后进入。
2. [核心工厂](../backend/EgoPro.Backend/Duel/DuelBackendService.Engines.cs)选择运行时。EDO 和 KCG 每局创建独立的[原生会话](../backend/EgoPro.Backend/Duel/Modern/ModernSession.cs)，按脚本提供器中的可用内容预载 `constant.lua`、`utility.lua` 和 `procedure.lua`。房间继续使用 YGOProSharp 的服务器及客户端协议。
3. [询问](../backend/EgoPro.Backend/Duel/Modern/Prompts/)保留原始候选顺序和必选数量。客户端及 WindBot 作答后，按本次询问还原核心所需的索引和掩码。重试保留上一次询问的上下文。
4. [事件](../backend/EgoPro.Backend/Duel/Modern/Events/)按核心帧长拆包。批量移除与墓地交换会转换成有序移动。提示按执子席、同队或其他席位分发。卡片换位时隐藏里侧卡号。[查询](../backend/EgoPro.Backend/Duel/Modern/Queries/)转换单卡、区域和场面数据，再由服务器区分决斗者、搭档、对手和观众的可见内容。

## 已知边界

- 适配目标是本地 WindBot 房间。它不提供连接其他客户端公网服务器的协议，也不承诺跨核心回放一致。
- 旧协议中卡片序号、候选数等字段只有 8 位。超出宽度的字段会被拒绝，避免索引回绕选中另一张卡。旧客户端仍受回复长度和宣言选项限制。查询的种族掩码保留低 32 位，旧卡库读取器也无法完整保留特殊等级。卡片效果描述下标超过 15 时没有对应的传统描述键。
- KCG 的卡片数据与换图消息会触发位置刷新。独立的临时图片编号无法通过传统卡号显示。KCG 特有的 `Duel.GetRandomGroup` 保持空随机池，现有上游在候选不足时可能无法结束取样。普通查牌和牌组洗牌不依赖此接口。
- 规则脚本的兼容性取决于匹配的核心和脚本版本。预组回归只能覆盖部分卡片效果，不能证明所有外部卡包都可用。

## 复现电脑回合停顿

从仓库根目录执行 `./tools/test_all.ps1 -Godot godot -Rendered`。该入口会隔离测试存档，详情见[回归清单](TESTING.md)。重点查看 [Modern 协议用例](../backend/EgoPro.Backend.Tests/ModernPromptTests.cs)和[整局用例](../backend/EgoPro.Backend.Tests/EgoOcgFullDuelTests.cs)。整局用例用自动应答驱动决斗者席位，覆盖单打人机、双打搭档、两人及四人 AI 观战。单打比赛另检查换副和下一局。

复现时记录实际核心、平台、卡组来源和最后一次询问。若开局前提示入座超时，检查对应席位的卡组路径，以及是否完成提交和准备。若已进入对局，核对回合、轮到的席位、AI 是否收到候选，以及是否还有等待确认的演出。观众不应收到需要自己作答的询问。只有正常胜负可记为整局完成，超时或断线要保留日志单独分析。

上游源码与许可见[第三方声明](../THIRD_PARTY_NOTICES.md)。
