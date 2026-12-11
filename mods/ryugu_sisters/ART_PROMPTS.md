# 龙宫三姐妹（`ryugu_sisters`）NovelAI V5 绘画 Tag 与美术制作手册

> **配套人设与模组总文档**：[README.md](README.md)  
> 本手册完整收录龙宫三姐妹（`ryugu_aori` / `ryugu_aone` / `ryugu_aoya`）在 **NovelAI Diffusion V5**（`NovelAI Diffusion V5 0ADF9AB7`）下的统一画风词、防串脸锁定词、负面提示词、已实装全部 17 张立绘/CG 的精确 Prompt 与坐标参数，以及后续扩画新服装、表情差分与事件 CG 的实操模板。

---

## 一、 全局出图参数规范（NovelAI V5 · Opus 免费小图档）

| 参数项 | 透明立绘 / 全家福（Portrait） | 宽屏事件 CG（Event CG） | 说明 |
| --- | --- | --- | --- |
| **Model** | `NovelAI Diffusion V5` | `NovelAI Diffusion V5` | 启用 V4/V5 Multi-Character 角色框（`v4_prompt.char_captions`） |
| **Resolution** | `832 × 1216`（竖图） | `1216 × 832`（宽屏） | 严格落在 1,048,576 像素（Opus 免费档）内 |
| **Steps** | `28` | `28` | 标准精细步数，无需盲目堆高 |
| **CFG Scale** | `7.0` | `7.0` | 兼顾画风贴合度与色彩锐利度 |
| **Sampler** | `k_euler_ancestral` | `k_euler_ancestral` | 最适合二次元赛璐璐清晰线稿 |
| **Noise Schedule** | `karras` | `karras` | 阴影边缘干脆，避免灰雾感 |
| **CFG Rescale** | `0.0` | `0.0` | 保持高饱和冰蓝高光 |

---

## 二、 通用主提示词（Base Prompt）与负面词（Undesired Content）

### 1. 统一画风与画质锁（全模组保持一致）

**A. 单人透明抠图立绘主框（`832×1216`）**

```text
1girl, solo, cowboy shot, looking at viewer, 1.1::artist:ask (askzy) ::, 0.8::artist:torino aqua ::, 0.7::artist:hiten (hitenkei) ::, visual novel sprite, official style, anime coloring, cel shading, sharp lineart, crisp shadows, simple background, black background, transparent background, has alpha, year 2024, high complexity, masterpiece, top aesthetic, very aesthetic, best quality, no text
```

> **抠图说明**：生成后若残留纯黑底色，使用抠图工具（如 `rembg` / alpha-matting）去除纯黑背景并保留平滑发丝半透明边缘，直接保存为带 Alpha 通道的 PNG 即可。

**B. 三人全家福透明立绘主框（`832×1216`）**

```text
3girls, multiple girls, cowboy shot, looking at viewer, 1.1::artist:ask (askzy) ::, 0.8::artist:torino aqua ::, 0.7::artist:hiten (hitenkei) ::, visual novel sprite, official style, anime coloring, cel shading, sharp lineart, crisp shadows, simple background, black background, transparent background, has alpha, year 2024, high complexity, masterpiece, top aesthetic, very aesthetic, best quality, no text
```

**C. 宽屏事件 CG 通用前缀（`1216×832`，后接具体场景词）**

```text
1girl, solo, looking at viewer, cinematic composition, 1.1::artist:ask (askzy) ::, 0.8::artist:torino aqua ::, 0.7::artist:hiten (hitenkei) ::, visual novel cg, event cg, official style, anime coloring, detailed background, dramatic lighting, depth of field, sharp lineart, crisp shadows, year 2024, high complexity, masterpiece, top aesthetic, very aesthetic, best quality, <此处拼接场景环境与光照词>, no text
```

### 2. 通用负面提示词（Undesired Content）

**A. 透明立绘通用负面词（必带末尾体型防回缩三词）**

```text
nsfw, lowres, artistic error, film grain, scan artifacts, worst quality, bad quality, jpeg artifacts, very displeasing, chromatic aberration, dithering, halftone, screentone, multiple views, logo, too many watermarks, negative space, blank page, bad anatomy, bad hands, text, error, missing fingers, extra digit, fewer digits, cropped, low quality, signature, watermark, username, blurry, shadow, drop shadow, complex background, background scenery, border, frame, 3d, realistic, painterly, oil painting, watercolor, multiple girls, 2girls, flat chest, small breasts, medium breasts
```

