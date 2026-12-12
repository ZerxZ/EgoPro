# 清晨渡口

这是一个默认关闭、未随导出包分发的开局示例。启用该 Mod，重载内容后新建故事角色。渡口将替换常规引导，保留玩家在建档时选的卡组。可以选择切磋，也可以直接结束序章。选择切磋会先进入筹备界面。

## 改成自己的序章

1. 在 [场景](data/story/opening.erc) 声明 `vn_scene("story.opening")`。修改 Mod 文件夹名时同步修改 `set_script` 中的路径。用 `set_entry` 指向剧本事件，`set_cast` 按从左到右填写已注册的角色 ID。
2. 在 [剧本](scripts/arrival.erk) 用 `World.get_onboarding_stage()` 判断进度。首次是 `pending_intro`。调用 `World.complete_duelist_registration()` 后进入 `crisis_active` 并自动存档。若从这个存档进入，跳过签约，继续选牌。
3. 调用 `World.adopt_crisis_starter_deck("")` 沿用现有卡组，或传入已注册的预组 ID。成功后阶段为 `completed`。返回空字符串表示装入失败，剧本应留出重选或恢复路径。
4. 选项使用稳定 ID。分支可以结束、通过 `Chara.invite_companion` 邀请同行，或交给 `Story.trigger_duel` 筹备切磋。

默认项目的住所、债务、任务和奖励仍然生效。多份开局 Mod 共用同一入口，建议一次只启用一份。停用前先读完当前对话并另存，避免存档引用已卸载的剧本。
