# EgoPro 的 NAI 5 制图工具

在仓库根执行 [nai5.py](../nai5.py)。Python 3.11 可离线列出规格、预览提示词和检查 PNG。出图时优先使用当前 Python 里的 `novelai-image-mcp`，找不到时自动查 `uv tool dir` 下已有的环境。已在 Windows 用 0.9.0 验证。工具不安装依赖，不改系统环境，联网时从进程环境读取 `NOVELAI_TOKEN`。密钥不要写入提示词、命令参数或项目文件。

## 常用命令

```powershell
python -X utf8 tools/nai5.py list
python -X utf8 tools/nai5.py make full ryugu_aori --actor ryugu_aori
python -X utf8 tools/nai5.py make portrait guest_lan --prompt "1girl, adult librarian, round glasses, blue coat" --seed 321
python -X utf8 tools/nai5.py make card clock_dragon --prompt "a clockwork dragon flying above a flooded city"
python -X utf8 tools/nai5.py make bg station --prompt "harbor station, morning sunlight"
python -X utf8 tools/nai5.py check full build/nai5/ryugu_aori_full_1123152692.png
```

以上命令都离线运行。先用 `status` 查询小图能量。确认参数后，在对应的 `make` 命令最后加 `--generate`，一次生成一张。

```powershell
python -X utf8 tools/nai5.py status
python -X utf8 tools/nai5.py make full ryugu_aori --actor ryugu_aori --generate
```

- `--actor`、`--prompt` 和 `--file` 三选一。文件须为 UTF-8 纯文本，只放主体描述。可用 `--avoid` 追加负面词。自定义主体需写明人数、外观、服装、姿势，场景类写明地点、时间和光线。
- 龙宫人物支持 `ryugu_aori`、`ryugu_aone`、`ryugu_aoya`。人物默认种子复用已选全身图版本。手写提示词不指定种子时会随机选择。若要沿用预览参数，把显示的种子填入 `--seed`。
- 结果与参数记录存入 `build/nai5/<名称>_<规格>_<种子>.png` 与同名 `.txt`。已有图片或同名参数记录会在联网前停止，不覆盖，不自动重试。检查通过后，将选中的透明立绘转成 WebP 再放入内容包。不要把草图或参数记录随游戏分发。
- 每次请求前检查订阅返回的 `usage.percent`。仅在有效 Opus、读数明确、非负且剩余 **大于 55%** 时提交，为保留一半能量多留五个百分点。不按 Anlas 余额推算，不切换其他模型。服务端读数为整百分比，多次出图可能显示同一个数。工具无法阻止其他客户端同时使用能量。

## 同姿势表情

先选定一张有权用于生成的 832 × 1216 透明近景立绘。以左上角为原点，按像素给出椭圆中心 X、Y 和半宽、半高（各 8 至 180），可重复传入 `--region`。以下示例只离线检查参数。

```powershell
python -X utf8 tools/nai5.py make portrait shiori_smile --seed 35819014 --prompt "1girl, adult woman, midnight blue hair, silver oval glasses, closed eyes, happy smile" --portrait build/nai5/shiori_portrait_90311027.png --region 363 260 113 99
```

加 `--generate` 时会把整张原图和蒙版提交给 NAI 5 局部重绘。已有立绘沿用原边距，避免移动身体。候选图通过检查后，观察眼镜、睫毛、眉毛和唇角。用[表情合成脚本](portrait_layer.ps1)只取五官内侧，避开重绘边缘。下例保留白栞原来的嘴形，微笑只动眼睛。

```powershell
./tools/nai/portrait_layer.ps1 -Source build/nai5/shiori_portrait_90311027.png -Candidate build/nai5/shiori_smile_portrait_35819014.png -Target build/nai5/shiori_smile_preview.png -Regions '315,254,31,20;400,234,36,26'
```

不同姿势需要重新量取坐标。合成时可用 `-Light` 在 −30 到 30 之间微调明度。输出不会覆盖旧图。保留原始立绘、候选和生成记录在本地。用[剧情实机检查](../../docs/TESTING.md)的 `03-cast` 和 `03-pair` 核对单人和双人表现。

