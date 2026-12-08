=== scripts/ EraScript 外部剧本与口上目录（支持实时热重载）===
将外部独立项目的 .ers（逻辑脚本）或 .erk（剧情/决斗口上脚本）放入本目录，保存后按 F5 或自动热重载即可生效。
规范提示：
- player / self 始终指向「玩家」本人，支持四性别：male / female / futanari / genderless；
- 所有怪兽默认无性别（genderless），可在 data/monster_genders.json 中按卡号覆写；
- 外部脚本运行于零内置库沙箱中，安全隔离 os / io / debug / package。