> **提示**：画二姐青音或三妹青夜单人图时，务必在负面词末尾额外追加 `glasses`；画三人合影或全员 CG 时去掉 `multiple girls, 2girls`。

**B. 宽屏事件 CG 通用负面词（去掉去背景词，保留防体型回缩）**

```text
nsfw, lowres, artistic error, film grain, scan artifacts, worst quality, bad quality, jpeg artifacts, very displeasing, chromatic aberration, dithering, halftone, screentone, multiple views, logo, too many watermarks, negative space, blank page, bad anatomy, bad hands, text, error, missing fingers, extra digit, fewer digits, cropped, low quality, signature, watermark, username, blurry, flat chest, small breasts, medium breasts, multiple girls, 2girls
```

### 3. 体型与衣物紧绷感微调指南

- **当前标准超丰满档（默认推荐）**：`1.3::gigantic breasts ::, hyper breasts` + 紧身/敞开外套词（如 `taut turtleneck`、`taut blouse`、`strained shirt`、`open cardigan`），避免宽松外套吞掉身材轮廓。
- **略收一档（偏写实丰满）**：将权重降至 `1.1::gigantic breasts ::` 并移除 `hyper breasts`。
- **进一步强化**：将权重上调至 `1.4::gigantic breasts ::` 或 `1.5::gigantic breasts ::`，但建议同时加强 `bad anatomy` 负向约束以防手部与衣褶畸变。

---

## 三、 三姐妹核心特征锁词（Character Identity Lock）

扩画任意新服装、新表情或新 CG 时，**以下锁定词请原封不动保留**，只替换后段的【表情 / 动作 / 服装】词即可稳定锁脸与防串角。

### 1. 大姐：龙宫青璃（`ryugu_aori`）

- **正向锁定词（长相 / 身材 / 发型 / 泪痣 / 眼镜）**

```text
girl, mature female, tall, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, silver hair, white hair, icy blue hair highlights, center-parted bangs, forehead visible, both eyes visible, neat low bun, blue eyes, 1.5::mole under eye ::, 1.3::distinct beauty mark under left eye ::, thin silver-framed glasses, delicate silver necklace with small ice blue teardrop gem, minimalist silver drop earrings
```

- **角色框专属负面词（防串二姐大波浪 / 三妹刘海）**

```text
long wavy hair, loose hair, hair over one eye, ponytail, twintails
```

### 2. 二姐：龙宫青音（`ryugu_aone`）

- **正向锁定词（长相 / 身材 / 大波浪 / 颊痣 / 发夹）**

```text
girl, young woman, ojou-sama, elegant, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, silver hair, white hair, icy blue hair highlights, wispy blunt bangs, both eyes visible, very long wavy hair, loose curls, blue eyes, 1.5::mole on cheek ::, 1.3::distinct beauty mark on right cheek ::, minimalist silver hairpin
```

- **角色框专属负面词（防串大姐盘发眼镜 / 三妹遮眼马尾）**

```text
hair bun, glasses, hair over one eye, ponytail, blazer
```

### 3. 三妹：龙宫青夜（`ryugu_aoya`）

- **A. 日常校园形态锁定词（遮单眼长直发 + 嘴角痣）**

```text
girl, high school girl, kuudere, expressionless, aloof, voluptuous, 1.3::gigantic breasts ::, hyper breasts, silver hair, white hair, icy blue hair highlights, long straight hair, heavy long bangs, hair over one eye, blue eyes, 1.5::mole under mouth ::, 1.3::distinct beauty mark near mouth ::, upturned eyes, simple silver hairclip
```

- **日常形态角色框专属负面词**

```text
glasses, hair bun, wavy hair, ponytail, dragon wings, dragon tail
```

- **B. 宅家直播 / 盛典形态锁定词（露双眼高马尾 + 嘴角痣 + 白龙角/冰蓝龙翼/龙尾）**

```text
girl, teenage girl, alluring, playful, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, silver hair, white hair, icy blue hair highlights, long hair, high ponytail, long side-swept bangs, hairclip holding bangs, both eyes visible, blue eyes, 1.5::mole under mouth ::, 1.3::distinct beauty mark near mouth ::, sleek white dragon horns headband, small translucent ice blue dragon wings on back, white dragon tail, delicate silver choker with blue crystal
```

- **宅家形态角色框专属负面词**

```text
glasses, hair bun, hair over one eye, school uniform
```

---

## 四、 已实装全部 17 张立绘与 CG 精确 Prompt 档案

### 1. 全家福透明立绘