将 `-FaceOnly` 追加到合成命令，可单独导出与原图同尺寸的透明面部差分。这类 `<表情>.face.png` 只作本地制图中间文件，不放入游戏。每个椭圆允许第五个整数指定混合比例（1 至 100），适合淡化脸红。组合多张候选时，`-Accents` 接受含 `Candidate`、`Regions` 和 `Light` 的哈希表数组，按序叠入同一角色的眉眼或嘴形。

用[剧情表情表](../../modules/content/README.md#剧情表情)核对文件名。先对照普通表情检查镜框、刘海和泪痣，再进剧情看第一帧和过渡结束时的姿势。

## 交付透明 WebP 立绘

每个表情交付一张完整的透明立绘。用 [Godot 离线转换脚本](portrait_webp.gd)处理单个 PNG 或同一造型的目录。以下示例在仓库根执行，`$editor` 指向 Godot 4.7.2 .NET 控制台程序。

```powershell
$script = (Resolve-Path tools/nai/portrait_webp.gd).Path
$source = (Resolve-Path build/nai5/shiori_smile_preview.png).Path
$output = Join-Path $PWD 'build/nai5/webp/shiori'
& $editor --headless --path apps/game --script $script -- 0.90 $source $output
```

质量参数在 0 到 1 之间，不含 0。当前立绘用 0.90 压缩颜色。脚本解码后逐像素验证透明度，拒绝覆盖已存在的目标。输入旧的 `<表情>.face.png` 时会离线合成完整人物，默认用同目录 `normal.png`，也可在输出目录参数后追加原始底图的绝对路径。

核对后将成品按表情键命名，如 `art/actors/shiori/default/smile.webp`。通用普通立绘可放在 `art/scenes/<立绘 ID>.webp`。保留 PNG 母版以便日后调整，避免多次有损编码。[构建步骤](../../apps/game/Resources.targets)在首次导入时为立绘预置[纹理压缩参数](portrait.import.in)。

## 素材规格

| 参数 | 画布 | 透明 | 取景与用途 |
|---|---|---|---|
| `full` | 832 × 1216 | 是 | 从头到鞋。怪兽卡的全身图与带效果版共用，按比例放入画窗 |
| `portrait` | 832 × 1216 | 是 | 大厅、对话的近景立绘，允许下缘截到腿部 |
| `card` | 896 × 896 | 否 | 方形卡画，不含卡名、星、卡文、边框、版权与编号。由游戏排版 |
| `cg` | 1216 × 832 | 否 | 事件插画。人物和关键道具避开下方对话区 |
| `bg` | 1024 × 576 | 否 | 16∶9 环境背景，主体及地平线避开两边和底部操作区 |
| `icon` | 512 × 512 | 是 | 单一图形，轮廓清楚，居中留边 |

[共用参数](presets.py)锁定 NAI 5、28 步、CFG 7、Euler Ancestral、Karras、CFG Rescale 0。单张不超过 832 × 1216 的像素数。透明图使用 straight_alpha。以上为制图标准，既有其他尺寸素材不受运行时强制缩放。

[人物框](ryugu.py)从[旧版美术档案](../../legacy/egopro/mods/ryugu_sisters/ART_PROMPTS.md)提取共用画风、脸部特征和日常衣装，完整站姿与半身取景分开。先固定共用画风，再改个人描述。青璃保留银框眼镜与低盘发，青音保留双眼可见的波浪发和领结，青夜保留单眼刘海与精装书。不要把三个人的衣装、发型或饰品混入共用提示词。

[检查器](inspect_png.py)只读 PNG。透明图要求非交错 RGBA8，按透明度大于等于 64 的像素测边。全身和图标四边至少留 6 像素，近景只检查头顶。贴边时保留候选图并返回非零退出码。检查通过后仍需目视核对五官、手指、鞋底和左右饰品，确认游戏内没有背景盖住人物。查看[龙宫包接入示例](../../content/mods/ryugu_sisters/README.md)。
