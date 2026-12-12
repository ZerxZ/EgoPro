# 《EgoAlterSphere》涂山三姐妹新中式立绘与初遇 CG 美术档案

> **角色配置**：[data/characters/10_tushan/](../data/characters/10_tushan/)<br>
> **开局 Gal 引导 / 危机选卡 / 月度催债剧本**：[scripts/kojo/tushan_onboarding.erk](../scripts/kojo/tushan_onboarding.erk)  
> **事件 CG 注册表**：[data/cg/tushan_cg.erc](../data/cg/tushan_cg.erc)  
> **合规声明**：全员 100% 原创角色与新中式设计，零第三方版权素材与商标，仅供学习与免费游玩，采用 EDOPro License 开放复用。

---

## 一、 涂山三姐妹 vs 龙宫三姐妹 风格防撞车对照

| 维度 | 涂山三姐妹（本体引导人 · 新中式暖色体系） | 龙宫三姐妹（外部模组 · 现代轻奢银蓝体系） |
| --- | --- | --- |
| **发色与瞳色** | 墨茶黑棕/翡翠绿（清芷）、炽绯红/琥珀金（绯樱）、蜜桃栗/暖桃珀（若桃） | 全员银白泛冰蓝挑染 + 冰蓝眼眸 |
| **体型差异** | 高挑纤秾匀称（清芷）/ 紧致健美有腹肌线（绯樱）/ 娇小玲珑圆润（若桃） | 全员超丰满视觉系身材 |
| **日常穿搭** | 新中式立领盘扣长衫马面裙、绯黑短打战术劲装、暖桃交领小襦裙 | 现代日式极简轻奢西装/学院开衫/水手服/银龙直播装 |
| **旗袍装** | **传统/新中式暖色丝绒绣花**：竹青竹叶长旗袍、炽红黑金无袖短旗袍、蜜桃粉毛绒披肩蓬摆短旗袍 | **现代高定银白冰蓝真丝旗袍**：月白银龙长旗袍、冰蓝蕾丝提花、白蓝镂空银腰封短旗袍 |
| **泳装** | 黛绿中式盘扣连体+水墨竹纹纱袍 / 绯红运动挂脖+短防晒夹克 / 蜜桃荷叶蝴蝶结+蕾丝短纱裙 | 纯白金属环深V度假连体+冰蓝蕾丝罩衫 / 浅冰蓝蕾丝蓝宝石比基尼+白纱围裙 / 白蓝星芒高叉+超大白透衬衫 |
| **婚礼装** | **正红织金中式嫁衣**（秀禾凤冠霞帔 / 绯红金凰曳地披风 / 桃红团花云肩小凤冠） | **纯白冰蓝西式高定婚纱**（缎面鱼尾长头纱 / 蕾丝束腰公主蓬纱 / 星纱燕尾龙角头纱） |

---

## 二、 全局生成参数（NovelAI Diffusion V5 · Opus 免费小图档）

- **Model**：`nai-diffusion-5-full`（`NovelAI Diffusion V5`）
- **Resolution**：透明立绘 `832 × 1216`（启用原生 `straight_alpha: true`，输出无黑边 RGBA 透明通道）；初遇宽屏事件 CG `1216 × 832`
- **Steps / Scale / Sampler / Schedule**：`28` / `7.0` / `k_euler_ancestral` / `karras`

---

## 三、 资产索引与锁定 Prompt 档案（12 张立绘 + 1 张初遇宽屏 CG）

### 1. 大姐：涂山清芷（`assets/portraits/npc/tushan_qingzhi/`）