#### `assets/ryugu_family.png`（`832×1216` · 参考 Seed：`2560947216`）

- **Character 1 — 龙宫青璃**（`center: [0.50, 0.50]`，居中靠后高位）
  ```text
  girl, mature female, office lady, tall, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, taut turtleneck, tight knit sweater, silver hair, white hair, icy blue hair highlights, center-parted bangs, forehead visible, both eyes visible, neat low bun, blue eyes, 1.5::mole under eye ::, 1.3::distinct beauty mark under left eye ::, thin silver-framed glasses, gentle smile, serene expression, dignified, body turned to the left, one hand on hip, other hand adjusting glasses, white turtleneck knit sweater, white pencil skirt, open ice blue and white tailored blazer coat, sleek silver lapel trim, delicate silver necklace with small ice blue teardrop gem, minimalist silver drop earrings
  ```
- **Character 2 — 龙宫青音**（`center: [0.30, 0.50]`，左前位）
  ```text
  girl, young woman, ojou-sama, elegant, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, taut blouse, strained shirt, silver hair, white hair, icy blue hair highlights, wispy blunt bangs, both eyes visible, very long wavy hair, loose curls, blue eyes, 1.5::mole on cheek ::, 1.3::distinct beauty mark on right cheek ::, intense gaze, gentle smile, subtle yandere aura, body turned to the right, slight head tilt, leaning slightly forward, hands gently clasped near chest, white lace-collar blouse, ice blue ribbon bow with small sapphire jewel, open light ice blue knit cardigan, white high-waisted pleated long skirt, minimalist silver hairpin
  ```
- **Character 3 — 龙宫青夜（日常形态）**（`center: [0.70, 0.50]`，右前位）
  ```text
  girl, high school girl, kuudere, expressionless, aloof, voluptuous, 1.3::gigantic breasts ::, hyper breasts, taut sailor shirt, silver hair, white hair, icy blue hair highlights, long straight hair, heavy long bangs, hair over one eye, blue eyes, 1.5::mole under mouth ::, 1.3::distinct beauty mark near mouth ::, upturned eyes, slightly hunched shy posture, body angled slightly left, hugging a thick book under breasts, white sailor-style school shirt, ice blue thin ribbon, open oversized light ice blue knit cardigan, long sleeves, ice blue plaid pleated skirt, simple silver hairclip
  ```

---

### 2. 大姐：龙宫青璃（`portraits/ryugu_aori/`，全套 `832×1216`）

#### ① `默认.png`（职场总裁装 · 参考 Seed：`1123152692` · `center: [0.50, 0.50]`）

```text
girl, mature female, office lady, tall, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, taut turtleneck, tight knit sweater, silver hair, white hair, icy blue hair highlights, center-parted bangs, forehead visible, both eyes visible, neat low bun, blue eyes, 1.5::mole under eye ::, 1.3::distinct beauty mark under left eye ::, thin silver-framed glasses, gentle smile, serene expression, dignified, body turned to the left, one hand on hip, other hand adjusting glasses, white turtleneck knit sweater, white pencil skirt, open ice blue and white tailored blazer coat, sleek silver lapel trim, delicate silver necklace with small ice blue teardrop gem, minimalist silver drop earrings
```

#### ② `私服.png`（露肩针织裙 + 羊绒披肩 · `center: [0.50, 0.50]`）

```text
girl, mature female, tall, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, taut knit dress, tight off-shoulder knit sweater, silver hair, white hair, icy blue hair highlights, center-parted bangs, forehead visible, both eyes visible, neat low bun, blue eyes, 1.5::mole under eye ::, 1.3::distinct beauty mark under left eye ::, thin silver-framed glasses, gentle warm smile, serene expression, relaxed elegant pose, hand lightly touching necklace, white ribbed knit off-shoulder sweater dress, light ice blue cashmere shawl draped over arms, delicate silver necklace with small ice blue teardrop gem, minimalist silver drop earrings
```

#### ③ `礼装.png`（丝绸晚礼服 + 冰蓝披帛 + 长手套 · `center: [0.50, 0.50]`）

```text
girl, mature female, tall, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, taut evening gown, deep cleavage, silver hair, white hair, icy blue hair highlights, center-parted bangs, forehead visible, both eyes visible, elegant low bun with silver hair ornament, blue eyes, 1.5::mole under eye ::, 1.3::distinct beauty mark under left eye ::, thin silver-framed glasses, dignified gentle smile, poised aristocratic stance, one hand on hip, luxurious white and ice blue fitted silk evening dress, silver embroidery trim, sheer ice blue stole around elbows, sapphire teardrop pendant necklace, long white opera gloves, minimalist silver drop earrings
```

