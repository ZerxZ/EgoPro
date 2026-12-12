# 用同一个会话定位决斗问题

## 划清一次开局

1. 记录模式、观战标志、请求核心和实际核心、卡组来源、首个异常回合。核对 [大厅请求](../../../../frontend/main/main.gd) → [Godot 适配](../../../../bridge/BackendBridge.Duel.cs) → [开局计划](../../../../backend/EgoPro.Backend/Duel/DuelBackendService.StartPlan.cs)。设置页选项只影响下一场，实际值看 `duel_session_created.ocg_engine`。
2. 开局前缺人先查[客户端加入](../../../../backend/EgoPro.Backend/Duel/DuelBackendService.Clients.cs)和[席位确认](../../../../backend/EgoPro.Backend/Duel/LocalDuelSeats.cs)。双打座位依次为本方、搭档、对手一、对手二，观众不占座。等待实际入座和就绪，避免靠固定延时预测顺序。
3. 已出牌后停止推进，分别查当前执子席、最后一个询问 ID、是否已经回包、最后一条演出序号和确认序号。只记录当前席位可见的信息。检查 [询问事件](../../../../backend/EgoPro.Backend/Duel/DuelBackendService.PromptEvents.cs) 和 [演出队列](../../../../frontend/duel/duel_stage.gd)。AI 回合、观众或未执子的队友都无需替当前执子者回答。
4. 只有现代核心触发时，依据[协议说明](../../../../docs/OCG_CORES.md)检查 `Duel/Modern/`。读取按帧长，候选按原始索引，重试保留本次映射。单卡、区域、全场查询分别验证。盖牌与素材位置分开处理。错误帧不可用一串假应答跳过。

## 复现到验收

- 先写小数据包用例，再用示例卡组走真实服务器。旧协议与新协议使用相同初始条件。卡片测试用原创编号。非法选择要保持可重试。超时、断线、投降不能当作自然完局。
- 检查 [整局驱动](../../../../backend/EgoPro.Backend.Tests/EgoOcgFullDuelTests.cs) 中对应的单打、双打和观战场景。比赛额外验证换副后第二局。复现 UI 停滞时还要走 `duel_match_smoke`，后端跑通无法证明演出队列按时确认。
- 修改手势或视角时跑 `duel_interaction_smoke`、`duel_hand_smoke` 和 `duel_board_2d_smoke`。连锁排序、逐卡指示物和撤回走 `duel_modal_smoke`。世界约战测取消、继续和单次战绩结算，见 `world_duel_smoke`。
- 如果问题在上游，说明上游路径、最小复现和适配层能做的范围。不要在 EgoPro 重写 OCG 规则、修改外部卡库、用前端计时器代替核心选择或给观战者开放对手手牌。
