# 共鸣教室 · 伙伴调教

[清单](mod.json)默认启用，`bundle` 为 `true`。本地启停和加载顺序可在工坊调整。选择同室角色，在行动总览的社交页打开「伙伴调教」。随时可以结束。伙伴紧张或心情不佳时，先倾听或休息。

## 第一堂课

先倾听，信赖达到 10 后练习暗号，达到 20 后做限时演练。复盘需要至少 1 次交手或搭档记录。紧张达到 45 或心情低于 35 时，优先倾听或休息。连续重复部分练习得到的经验较少。

用「整理心得」把 20 点经验转成 1 枚共鸣珠。共情能提高交流时的好感和信赖，协作能节省演练体力并增加复盘经验。共情和协作各自最高 5 级，不同角色独立成长。跨日重置次数、信赖和紧张，保留经验、珠和两项能力。停用 Mod 会隐藏入口，重新启用相同 ID 后可继续。

## 扩展方式

| 修改目标 | 文件与约定 |
| --- | --- |
| 入口与存档 | [entry.erc](data/activities/entry.erc) 中的 `command` ID 决定存档分区。使用独立指令编号，本例为 710 |
| 练习与成长 | [lessons.erc](data/activities/lessons.erc) 和 [abilities.erc](data/activities/abilities.erc) 的 `set_kind` 与入口的 `set_target_param` 对应。动作传递稳定 ID |
| 时间、消耗和收益 | [lessons.activity.ers](scripts/lessons.activity.ers) 在独立沙箱中返回整数表。预览和提交都会调用，提交前重新核对角色、位置、版本与资源 |
| 不可用原因 | 非零 `block` 对应 [status.erc](data/text/status.erc) 的 `training.block.<编号>`。可用动作的 `minutes` 为 1 到 180 |
| 角色台词 | [lessons.erk](scripts/kojo/lessons.erk) 依次尝试 `training_<动作>_<角色 ID>`、`training_<动作>`、`training_default` |

自定义新活动时，更换指令 ID、编号、条目 ID、类型、导出函数名及台词前缀。练习脚本的文件名必须保留 `.activity.ers` 后缀。前端只显示后端返回的可用状态、代价与结果。

## 如何验证

使用测试角色进行练习，记录行动前后时间与体力。反复打开预览不能扣款或结算。角色离开房间、活动版本改变或资源不足时，提交应被拒绝。存档后停用、重载再启用，核对经验、珠和能力。后端用例见 [PartnerActivityTests](../../backend/EgoPro.Backend.Tests/PartnerActivityTests.cs)。