#### ④ `居家.png`（散落碎发 + 吊带针织 + 滑肩开衫 · `center: [0.50, 0.50]`）

```text
girl, mature female, tall, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, taut camisole, strained loungewear, silver hair, white hair, icy blue hair highlights, center-parted bangs, forehead visible, both eyes visible, loose messy low bun with stray strands, blue eyes, 1.5::mole under eye ::, 1.3::distinct beauty mark under left eye ::, thin silver-framed glasses, light blush, shy gentle smile, embarrassed, holding glasses lightly with one hand, tight white ribbed knit camisole top, open soft light ice blue knit cardigan slipping slightly off one shoulder, white soft lounge skirt, delicate silver necklace with small ice blue teardrop gem
```

---

### 3. 二姐：龙宫青音（`portraits/ryugu_aone/`，全套 `832×1216`）

#### ① `默认.png`（学院大小姐装 · 参考 Seed：`2332368618` · `center: [0.30, 0.50]` / 单人建议 `[0.50, 0.50]`）

```text
girl, young woman, ojou-sama, elegant, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, taut blouse, strained shirt, silver hair, white hair, icy blue hair highlights, wispy blunt bangs, both eyes visible, very long wavy hair, loose curls, blue eyes, 1.5::mole on cheek ::, 1.3::distinct beauty mark on right cheek ::, intense gaze, gentle smile, subtle yandere aura, body turned to the right, slight head tilt, leaning slightly forward, hands gently clasped near chest, white lace-collar blouse, ice blue ribbon bow with small sapphire jewel, open light ice blue knit cardigan, white high-waisted pleated long skirt, minimalist silver hairpin
```

#### ② `私服.png`（法式方领蕾丝连衣裙 · `center: [0.50, 0.50]`）

```text
girl, young woman, ojou-sama, elegant, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, taut dress, fitted bodice, silver hair, white hair, icy blue hair highlights, wispy blunt bangs, both eyes visible, very long wavy hair, loose curls, blue eyes, 1.5::mole on cheek ::, 1.3::distinct beauty mark on right cheek ::, gentle affectionate smile, slight head tilt, leaning slightly forward, hands resting together gracefully, white and pale ice blue french square-neck sundress, delicate white lace trim, ice blue satin ribbon bow with small sapphire jewel at chest, fitted waist, minimalist silver hairpin
```

#### ③ `礼装.png`（宫廷束腰礼服 + 蓝宝石胸针 + 薄纱短手套 · `center: [0.50, 0.50]`）

```text
girl, young woman, ojou-sama, elegant, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, taut corset gown, deep cleavage, silver hair, white hair, icy blue hair highlights, wispy blunt bangs, both eyes visible, very long wavy hair, voluminous curls, blue eyes, 1.5::mole on cheek ::, 1.3::distinct beauty mark on right cheek ::, intense loving gaze, enchanting gentle smile, subtle yandere aura, fingers lightly touching cheek, opulent white and ice blue lace formal ballgown, fitted silver-blue corset bodice, sapphire brooch at ribbon collar, sheer ice blue short gloves, delicate silver crystal hairpin
```

#### ④ `居家.png`（无袖针织背心 + 滑肩开衫 · `center: [0.50, 0.50]`）

```text
girl, young woman, ojou-sama, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, taut knit top, strained shirt, silver hair, white hair, icy blue hair highlights, wispy blunt bangs, both eyes visible, very long wavy hair flowing freely, blue eyes, 1.5::mole on cheek ::, 1.3::distinct beauty mark on right cheek ::, soft blush, warm tender gaze, slight embarrassed smile, hands clasped near waist, tight white ribbed sleeveless knit tank top, open cozy oversized ice blue knit cardigan off one shoulder, soft white pleated lounge skirt, simple silver hairpin
```

---

### 4. 三妹：龙宫青夜（`portraits/ryugu_aoya/`，全套 `832×1216`）

#### ① `日常形态.png`（校园书呆子装 · 参考 Seed：`1846800017` · `center: [0.70, 0.50]` / 单人建议 `[0.50, 0.50]`）

```text
girl, high school girl, kuudere, expressionless, aloof, voluptuous, 1.3::gigantic breasts ::, hyper breasts, taut sailor shirt, silver hair, white hair, icy blue hair highlights, long straight hair, heavy long bangs, hair over one eye, blue eyes, 1.5::mole under mouth ::, 1.3::distinct beauty mark near mouth ::, upturned eyes, slightly hunched shy posture, body angled slightly left, hugging a thick book under breasts, white sailor-style school shirt, ice blue thin ribbon, open oversized light ice blue knit cardigan, long sleeves, ice blue plaid pleated skirt, simple silver hairclip
```

