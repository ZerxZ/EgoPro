"""只读抽取本机 MDPro3 简中卡库的显示字段。此工具不装载脚本，不向游戏注册卡片。"""
import argparse
import contextlib
import json
import os
from pathlib import Path
import re
import sqlite3
import subprocess
import uuid

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[1]
FRAMES = {
    0x2: "spell", 0x4: "trap", 0x4000000: "link", 0x800000: "rank",
    0x2000: "synchro", 0x40: "fusion", 0x80: "ritual", 0x10: "normal",
}
QUERY = """SELECT d.id,t.name,t.desc,d.type,d.level,d.race,d.attribute,d.atk,d.def
           FROM datas d JOIN texts t ON d.id=t.id WHERE d.id=?"""
BULLET = re.compile(r"(?m)^[①-⑯]\s*[：:]?\s*")


def system_labels(path):
    labels = {}
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        if line.startswith("!system "):
            parts = line.split(maxsplit=2)
            if len(parts) == 3 and parts[1].isdigit():
                labels[int(parts[1])] = parts[2]
    return labels


def traits(kind, race, labels):
    if kind & 6:
        subtype = next((bit for bit in range(16, 21) if kind & (1 << bit)), 4)
        return labels[1050 + subtype] + labels[1051 if kind & 2 else 1052]
    tags = [labels[1019 + race.bit_length()] + "族"] if race else []
    tags.extend(labels[1050 + bit] for bit in (6, 7, 13, 23, 26, 24, 12, 4, 5) if kind & (1 << bit))
    return "／".join(tags)


def sections(description, kind):
    # 沿用文件内已有的段落与序号，只为试排拆行，不从卡文推断规则。
    description = description.replace("\r", "").strip()
    pendulum = ""
    if kind & 0x1000000:
        paragraphs = re.split(r"(?m)^【怪兽(?:效果)?】\s*", description, maxsplit=1)
        if len(paragraphs) == 2:
            pendulum = paragraphs[0].partition("\n")[2].strip()
            description = paragraphs[1]
    header, *effects = BULLET.split(description)
    notes = header.strip().splitlines()
    material = notes.pop(0) if notes and kind & 0x4802040 else ""
    if not effects and not material:
        effects, notes = [description], []
    return material, "\n".join(notes), [entry.strip() for entry in effects], pendulum


def snapshot(db, labels, folder, code, credit):
    row = db.execute(QUERY, (code,)).fetchone()
    if not row:
        raise ValueError(f"本地卡库找不到 {code}")
    _, name, desc, kind, packed, race, attr, attack, defense = row
    frame = next((style for flag, style in FRAMES.items() if kind & flag), "monster")
    material, note, lines, pendulum = sections(desc, kind)
    art = next((folder / f"{code}.{ext}" for ext in ("jpg", "png", "webp")
                if (folder / f"{code}.{ext}").is_file()), None)
    if not art or not art.resolve().is_relative_to(folder.resolve()):
        raise FileNotFoundError(f"缺少本地画稿 Picture/Art/{code}")
    mark = {"spell": "魔", "trap": "陷"}.get(frame, labels.get(1009 + attr.bit_length(), ""))
    return dict(id=code, name=name, frame=frame, level=packed & 255, attribute=attr, attribute_text=mark,
                class_text=traits(kind, race, labels), atk=attack, **{"def": 0 if frame == "link" else defense},
                link_markers=defense if frame == "link" else 0, quick=bool(kind & 0x10000),
                pendulum=bool(kind & 0x1000000), left_scale=packed >> 24 & 255, right_scale=packed >> 16 & 255,
                pendulum_effect=pendulum, pendulum_index=len(lines), materials=material, restriction=note,
                printed=lines, credit=credit, source=art.resolve().as_posix(),
                numbered=bool(BULLET.search(desc)), source_text=desc.replace("\r", "").strip())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path, help="本机 MDPro3 根目录")
    parser.add_argument("cards", type=int, nargs="+", help="要查看的卡号")
    parser.add_argument("--godot", required=True, help="Godot .NET 控制台程序")
    parser.add_argument("--credit", default="", help="已核实的本地素材署名。不推测收录号。")
    args = parser.parse_args()
    locale = args.folder.resolve() / "Data/locales/zh-CN"
    labels = system_labels(locale / "strings.conf")
    uri = (locale / "cards.cdb").as_uri() + "?mode=ro&immutable=1"
    with contextlib.closing(sqlite3.connect(uri, uri=True)) as db:
        db.execute("PRAGMA query_only=ON")
        db.execute("PRAGMA trusted_schema=OFF")
        cards = [snapshot(db, labels, args.folder / "Picture/Art", code, args.credit) for code in args.cards]
    output = PROJECT / "build" / ("preview-" + uuid.uuid4().hex)
    output.mkdir(parents=True)
    env = dict(os.environ, EGOPRO_GAME_SLOTS=str(output / "slots"))
    print(output, flush=True)
    # 每组只有三张，快照通过进程环境传递，无须复制卡库、卡图或临时清单。
    for start in range(0, len(cards), 3):
        data = cards[start:start+3]
        env["EGOPRO_LOCAL_PREVIEW"] = json.dumps(data, ensure_ascii=False)
        subprocess.run([args.godot, "--path", str(PROJECT / "apps/game"), "--resolution", "1600x900",
                        "--audio-driver", "Dummy", "--script", str(HERE / "compare.gd"), "--quit-after", "400",
                        "--", str(output), str(start // 3)], check=True, env=env)
        for card in data:
            if not (output / f"{card['id']}.png").is_file():
                raise RuntimeError(f"未完成卡片试排 {card['id']}")


if __name__ == "__main__":
    main()