- **锁脸词（`QINGZHI_LOCK`）**：`girl, mature female, tall, graceful slender figure, balanced hourglass curves, medium-large breasts, long dark ink-brown hair, low ponytail, side-swept bangs, warm emerald green eyes, calm intellectual gaze, jade tassel drop earrings, carved jade hairpin`
- `默认.png`（Seed `510101`）：新中式竹青立领珍珠盘扣长衫 + 黛墨织金马面裙 + 素白腰带 + 玉算盘与朱砂账本
- `旗袍装.png`（Seed `510102`）：素雅竹青翡翠丝绒金竹叶绣花长旗袍 + 素白真丝披帛 + 竹骨折扇
- `泳装.png`（Seed `510103`）：黛绿中式盘扣金边挖腰连体泳衣 + 半透明水墨竹纹白纱长防晒袍 + 宽檐草帽
- `婚礼装.png`（Seed `510104`）：正红织金凤凰纹新中式秀禾婚服 + 垂珠翡翠步摇金凤冠

### 2. 二姐：涂山绯樱（`assets/portraits/npc/tushan_feiying/`）

- **锁脸词（`FEIYING_LOCK`）**：`girl, young woman, athletic fit body, toned waist, toned legs, medium-large firm breasts, vibrant deep crimson-auburn red hair, high ponytail, dynamic wispy bangs, sharp bright amber-gold eyes, gold ear cuff`
- `默认.png`（Seed `510201`）：绯红玄黑无袖立领金盘扣短打劲装 + 金云纹百褶短裙 + 绯红护腕 + 露腰紧致马甲线
- `旗袍装.png`（Seed `510202`）：炽红玄黑鎏金云纹无袖修身短款改良旗袍 + 黑色皮质束腰流苏 + 露指战手套
- `泳装.png`（Seed `510203`）：绯红黑金几何系带运动挂脖比基尼 + 敞开半透明绯红拉链防晒短夹克
- `婚礼装.png`（Seed `510204`）：炽红金凰露肩修身中式鱼尾婚裙 + 曳地半透明绯红金边长披风 + 金凰高马尾发簪

### 3. 三妹：涂山若桃（`assets/portraits/npc/tushan_ruotao/`）

- **锁脸词（`RUOTAO_LOCK`）**：`girl, petite young woman, short stature, cute softly rounded figure, medium breasts, warm honey-peach chestnut hair, fluffy high twintails, neat blunt bangs, bright warm peach-amber eyes, cute red-and-gold pompom hair ribbons with tiny golden bells`
- `默认.png`（Seed `510301`）：暖桃粉奶油白桃花绣花新中式短款交领小襦裙 + 金流苏刺绣荷包 + 公寓门禁卡与小计算器
- `旗袍装.png`（Seed `510302`）：蜜桃粉杏提花蓬摆少女改良短旗袍 + 奶油毛绒小披肩 + 金铃领扣与玉佩流苏
- `泳装.png`（Seed `510303`）：蜜桃粉白荷叶边杏色蝴蝶结分体泳衣 + 半透明蕾丝系带轻纱小裙摆 + 桃花双马尾发夹
- `婚礼装.png`（Seed `510304`）：桃红粉金团花绣花中式蓬裙小嫁衣 + 镂空织金云肩 + 精致小巧珍珠流苏小凤冠

### 4. 开局初遇宽屏事件 CG（`assets/cg/cg_tushan_first_meeting.png` · `1216×832` · Seed `510901`）

- **场景**：清晨金光穿透新中式与未来星辉融合的大厅穹顶，三姐妹齐立于雕花木韵玻璃登记台后（左：涂山绯樱 `x=0.22`；中：涂山清芷 `x=0.50` 持契约印与玉算盘；右：涂山若桃 `x=0.78` 笑递发光的 204 公寓门禁卡），台面整齐摆放着 2 亿 DP 账本、朱红印泥盒、卡店黄铜钥匙与玉算盘。

## 剧场接入与本地化

立绘与 CG 的角色 ID 要与 [角色配置](../data/characters/10_tushan/) 对齐。开场和月度事件的左右站位在 [opening.erc](../data/story/opening.erc) 中按顺序定义。对白与分支在 [剧场脚本](../scripts/kojo/tushan_onboarding.erk) 中维护。修改标题、角色介绍、锁定原因等显示内容时，按[本地化指南](../localization/README_LOCALIZATION.md)补充语言包，并用[剧场回归](STORY_RUNTIME.md)验证入场、选项与读档。