#### ② `宅家形态.png`（深夜银龙主播 Cosplay · 参考 Seed：`1312564157` · `center: [0.50, 0.50]`）

```text
girl, teenage girl, vtuber cosplay, alluring, playful, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, deep cleavage, taut dress, silver hair, white hair, icy blue hair highlights, long hair, high ponytail, long side-swept bangs, hairclip holding bangs, both eyes visible, blue eyes, 1.5::mole under mouth ::, 1.3::distinct beauty mark near mouth ::, half-closed eyes, seductive smirk, slight blush, dynamic standing pose, S-curve posture, body angled sideways, leaning forward, one hand on hip, other finger to lips, sleek white dragon horns headband, small translucent ice blue dragon wings on back, white dragon tail, white and ice blue off-shoulder frilly cosplay dress, delicate silver choker with blue crystal, fitted silver-white corset waist, pleated mini skirt, white thighhighs
```

#### ③ `私服.png`（短款拉链卫衣 + 怀抱银蓝卡盒 · `center: [0.50, 0.50]`）

```text
girl, high school girl, kuudere, shy, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, taut knit shirt, open cropped cardigan, silver hair, white hair, icy blue hair highlights, long straight hair, side-swept long bangs with silver hairclip partially revealing eyes, blue eyes, 1.5::mole under mouth ::, 1.3::distinct beauty mark near mouth ::, slight blush, shy aloof expression, looking slightly sideways at viewer, holding a sleek silver-blue deck box close to chest, tight white short-sleeve ribbed knit top, open pale ice blue cropped zip hoodie jacket, ice blue plaid pleated mini skirt, delicate silver chain necklace
```

#### ④ `礼装.png`（水晶龙角盛典礼服 · `center: [0.50, 0.50]`）

```text
girl, teenage girl, alluring, playful, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, deep cleavage, taut formal dress, silver hair, white hair, icy blue hair highlights, long hair, high ponytail, long side-swept bangs, hairclip holding bangs, both eyes visible, blue eyes, 1.5::mole under mouth ::, 1.3::distinct beauty mark near mouth ::, confident playful smirk, slight blush, elegant S-curve standing pose, one hand on hip, sleek crystal white dragon horns tiara headband, small translucent ice blue crystal dragon wings on back, glamorous white and ice blue off-shoulder ruffled gala dress, fitted silver corset bodice, sapphire crystal choker, white thighhighs with ice blue lace trim
```

---

### 5. 宽屏事件 CG 档案（`cg/`，全套 `1216×832`）

#### ① `cg/cg_ryugu_family_hall.png`（星辉穹顶下的龙宫三姐妹）

- **主场景 Prompt**
  ```text
  3girls, multiple girls, looking at viewer, cinematic wide composition, 1.1::artist:ask (askzy) ::, 0.8::artist:torino aqua ::, 0.7::artist:hiten (hitenkei) ::, visual novel cg, event cg, official style, anime coloring, detailed background, sunlit futuristic grand glass dome hall, sparkling light rays, silver and ice blue architecture, year 2024, high complexity, masterpiece, top aesthetic, very aesthetic, best quality, no text
  ```
- **三角色站位与简写锁定词**
  - 左（青音 `center: [0.22, 0.54]`）：`girl, young woman, ojou-sama, voluptuous, 1.3::gigantic breasts ::, taut white lace blouse, open light ice blue knit cardigan, ice blue ribbon bow, white pleated skirt, silver white hair with icy blue highlights, wispy blunt bangs, very long wavy curly hair, blue eyes, 1.5::mole on right cheek ::, gentle affectionate smile, hands clasped near chest`
  - 中（青璃 `center: [0.50, 0.48]`）：`girl, mature female, office lady, tall, voluptuous, 1.3::gigantic breasts ::, tight white turtleneck knit sweater, open ice blue and white tailored blazer coat, white pencil skirt, silver white hair with icy blue highlights, center-parted bangs, neat low bun, thin silver-framed glasses, blue eyes, 1.5::mole under left eye ::, serene dignified smile, one hand adjusting glasses, holding sleek duel card`
  - 右（青夜 `center: [0.78, 0.55]`）：`girl, high school girl, kuudere, voluptuous, 1.3::gigantic breasts ::, taut white sailor school shirt, ice blue ribbon, open oversized light ice blue knit cardigan, plaid skirt, silver white hair with icy blue highlights, long straight hair, heavy bangs over one eye, blue eyes, 1.5::mole near mouth ::, aloof shy expression, hugging thick book under breasts`

