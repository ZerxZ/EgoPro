"""仅供 verify 的隔离工坊流程使用，卡文和图片均属于项目。"""
from pathlib import Path
import re
import sqlite3
import sys

root = Path(__file__).resolve().parents[1]
scratch = Path(sys.argv[1]).resolve(strict=True)
if (scratch.name != "scratch" or scratch.parent.parent != root / "build"
        or not re.fullmatch(r"(run|check)-[0-9a-f]{32}", scratch.parent.name)):
    raise SystemExit("Expected an isolated verification folder")

folder = scratch / "catalog"
folder.mkdir()
(folder / "pics").mkdir()
cards = [
    ("苍雷战骑 雷欧 · 破晓", 0x21, 6, 2400, 1600, 32, 16,
     "这个卡名的①②效果每回合各能使用1次。\n\n① 自己场上有表侧表示怪兽的场合，自己主要阶段可以从手牌特殊召唤这张卡。"
     "\n\n② 这张卡特殊召唤成功的场合，可以使对方场上1只表侧表示怪兽的攻击力直到回合结束时下降600。"),
    ("星光魔导士 艾莉娅", 0x21, 5, 2000, 1000, 2, 16, "自己场上的魔法师族怪兽的攻击力上升300。"),
    ("夜幕占星师 塞蕾娜", 0x21, 4, 1900, 900, 2, 32, "自己的结束阶段，可以确认自己卡组最上面的卡。"),
    ("棱镜剑士 诺亚", 0x21, 4, 1800, 1200, 1, 16, "这张卡攻击守备表示怪兽的场合，给予贯穿伤害。"),
    ("疾风侦察机 隼影", 0x21, 4, 1500, 1100, 32, 8, "这张卡可以直接攻击。"),
    ("方晶重盾卫 塔罗斯", 0x21, 4, 1100, 2000, 32, 1, "这张卡1回合只有1次不会被战斗破坏。"),
    ("棱镜增幅矩阵", 0x10002, 0, 0, 0, 0, 0, "以自己场上1只表侧表示怪兽为对象才能发动。那只怪兽的攻击力上升500。"),
    ("星辉结界", 0x20004, 0, 0, 0, 0, 0, "自己受到的战斗伤害变成一半。"),
]
with sqlite3.connect(folder / "cards.cdb") as db:
    db.execute("CREATE TABLE datas(id INTEGER PRIMARY KEY,ot,alias,setcode,type,level,race,attribute,atk,def)")
    db.execute("CREATE TABLE texts(id INTEGER PRIMARY KEY,name,desc)")
    for i, (name, kind, lv, atk, defense, race, attr, effect) in enumerate(cards):
        code = 90079999 - i
        db.execute("INSERT INTO datas VALUES(?,4,0,0,?,?,?,?,?,?)", (code,kind,lv,race,attr,atk,defense))
        db.execute("INSERT INTO texts VALUES(?,?,?)", (code,name,effect))
    spells = [
        ("逆时法则裁断","以对方场上1只表侧攻击表示怪兽为对象才能发动。那只怪兽除外。"),
        ("星咏共鸣咏叹调","从卡组把1只4星以下的「星咏」怪兽加入手牌。"),
        ("Ego·箱庭展开","支付600基本分才能发动。自己抽2张。"),
        ("星光咖啡特调","自己回复500基本分，那之后抽1张。"),
        ("灵动魔导回旋","以对方场上1只表侧表示怪兽为对象才能发动。那只怪兽回到持有者手牌。"),
        ("星钢合体指令 · 全域武装","从卡组把1只4星以下的「星钢」调整加入手牌。"),
    ]
    for i in range(54 if "--art" in sys.argv else 10):
        db.execute("INSERT INTO datas VALUES(?,4,0,0,2,0,0,0,0,0)", (90079000+i,))
        name, effect = spells[i] if i < len(spells) else (f"星辉信标 {i+1}", "抽1张卡。")
        db.execute("INSERT INTO texts VALUES(?,?,?)", (90079000+i,name,effect))
db.close()
if "--order" in sys.argv:
    # 仅在隔离目录展示自有的三卡封面，以不同分区配比检查客户端配方。
    decks = folder / "WindBot" / "Decks"
    decks.mkdir(parents=True)
    titles = ["苍雷战骑 · 雷光突袭", "星辉巡游 · 夜幕双星", "棱镜剑士 · 折光之阵", "疾风侦察 · 逐风航路", "方晶重盾 · 守望星城"]
    ids = [90079999-i for i in range(6)] + [90079000+i for i in range(10)]
    for i, title in enumerate(titles):
        order = ids[i:] + ids[:i]
        main = (order * 3)[:40+i]
        lines = ["#main", *map(str, main), "#extra", "!side", *map(str, order[12+i:])]
        (decks / (title + ".ydk")).write_text("\n".join(lines)+"\n", encoding="utf-8")
        if "--library" in sys.argv and i in (0, 2, 4):
            # 三个客户端的普通目录。刻意与公共预组同名同构筑，验证来源和选择不串位。
            relative = {0: "Games/MDPro3/Deck", 2: "deck", 4: "Games/YGOPro2/deck"}[i]
            location = folder / relative
            location.mkdir(parents=True)
            (location / (title + ".ydk")).write_text("\n".join(lines)+"\n", encoding="utf-8")
            if i == 2:
                # 主卡数量合规，故意把效果怪兽放进额外。备战应保留牌盒并指出分区问题。
                invalid = [*lines[:lines.index("#extra")], "#extra", str(order[-1]), "!side"]
                (location / "星轨演习 · 待调整.ydk").write_text("\n".join(invalid)+"\n", encoding="utf-8")
    # 同号异文，无插图。优先时应从较低顺位的库补图。
    (folder / "扩展").mkdir()
    with sqlite3.connect(folder / "扩展" / "星轨校订.cdb") as patch:
        patch.execute("CREATE TABLE datas(id INTEGER PRIMARY KEY,ot,alias,setcode,type,level,race,attribute,atk,def)")
        patch.execute("CREATE TABLE texts(id INTEGER PRIMARY KEY,name,desc)")
        patch.execute("INSERT INTO datas VALUES(90079999,4,0,0,33,6,32,16,2400,1600)")
        patch.execute("INSERT INTO texts VALUES(90079999,'苍雷战骑 雷欧 · 破晓','校订版卡文')")
    patch.close()
    # 三种非默认安装位置。YGOPro 直接用上方的 cards.cdb 与 pics。
    for location, count in (("MDPro3/Data/locales/zh-CN", 5), ("YGOPro2/cdb", 9)):
        target = folder / "Games" / location
        target.mkdir(parents=True)
        with sqlite3.connect(target / "cards.cdb") as client:
            client.execute("ATTACH DATABASE ? AS sample", (str(folder / "cards.cdb"),))
            client.execute("CREATE TABLE datas AS SELECT * FROM sample.datas ORDER BY id LIMIT ?", (count,))
            client.execute("CREATE TABLE texts AS SELECT * FROM sample.texts WHERE id IN (SELECT id FROM datas)")
        client.close()
