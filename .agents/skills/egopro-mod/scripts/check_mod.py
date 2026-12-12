"""Use the local .NET 10 backend to probe one Mod in a disposable workspace."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mod", type=Path, help="directory containing mod.json")
    parser.add_argument("--scene", default="", help="vn_scene ID, e.g. npc.signal_post_yu")
    parser.add_argument("--choice", action="append", default=[], help="one choice ID per prompt, in order")
    parser.add_argument("--locale", default="zh-CN")
    args = parser.parse_args()
    if args.choice and not args.scene:
        parser.error("--choice requires --scene")
    repo = Path.cwd()
    dlls = Path("backend/EgoPro.Backend.Tests/bin/Debug/net10.0")
    if not (dlls / "EgoPro.Backend.dll").is_file() or not (repo / "data/project.erc").is_file():
        parser.error("Run from the EgoPro root after dotnet build backend/EgoPro.Backend.Tests")
    mod = args.mod.resolve(strict=True)
    manifest = json.loads((mod / "mod.json").read_text(encoding="utf-8-sig"))
    if not manifest.get("id") or not manifest.get("name") or mod.name.startswith("."):
        parser.error("Expected a visible Mod folder and a named manifest with id")
    if manifest["id"] != mod.name:
        print("Warning: local loading uses the folder name. ZIP installation may use the manifest ID.")

    scratch = repo / ".external"
    scratch.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="egopro-mod-", dir=scratch) as temp:
        root = Path(temp)
        project = root / "project"
        target = project / "mods" / mod.name
        target.mkdir(parents=True)
        (project / "egopro.project.json").write_text('{"project_id":"mod_probe"}', encoding="utf-8")
        # Explicitly activate even a disabled-by-default example, only in this test workspace.
        order = {"ordered_mod_folders": [mod.name], "disabled_mod_folders": []}
        (target.parent / "mod_load_order.json").write_text(json.dumps(order), encoding="utf-8")
        shutil.copyfile(mod / "mod.json", target / "mod.json")
        for source, dest in [(repo, project), (mod, target)]:
            for folder in ("data", "scripts", "localization"):
                base = source / folder
                if not base.is_dir():
                    continue
                for file in base.rglob("*"):
                    if file.suffix.lower() not in {".erc", ".ers", ".erk", ".json", ".csv", ".tsv", ".po", ".zip"}:
                        continue
                    if not file.is_file() or not file.resolve().is_relative_to(source):
                        continue
                    output = dest / file.relative_to(source)
                    output.parent.mkdir(parents=True, exist_ok=True)
                    shutil.copyfile(file, output)

        # Reference the trusted build output, never assemblies supplied by a Mod.
        shutil.copyfile(Path(__file__).with_name("Probe.cs.txt"), root / "Program.cs")
        (root / "Probe.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="../../{dlls.as_posix()}/EgoPro.Backend.dll" />
    <Reference Include="../../{dlls.as_posix()}/YGOProSharp.Core.dll" />
    <Reference Include="../../{dlls.as_posix()}/System.Diagnostics.DiagnosticSource.dll" Condition="Exists('../../{dlls.as_posix()}/System.Diagnostics.DiagnosticSource.dll')" />
  </ItemGroup>
</Project>""", encoding="utf-8")
        env = dict(os.environ, EGOPRO_PROJECT_DIR=str(project))
        run = subprocess.run(["dotnet", "run", "--project", str(root / "Probe.csproj"), "--",
                              args.locale, args.scene, *args.choice], cwd=project, env=env, timeout=90)
        return run.returncode


if __name__ == "__main__":
    raise SystemExit(main())