#### ② `cg/cg_ryugu_aori_office.png`（暮色总裁室的战略性留白）

- **主场景 Prompt**
  ```text
  1girl, solo, looking at viewer, cinematic composition, 1.1::artist:ask (askzy) ::, 0.8::artist:torino aqua ::, 0.7::artist:hiten (hitenkei) ::, visual novel cg, event cg, official style, anime coloring, detailed background, dramatic lighting, depth of field, sharp lineart, crisp shadows, year 2024, high complexity, masterpiece, top aesthetic, very aesthetic, best quality, luxurious high-rise executive office at golden sunset, panoramic floor-to-ceiling windows overlooking glowing futuristic city skyline, warm amber sunset rays and cool cyan interior rim light, mahogany executive desk with sleek silver-blue trading cards and porcelain teacup, no text
  ```
- **角色框（青璃 `center: [0.52, 0.52]`）**
  ```text
  girl, mature female, office lady, tall, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, taut white turtleneck knit sweater, open ice blue and white tailored blazer coat, white pencil skirt, silver hair, white hair, icy blue hair highlights, center-parted bangs, neat low bun, blue eyes, 1.5::mole under eye ::, 1.3::distinct beauty mark under left eye ::, thin silver-framed glasses, blushing slightly, flustered gentle smile, leaning forward over desk toward viewer, one hand adjusting glasses, other hand resting beside glowing blue trading cards, delicate silver teardrop sapphire necklace
  ```

#### ③ `cg/cg_ryugu_aone_teatime.png`（温柔封锁的午后红茶）

- **主场景 Prompt**
  ```text
  1girl, solo, looking at viewer, cinematic composition, 1.1::artist:ask (askzy) ::, 0.8::artist:torino aqua ::, 0.7::artist:hiten (hitenkei) ::, visual novel cg, event cg, official style, anime coloring, detailed background, dramatic lighting, depth of field, sharp lineart, crisp shadows, year 2024, high complexity, masterpiece, top aesthetic, very aesthetic, best quality, sunlit upscale academy conservatory tearoom, white lace tablecloth, fine silver-blue tea set, macarons and tiered cake stand, soft afternoon sunbeams filtering through tall arched glass windows, drifting flower petals, intimate close-up perspective across tea table, no text
  ```
- **角色框（青音 `center: [0.50, 0.52]`）**
  ```text
  girl, young woman, ojou-sama, elegant, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, taut white lace-collar blouse, strained shirt, ice blue ribbon bow with sapphire jewel, open light ice blue knit cardigan, silver hair, white hair, icy blue hair highlights, wispy blunt bangs, very long wavy curly hair, blue eyes, 1.5::mole on cheek ::, 1.3::distinct beauty mark on right cheek ::, intense affectionate gaze, sweet slightly possessive yandere smile, slight blush, leaning forward across table resting chin on intertwined hands, minimalist silver hairpin
  ```

#### ④ `cg/cg_ryugu_aoya_stream.png`（深夜银龙直播间突袭）

- **主场景 Prompt**
  ```text
  1girl, solo, looking at viewer, cinematic composition, 1.1::artist:ask (askzy) ::, 0.8::artist:torino aqua ::, 0.7::artist:hiten (hitenkei) ::, visual novel cg, event cg, official style, anime coloring, detailed background, dramatic lighting, depth of field, sharp lineart, crisp shadows, year 2024, high complexity, masterpiece, top aesthetic, very aesthetic, best quality, cozy late-night vtuber streaming bedroom, glowing icy blue and soft violet neon LED strip lighting, dual computer monitors showing live chat stream, studio condenser microphone on boom arm, plush gaming chair, dramatic rim lighting from monitor glow, intimate eye-level angle, no text
  ```
- **角色框（青夜 `center: [0.50, 0.52]`）**
  ```text
  girl, teenage girl, vtuber cosplay, alluring, playful, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, deep cleavage, taut dress, silver hair, white hair, icy blue hair highlights, high ponytail, long side-swept bangs, hairclip holding bangs, both eyes visible, blue eyes, 1.5::mole under mouth ::, 1.3::distinct beauty mark near mouth ::, half-closed eyes, flustered seductive smirk, rosy blush, turning back in gaming chair leaning toward viewer, finger to lips, sleek white dragon horns headband, small translucent ice blue dragon wings on back, white dragon tail, white and ice blue off-shoulder frilly cosplay dress, silver sapphire crystal choker, fitted silver-white corset waist
  ```

