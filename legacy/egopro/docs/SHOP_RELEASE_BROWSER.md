# 卡店发行年表

在游戏内打开卡店，选择第五个入口「发行年表」。默认定位到已加载资料中的最早年份。年表按本地清单提供离线查阅，不改变故事日期、世界卡池、库存、禁限表或任何决斗者存档。 [发行目录规划](OCG_RELEASE_CATALOG.md) 中的历史进货、学院年代赛、区域校订和套装还原仍待实现。

## 接入资料

选择以下任一种来源。

- 在已挂载的 YGOPro 卡库根目录内保留原来的 `pack/`。只有其他客户端的 `pack.db` 时，请另行挂载带有 `pack/*.ydk` 的资料源。
- 在当前项目与 `egopro.project.json` 同级创建 `pack/`，放入有使用权限的清单。改动后回到年表点「重新读取」。不必复制已经挂载的数据。

例如，创建 `pack/2001-02-04 航灯纪念包.ydk`，使用如下原创示例。每行一个十进制正整数，行首 `#` 为注释。不会按主卡组、额外卡组或副卡组切分。

```text
#created by local author
90027011
90027012
90027011
```

[清单解析](../backend/EgoPro.Backend/ShopReleases/ReleaseFile.cs) 会保留以上三个条目，包括同卡第二次出现的位置。文件名完整日期须为有效的 `YYYY-MM-DD`，与标题之间可用空格、短横线或下划线。仅有年度的文件须命名为 `YYYY-misc.ydk`。这类条目排在本年度有日期的资料之后，不补写月日。标题含 `-EN` 的资料保留原名并提示核对地区。文件中的日期和地区线索未做官方校订。

## 查找与核对

点击当前年份展开年份表，也能逐年切换。选择「全部年份」可跨年检索。输入商品名、发行日、卡号或当前卡库中的卡名，按回车可立即应用。只匹配卡片时，选中清单默认翻到首个匹配项所在页，匹配行有高亮，仍可查看完整顺序。缺卡名时保留卡号并提示未载入。

每页最多显示 24 份清单及所选清单中的 40 个条目。来源标记区分当前项目与各挂载目录。同名文件不跨目录去重，重叠挂载同一路径只读一次。顶部统计的条目总数包含重复，独立卡号数按卡号去重。清单不代表实际每包封入数量、稀有度、概率或完整预组内容。该入口不提供购买、发卡或导入牌组。

## 边界与验收

- [后台读取](../backend/EgoPro.Backend/ShopReleases/DuelBackendService.ShopReleases.cs) 仅在首次打开与主动刷新时启动。筛选使用当前服务内的只读快照。仅扫描 `pack` 第一层的 `.ydk`，不跟随清单或 `pack` 目录的符号链接，不访问网络、压缩包和 SQLite。
- [读取上限](../backend/EgoPro.Backend/ShopReleases/ShopReleaseCatalog.cs) 为每个文件 256 KiB、4,096 个卡号，单次扫描最多检查 4,096 份文件、收录 250,000 个条目。到达上限时显示提示。空文件、错误日期、非正整数、过大的清单、含 `#main`、`#extra` 或 `!side` 的牌组文件整份跳过。
- [后端测试](../backend/EgoPro.Backend.Tests/ShopReleaseCatalogTests.cs) 使用原创卡号，验证同名文件、年度、闰日、地区提示、未知卡号、重复、非法内容与跨页查询。[卡店场景测试](../tools/pack_receipt_smoke.gd) 在独立工作区写入两份原创清单，验证重读、选年、查找、回到卡店和余额不变。
- 本机只读挂载样本实测为 438 份文件、14,549 条记录、14,401 个独立卡号。1999 年共 19 份，其中 1 份年度杂项。实测仅描述该挂载版本，不作为自动测试的固定预期。源码、测试和发行包均不附带这份外部数据。

```powershell
dotnet test backend/EgoPro.Backend.Tests/EgoPro.Backend.Tests.csproj --filter FullyQualifiedName~ShopReleaseCatalogTests
./tools/test_ui.ps1 -Godot <Godot.NET路径> -Cases pack_receipt_smoke -Rendered
```
