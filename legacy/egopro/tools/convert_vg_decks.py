"""把已解压的 YgoMaster VG & TCG Decks 转为本地 YDK，保留原目录及张数。"""

import argparse
import csv
import json
import sqlite3
import tempfile
from collections import defaultdict
from contextlib import closing
from pathlib import Path


def load_candidates(mapping: Path) -> dict[int, list[int]]:
    candidates = defaultdict(list)
    for line in mapping.read_text(encoding="utf-8-sig").splitlines():
        if line.strip():
            code, md_id = map(int, line.split())
            if code <= 0 or md_id <= 0:
                raise ValueError(f"非正卡号 {line}")
            if code not in candidates[md_id]:
                candidates[md_id].append(code)
    return candidates


def resolve(md_id: int, candidates: list[int], aliases: dict[int, int]) -> int:
    available = [code for code in candidates if code in aliases]
    if not available:
        raise ValueError(f"MD {md_id} 在映射或卡库中没有候选")
    if len({aliases[code] or code for code in available}) != 1:
        raise ValueError(f"MD {md_id} 候选跨越多个卡片组 {available}")
    # 仅从确有映射的印次中选。优先本体，其次按 YdkIds.txt 的顺序。
    return next((code for code in available if not aliases[code]), available[0])


def read_deck(path: Path) -> list[list[int]]:
    source = path.read_text(encoding="utf-8-sig").strip()
    obj, end = json.JSONDecoder().raw_decode(source)
    for line in source[end:].splitlines():
        if line.strip() and not line.lstrip().startswith("//"):
            raise ValueError(f"{path} 末尾含非注释数据")
    sections = [obj[key]["ids"] for key in ("m", "e", "s")]
    for ids in sections:
        if not isinstance(ids, list) or any(type(i) is not int or i <= 0 for i in ids):
            raise ValueError(f"{path} 卡号列表无效")
    return sections


def convert(source: Path, mapping: Path, database: Path, output: Path) -> None:
    if output.exists() or output.resolve().is_relative_to(source.resolve()):
        raise ValueError("请选择输入目录之外、尚不存在的输出目录")
    files = sorted(source.rglob("*.json"))
    if not files:
        raise ValueError("未找到牌组 JSON")
    candidates = load_candidates(mapping)
    with closing(sqlite3.connect(database.resolve().as_uri() + "?mode=ro", uri=True)) as db:
        aliases = dict(db.execute("SELECT id, alias FROM datas"))

    chosen = {}
    rows = []
    output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=output.parent) as temp:
        root = Path(temp) / "result"
        for path in files:
            relative = path.relative_to(source).with_suffix(".ydk")
            dest = root / "decks" / relative
            dest.parent.mkdir(parents=True, exist_ok=True)
            lines = []
            sections = read_deck(path)
            for header, ids in zip(("#main", "#extra", "!side"), sections, strict=True):
                lines.append(header)
                for md_id in ids:
                    if md_id not in chosen:
                        chosen[md_id] = resolve(md_id, candidates[md_id], aliases)
                    lines.append(str(chosen[md_id]))
            with dest.open("x", encoding="ascii", newline="\n") as file:
                file.write("\n".join(lines) + "\n")
            main, extra, side = map(len, sections)
            regular = 40 <= main <= 60 and extra <= 15 and side <= 15
            rows.append((relative.as_posix(), main, extra, side, int(regular)))

        with (root / "decks.csv").open("w", newline="", encoding="utf-8-sig") as file:
            writer = csv.writer(file)
            writer.writerow(("path", "main", "extra", "side", "size_40_60_15_15"))
            writer.writerows(rows)
        with (root / "mapping.csv").open("w", newline="", encoding="utf-8-sig") as file:
            writer = csv.writer(file)
            writer.writerow(("md_id", "ydk", "alias", "available_candidates"))
            for md_id, chosen_code in sorted(chosen.items()):
                available = " ".join(str(c) for c in candidates[md_id] if c in aliases)
                writer.writerow((md_id, chosen_code, aliases[chosen_code], available))
        root.rename(output)
    print(f"{len(rows)} 份 YDK，{len(chosen)} 个 MD 卡号，符合示例张数范围 {sum(row[-1] for row in rows)} 份")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ("source", "mapping", "database", "output"):
        parser.add_argument(key, type=Path)
    args = parser.parse_args()
    convert(args.source, args.mapping, args.database, args.output)