---

## 五、 表情差分与新服装快速替换词表

扩画表情差分时，只需保持上方【角色锁定词 + 服装词】不变，将角色框中的表情词替换为下表对应组合即可：

| 差分状态 | 建议英文表情 Tag | 适用角色与典型剧情场景 |
| --- | --- | --- |
| `normal`（常态） | `serene expression, calm gaze, composed` | 日常初遇、星辉大厅闲聊 |
| `smile`（微笑） | `gentle smile, warm gaze, soft expression` | 好感提升、下午茶、决斗胜利 |
| `blush`（直球破防） | `heavy blush, flustered, embarrassed, averted gaze, trembling fingers` | 被玩家近距离直球夸奖或揭穿理论派本质 |
| `confident`（决斗高光） | `confident smirk, glowing blue eyes, dramatic aura, holding glowing duel card` | 发动「银龙羁绊（绝对神抽）」展开王牌时 |
| `brick_panic`（卡手破防） | `awkward strained smile, sweatdrop, nervous eyes, slightly trembling hand` | 起手全高星龙族卡死（青璃「战略性留白」/ 青夜光速投降） |
| `yandere`（重女失焦） | `empty eyes, dull eyes, intense possessive stare, fixed sweet smile, dark shadow over forehead` | 青音起手卡死或玩家试图离开牌桌时 |
| `stream_caught`（直播被抓） | `wide-eyed shock, bright red blush, panicked expression, hands covering mouth` | 深夜推开青夜直播间房门当场撞破马甲 |

---

## 六、 新增三套高定主题服装 Prompt 档案（`旗袍装` / `泳装` / `婚礼装` · 9 张透明立绘）

> **与涂山三姐妹防撞车设计原则**：涂山三姐妹走**传统/新中式暖色（竹青/绯红/蜜桃 + 中式正红织金凤冠霞帔嫁衣）**；龙宫三姐妹全套坚持**现代轻奢银白冰蓝高定美学 + 西式纯白冰蓝高定婚纱**，在发色、体型、配色与礼服形制上 100% 错位零撞车。  
> 所有新增立绘均使用 `NovelAI Diffusion V5` + `straight_alpha: true`（`832×1216`，`steps=28`，`scale=7.0`，`k_euler_ancestral`，`karras`）原生输出无黑边 RGBA 透明通道。

### 1. 大姐：龙宫青璃（`portraits/ryugu_aori/`）

- **`旗袍装.png`**（现代高定月白银线龙纹真丝长旗袍 + 冰蓝丝绸披帛 · Seed：`620101`）
  ```text
  <AORI_LOCK>, taut silk qipao, deep cleavage keyhole, serene dignified smile, elegant poised stance turned slightly left with one hand adjusting glasses, modern haute couture moonlight pure-white fitted long silk qipao cheongsam with shimmering silver-ice-blue dragon-cloud embroidery, high side slit, translucent ice blue silk capelet stole around elbows, sapphire silver filigree buttons
  ```
- **`泳装.png`**（纯白深V金属环扣奢华连体度假泳衣 + 冰蓝蕾丝透明长罩衫 · Seed：`620102`）
  ```text
  <AORI_LOCK>, deep cleavage, taut swimsuit, warm serene smile with faint shy blush, luxurious high-fashion resort pose with one hand on hip and other lightly touching glasses, minimalist luxury pure white deep-V halter one-piece designer swimsuit with sleek silver metal ring clasp, open sheer pale ice blue translucent silk resort cover-up cardigan flowing around arms
  ```
- **`婚礼装.png`**（西式纯白缎面露肩鱼尾高定婚纱 + 冰蓝水晶绣花 + 蕾丝长头纱与白百合冰蓝玫瑰捧花 · Seed：`620103`）
  ```text
  <AORI_LOCK>, taut bridal bodice, deep cleavage, gentle loving smile with delicate rosy blush, luxurious western haute couture wedding gown, pure white off-shoulder satin mermaid bridal dress with shimmering ice-blue crystal embroidery, sheer flowing white lace bridal veil pinned to neat low bun with silver sapphire comb, long white sheer opera gloves, holding sleek white lily and ice-blue rose bridal bouquet
  ```

### 2. 二姐：龙宫青音（`portraits/ryugu_aone/`）

