# 卡店开包与回看

在卡店的「采购回收」选中补充包，可以整件入库，也可以选择买入后立即拆包。当前默认提供单包与十连。原有「批量开包」工具仍按原来的建议数量工作。购买只消耗游戏内 DP。

查阅 YGOPro 本地发行清单、商品收录和年度杂项，请打开卡店的[发行年表](SHOP_RELEASE_BROWSER.md)。

- **购买前** 核对包数、张数、每包末位的最低稀有度、总额和预计结余。库存或 DP 不够时，新的确认入口会拒绝整笔报价。取消不消耗 DP，也不会抽取卡片。
- **已持有的密封包** 在「商品库存」拆封，只扣密封库存，不再次付款。进货、上架、送礼和拆散预组不会产生开包收据。
- **逐张浏览** 点卡面或向左滑动查看下一张，向右滑动回看上一张。键盘左右键和手柄肩键也可翻页。稀有度和光效都取自实际结果，减少动态效果设置会关闭扫光。
- **查看全部** 保留包序、包内顺序和每一张重复卡。可以切换「同卡汇总」，按卡号和稀有度分别列出本次获得量与当前散卡库存。点行查看卡号、开包时估价、当时的入库前后数量和当前卡库说明。若有在售预组收录该卡，可定位到含该卡最多的一件商品，购入需要单独操作。
- **离开后** 在「采购回收」或「商品库存」点击「开包记录」查看最近一笔。选择「重新逐张看」从第一张重放。已翻到的位置只在本次浏览期间保留。库存和卡灵不会重复发放。

## 记录和存档

[收据模型](../backend/EgoPro.Backend/ShopPackReceipt.cs) 作为可选字段随卡店状态保存，兼容缺少该字段的旧档。自购、库存拆包和实际开出的任务奖励包共享一笔最近记录。没有卡池时转入补货的奖励、额外赠送的单卡和 DP 奖励不会变成抽卡条目。更换角色后只显示该档案中的记录。若要恢复整个故事进度，仍按游戏原有流程保存世界存档。

发卡时记录的卡名、卡号、罕贵度、估价和结算余额不会被之后的商品或卡库改动覆盖。卡图、效果说明、当前散卡库存与预组收录从当前挂载重新查询。散卡口径不含上架和密封品，「入库前无库存」只描述这一张入库时的情况，不表示历史上从未拥有。缺图时使用程序化编号牌，卡图不写入存档。

[单次报价](../backend/EgoPro.Backend/PlayerCardShopService.PackPurchase.cs) 在商店锁内复核实际数量与价格。报价在确认、取消、后续拆包、换档和重载后失效。自购和库存拆包会先在副本中扣款、扣货和发放，再将卡店存档同目录写完替换。写盘失败保留旧状态和收据，不触发卡灵。剧情和任务奖励继续沿用原有世界结算逻辑，未提供跨多个存档文件的原子事务。

[抽取](../backend/EgoPro.Backend/PlayerCardShopService.PackDraw.cs) 沿用当前项目的卡池与保底规则。[只读回看](../backend/EgoPro.Backend/PlayerCardShopService.PackReceipt.cs) 不调用抽取接口。商品、规则和文字分别位于 [card_shop.erc](../data/shop/card_shop.erc)、[stock.ers](../scripts/shop/stock.ers) 和 [pack_receipts.erc](../data/text/shop/pack_receipts.erc)。当前直接购买按钮读取 `shop_purchase_batch_limit`，旧版鉴赏台的建议数量读取 `shop_purchase_batch_size`。发行年表的收录表不提供抽取概率。

## 验证

```powershell
dotnet test backend/EgoPro.Backend.Tests/EgoPro.Backend.Tests.csproj --filter FullyQualifiedName~PackReceiptTests
./tools/test_ui.ps1 -Godot <Godot.NET路径> -Cases pack_receipt_smoke,world_ui_smoke -Rendered
```

[专项测试](../tools/pack_receipt_smoke.gd) 需要脚本创建的隔离工作区，覆盖触摸与模拟鼠标组合、取消、十连、两种汇总、卡片详情、横竖屏和关店重进。若设置环境变量 `EGOPRO_CAPTURE_PACK=1`，渲染测试会将截图保存在本机忽略目录 `.external/egopro-skill-ui/`。挂载的卡图可能出现在截图中，请勿将截图加入发行物。
