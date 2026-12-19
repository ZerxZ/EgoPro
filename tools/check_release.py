"""Verify the exported game, not the editor's intermediate output."""
import argparse
from hashlib import sha256
from pathlib import Path
import struct
import zipfile


ROOT = Path(__file__).resolve().parents[1]
CORES = ROOT.parent / "YGOProSharp/legacy/YGOProSharp.Native/lib"
NOTICES = [ROOT / f for f in ("LICENSE", "COPYING", "THIRD_PARTY_NOTICES.md")]
NOTICES += sorted((ROOT / "notices").glob("*.txt"))


def require(ok, message):
    if not ok:
        raise SystemExit(message)


def pack_entries(path):
    # Standalone unencrypted GDPC v4 (Godot 4.7.2). Do not scan binary strings.
    with path.open("rb") as stream:
        magic, version, _, _, _, flags, _, offset = struct.unpack("<4s5I2Q", stream.read(40))
        require(magic == b"GDPC" and version == 4 and flags == 2, "Unexpected PCK format")
        stream.seek(offset)
        count, = struct.unpack("<I", stream.read(4))
        for _ in range(count):
            size, = struct.unpack("<I", stream.read(4))
            require(0 < size < 4096, "Invalid PCK path")
            yield stream.read(size).rstrip(b"\0").decode()
            stream.seek(36, 1)  # relative offset, size, MD5, flags


def inspect(names):
    blocked = {"legacy", "saves", "profiles", "decks", "dialogs", "runtimes", ".external",
               "external_data", "checks", "dataeditory", "byod_pack"}
    for name in names:
        parts = name.lower().split("/")
        # These are the game's UI scenes and ERC recipes, not user data.
        if parts[0] == "features" or parts[:2] in (["generated", "egogui"], ["generated", "starcity"]):
            parts = [p for p in parts if p not in {"decks", "profiles"}]
        require(not blocked.intersection(parts) and not name.lower().endswith((
            ".cdb", ".ydk", ".ypk", ".pdb", ".jks", ".keystore", ".pfx", ".key", ".pem",
            "export_credentials.cfg", "override.cfg", "harbor_dock.png")), f"Excluded file: {name}")
    require("project.binary" in names and "generated/mods/ryugu_sisters/mod.ers" in names,
            "Missing scene index or bundled Mod")
    city = ROOT / "content/projects/starcity"
    scripts = {f"generated/starcity/{p.relative_to(city).as_posix()}"
               for p in (city / "scripts/cards").rglob("*.lua")}
    require(scripts and scripts == {n for n in names if n.endswith(".lua")}, "Unexpected Lua files")


def windows(folder):
    data = folder / "data_EgoPro.Game_windows_x86_64"
    for file in ("EgoPro.Game.exe", "EgoPro.Game.pck"):
        require((folder / file).stat().st_size > 0, f"Empty {file}")
    for source in NOTICES:
        require((folder / source.relative_to(ROOT)).read_bytes() == source.read_bytes(),
                f"Stale notice: {source.name}")
    require((data / "ocgcore.dll").read_bytes() == (CORES / "win-x64/ocgcore.dll").read_bytes(),
            "Windows OCGCore mismatch")
    for lib in ("EgoPro.Game.dll", "YGOProSharp.WindBot.dll", "e_sqlite3.dll", "coreclr.dll"):
        require((data / lib).is_file(), f"Missing {lib}")
    require(all(p.is_file() and p.suffix in {".dll", ".exe", ".json"} for p in data.iterdir()),
            "Unexpected files or subdirectories in Windows runtime")
    inspect(set(pack_entries(folder / "EgoPro.Game.pck")))
    print("Windows x64 PCK, runtime and notices OK")


def android(path):
    with zipfile.ZipFile(path) as apk:
        names = {n.removeprefix("assets/") for n in apk.namelist() if not n.endswith("/")}
        inspect(names)
        for source in NOTICES:
            require(apk.read("assets/generated/legal/" + source.name) == source.read_bytes(),
                    f"Stale notice: {source.name}")
        prefix = "lib/arm64-v8a/"
        require(all(n.startswith(prefix) for n in names if n.startswith("lib/")), "Wrong APK ABI")
        for lib in ("libocgcore.so", "libe_sqlite3.so", "libgodot_android.so"):
            with apk.open(prefix + lib) as f:
                require(f.read(4) == b"\x7fELF", f"Not ELF: {lib}")
                f.seek(18)
                require(f.read(2) == b"\xb7\x00", f"Not arm64: {lib}")
        core = apk.read(prefix + "libocgcore.so")
        source = (CORES / "android-arm64/libocgcore.so").read_bytes()
        require(core == source, f"Android OCGCore mismatch: APK {sha256(core).hexdigest()}, "
                f"source {sha256(source).hexdigest()}")
        require(not any(n.split("/")[-1].lower() in {"ocgcore.dll", "e_sqlite3.dll"} for n in names),
                "Windows library in APK")
        for lib in ("EgoPro.Game.dll", "YGOProSharp.WindBot.dll"):
            require(any(n.endswith("/" + lib) for n in names), f"Missing {lib}")
    print("Android arm64-v8a runtime and notices OK")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--windows", type=Path)
    parser.add_argument("--android", type=Path)
    args = parser.parse_args()
    require(args.windows or args.android, "Specify --windows FOLDER or --android APK")
    if args.windows:
        windows(args.windows)
    if args.android:
        android(args.android)
