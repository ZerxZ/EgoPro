"""检查新工程的项目引用、场景所有权和内容包。只依赖 Python 标准库。"""
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
GAME = ROOT / "apps/game"
PACK = ROOT / "content/projects/starcity"
GUI = ROOT / "modules/egogui/godot"
ROUTE = GAME / "bootstrap/routes.gd"

# 仅 3D 牌桌场景可以装配这些运行时节点，其他页面仍遵循各自的所有权边界。
CAMERA_SCRIPTS = {
    "addons/phantom_camera/scripts/phantom_camera_host/phantom_camera_host.gd",
    "addons/phantom_camera/scripts/phantom_camera/phantom_camera_3d.gd",
    "addons/phantom_camera/scripts/resources/tween_resource.gd",
}

# 以路径标识所有者，禁止把引用切到归档中的同名项目。
EDGES = {
    "apps/game": {"story", "content", "lobby", "duel"},
    "apps/headless": {"duel", "content"},
    "apps/workbench": {"authoring"},
    "modules/authoring": {"contracts", "content", "cards"},
    "modules/content": {"contracts"},
    "modules/cards": {"contracts"},
    "modules/contracts": set(),
    "modules/decks": {"contracts"},
    "modules/duel": {"contracts", "cards"},
    "modules/economy": {"contracts"},
    "modules/lobby": {"contracts", "story", "decks", "profiles"},
    "modules/profiles": {"contracts"},
    "modules/simulation": set(),
    "modules/story": {"world", "cards", "decks", "economy", "profiles"},
    "modules/world": {"contracts", "decks", "economy", "profiles", "simulation"},
    "labs/arch": {"simulation"},
}
ERA = {"EraScript", "EraScript.Generators"}
YGO = {"Core", "Protocol", "NativeApi", "Native", "Server", "WindBot", "AgentBridge"}
ERRORS = []


def upstream(owner):
    if owner in ("modules/cards", "modules/content"):
        names = ERA | ({"EraScript.Runtime"} if owner == "modules/content" else set())
        return {ROOT.parent / "EraScript/src" / n / f"{n}.csproj" for n in names}
    if owner == "modules/duel":
        return {ROOT.parent / "YGOProSharp/legacy" / f"YGOProSharp.{n}" / f"YGOProSharp.{n}.csproj" for n in YGO}
    return set()


def check_projects():
    local = {path for base in ("apps", "modules", "labs", "tests")
             for path in (ROOT / base).glob("*/*.csproj")}
    entries = [item.attrib["Path"].replace("\\", "/") for item in ET.parse(ROOT / "EgoPro.slnx").iter("Project")]
    expected = {p.relative_to(ROOT).as_posix() for p in local}
    if sorted(entries) != sorted(expected):
        ERRORS.append(f"solution entries must each occur once, check {set(entries) ^ expected}")
    owners = {p.parent.relative_to(ROOT).as_posix() for p in local}
    if len(owners) != len(local) or not EDGES.keys() <= owners:
        ERRORS.append(f"expected one project per owner, missing {EDGES.keys() - owners}")
    for path in local:
        owner = path.parent.relative_to(ROOT).as_posix()
        if owner.startswith("tests/"):
            allowed = {p for p in local if p.parent.parent.name in ("apps", "modules")}
        else:
            if owner not in EDGES:
                ERRORS.append(f"undeclared owner {owner}")
            allowed = {p for p in local if p.parent.parent == ROOT / "modules"
                       and p.parent.name in EDGES.get(owner, set())} | upstream(owner)
        tree = ET.parse(path)
        for ref in tree.iter("ProjectReference"):
            target = (path.parent / ref.attrib["Include"].replace("\\", "/")).resolve()
            if target not in allowed or not target.is_file():
                ERRORS.append(f"unexpected or missing dependency {owner} -> {target}")
        if owner != "labs/arch" and any(p.get("Include") == "Arch" for p in tree.iter("PackageReference")):
            ERRORS.append(f"Arch is isolated in labs/arch, found in {owner}")
        if owner.startswith("modules/"):
            for src in path.parent.rglob("*.cs"):
                if not {"obj", "bin"}.intersection(src.parts) and re.search(r"\bGodot[.;]", read(src)):
                    ERRORS.append(f"Godot must stay in the game host: {src}")
    return len(local)


def read(path):
    return path.read_text(encoding="utf-8-sig")


def check_ui():
    routes = re.findall(r'"(\w+)":\s*"([\w/]+)"', read(ROUTE))
    screens = re.search(r"enum Page\s*{([^}]+)}", read(ROOT / "modules/story/Prologue.cs"))
    names = {s.strip().lower() for s in screens[1].split(",")} | {"home", "arena", "duel", "workshop"}
    if sorted(k for k, _ in routes) != sorted(names):
        ERRORS.append("Page and bootstrap/routes.gd are out of sync")
    features = GAME / "features"
    for _, target in routes:
        if not (features / (target + ".tscn")).is_file():
            ERRORS.append(f"missing scene {target}")
    for base in (features, GUI, GAME / "bootstrap"):
        for path in base.rglob("*"):
            if path.suffix not in (".gd", ".tscn"):
                continue
            for ref in re.findall(r'["\x27]res://([^"\x27%]+\.(?:gd|tscn|cs))["\x27]', read(path)):
                if ref.startswith("generated/egogui/"):
                    target = GUI / ref.removeprefix("generated/egogui/")
                    scope = GUI
                elif path == features / "duel/spatial/board_3d.tscn" and ref in CAMERA_SCRIPTS:
                    target = GAME / ref
                    scope = GAME / "addons/phantom_camera/scripts"
                else:
                    target = GAME / ref
                    scope = base / path.relative_to(base).parts[0] if base == features else base
                    if base == GAME / "bootstrap":
                        scope = GAME
                if not target.is_file() or not target.resolve().is_relative_to(scope):
                    ERRORS.append(f"invalid or cross-page dependency {path.name} -> {ref}")
    return len(routes)


def check_cards():
    ids = [p.stem for p in (PACK / "data/cards").rglob("*.erc")]
    if not ids or len(ids) != len(set(ids)) or not all(i.isdecimal() for i in ids):
        ERRORS.append("card declarations must have unique numeric names")
    for kind, found in (
        ("image", {p.stem for p in (PACK / "art/cards").glob("*.png")}),
        ("Lua", {p.stem[1:] for p in (PACK / "scripts/cards").glob("c*.lua")}),
    ):
        if set(ids) != found:
            ERRORS.append(f"{kind} mismatch {set(ids) ^ found}")
    return len(ids)


if __name__ == "__main__":
    projects, pages, cards = check_projects(), check_ui(), check_cards()
    if ERRORS:
        sys.exit("\n".join(ERRORS))
    print(f"EgoPro structure OK / {projects} projects / {pages} pages / {cards} cards")