- **`旗袍装.png`**（冰蓝花卉提花现代蕾丝改良旗袍 + 蓝宝石盘扣 + 珍珠短手套 · Seed：`620201`）
  ```text
  <AONE_LOCK>, taut jacquard qipao, strained fitted bodice, intense loving gaze, sweet gentle smile, subtle yandere aura, slight head tilt leaning gracefully forward with hands clasped near chest, aristocratic pale ice blue and white lace-trimmed modern couture qipao cheongsam dress, delicate white floral lace collar, sapphire jewel frog buttons, sheer white pearl-trimmed short gloves
  ```
- **`泳装.png`**（浅冰蓝荷叶蕾丝蓝宝石系带比基尼 + 半透明纯白轻纱帕雷奥围裙 + 银色身体链 · Seed：`620202`）
  ```text
  <AONE_LOCK>, taut bikini top, deep cleavage, sweet affectionate gaze, gentle smile with soft rosy blush, graceful slight head tilt, hands resting together near waist, elegant pale ice blue and white ruffled lace tie-side luxury bikini swimsuit with small sapphire jewel centerpiece, sheer translucent white silk sarong pareo wrap skirt tied softly at hip, dainty silver body chain
  ```
- **`婚礼装.png`**（西式纯白冰蓝层叠花卉蕾丝束腰公主蓬纱婚纱 + 蓝宝石银冠 + 大教堂头纱 · Seed：`620203`）
  ```text
  <AONE_LOCK>, taut strapless corset bodice, deep cleavage, entrancing tender smile, devoted loving gaze, soft blush, fingers lightly touching cheek, opulent western princess ballgown wedding dress, layered pure white and pale ice blue intricate floral lace bridal gown with fitted crystal corset bodice, delicate silver sapphire tiara crown with translucent cathedral bridal veil, sheer white lace gloves
  ```

### 3. 三妹：龙宫青夜（`portraits/ryugu_aoya/`）

- **`旗袍装.png`**（未来轻奢白蓝露肩时尚短旗袍 + 银色镂空腰封 + 白丝蕾丝过膝袜 + 龙角龙翼 · Seed：`620301`）
  ```text
  <AOYA_LOCK>, deep cleavage, taut short dress, half-closed eyes, playful alluring smirk, slight blush, dynamic S-curve pose angled sideways with one hand on hip and finger near lips, stylish modern cyber-luxury white and icy blue off-shoulder short qipao cheongsam dress, fitted metallic silver hollow corset waist belt, sapphire ribbon accents, sheer white lace thighhighs
  ```
- **`泳装.png`**（白蓝渐变挂脖高叉星芒水晶比基尼 + 敞开超大白透防晒衬衫 + 龙角冰翼 · Seed：`620302`）
  ```text
  <AOYA_LOCK>, deep cleavage, taut bikini, playful teasing smirk, cute rosy blush, dynamic leaning-forward summer pose with finger to lips, glamorous white and gradient icy blue halter-neck high-cut swimsuit bikini with silver crystal star charms, open oversized sheer white translucent beach shirt slipping playfully off shoulders
  ```
- **`婚礼装.png`**（西式前短后长纯白冰蓝星纱燕尾婚纱 + 水晶白龙角头纱发冠 + 白蕾丝婚纱过膝袜 · Seed：`620303`）
  ```text
  <AOYA_LOCK>, deep cleavage, taut bridal corset, radiant playful blushing smile, slight shyness, glamorous S-curve standing pose with one hand on hip, modern western high-low couture wedding dress, pure white and shimmering icy blue starry tulle off-shoulder ruffled mini-front bridal gown with flowing sheer train, crystal bridal veil draped behind sleek white dragon horns tiara headband, white lace bridal thighhighs
  ```

---

## 七、 后续扩图待办灵感（Checklist）

- [x] **全员主题三装扩充**：龙宫青璃 / 青音 / 青夜全部实装 `旗袍装.png`、`泳装.png`、`婚礼装.png`（纯白冰蓝高定西式风格，与涂山新中式红金系零撞车）
- [ ] **大姐青璃**：新增 `卡手破防` 表情差分
- [ ] **二姐青音**：新增 `失焦重女` 表情差分、`雨夜撑伞共行` 事件 CG
- [ ] **三妹青夜**：新增 `居家睡衣.png`（宽松冰蓝衬衫滑肩 + 长直发披肩）、`直播间弹幕刷屏破防` 表情差分
- [ ] **三人合体事件 CG**：新增「星辉海滩假日」「龙宫宅邸年夜饭 / 牌桌团战」宽屏 CG
