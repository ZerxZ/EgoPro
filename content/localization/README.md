# 语言包约定（规划）

界面标签与操作说明见[项目文案](../projects/starcity/data/text/)。登记问候、章节和信件等具名原文在[界面台词](../projects/starcity/scripts/text/)。[剧情](../projects/starcity/scripts/scenes/)同时包含场景专属的 `@TEXT` 和 `@KOJO` 演出，场景内的同名键按文件分别提取。保留命名占位符与多行题词的换行。语言包计划按地区和项目 ID 隔离。选择、排序和执行只传稳定 ID。翻译缺失回退原文，占位符不符时报告源文件和键。

[回信正文](../projects/starcity/scripts/scenes/reply_wait.erk)在台词里用 `{#reply}` 引用同一文件的 `@TEXT reply`。翻译时保留引用，把对应的短语译在文案键下，编译时会把它填进台词。`{name}` 等玩家占位符由阅读界面填入。

本目录尚未接入运行时。目前验证原文修改请重建游戏并运行[内容测试](../../tests/EgoPro.Content.Tests/)。
