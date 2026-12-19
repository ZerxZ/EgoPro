"""EgoPro · NAI 5 美术工具。默认离线，仅 --generate 提交一张。"""
import argparse
import asyncio
from pathlib import Path
import re
import secrets
import sys

sys.dont_write_bytecode = True
from nai import provider
from nai.presets import PRESETS, MODEL, SCALE, STEPS, compose
from nai.ryugu import CAST, compose_actor
from nai.inspect_png import inspect_png

OUTPUT = Path(__file__).resolve().parents[1] / "build" / "nai5"


def arguments():
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)
    sub.add_parser("list", help="离线查看预设与尺寸")
    sub.add_parser("status", help="只查询小图能量与可用性")
    check = sub.add_parser("check", help="离线检查 PNG 规格和透明边距")
    check.add_argument("kind", choices=PRESETS)
    check.add_argument("files", nargs="+", type=Path)
    make = sub.add_parser("make", help="预览参数，传 --generate 才出图")
    make.add_argument("kind", choices=PRESETS)
    make.add_argument("name", help="输出 ID，例 ryugu_aori_full")
    group = make.add_mutually_exclusive_group(required=True)
    group.add_argument("--actor", choices=CAST, help="复用人物框和默认种子")
    group.add_argument("--prompt", help="直接指定主体描述")
    group.add_argument("--file", type=Path, help="从 UTF-8 纯文本读取主体描述")
    make.add_argument("--reaction", help="只替换 --actor 的表情描述，保留身份和衣装")
    make.add_argument("--avoid", default="", help="追加负面词")
    make.add_argument("--seed", type=int)
    make.add_argument("--reference", type=Path, help="以同规格 PNG 为整图参考，生成独立透明立绘或事件插画")
    make.add_argument("--strength", type=float, help="整图参考的重绘强度，默认 0.62")
    make.add_argument("--portrait", type=Path, help="旧版局部重绘输入，与 --reference 互斥")
    make.add_argument("--region", type=int, nargs=4, action="append", help="表情椭圆的中心 X Y 和半宽半高，可多次使用")
    make.add_argument("--generate", action="store_true", help="检查小图能量后生成一张，不覆盖已有文件")
    return parser.parse_args()


def plan(args):
    if not re.fullmatch(r"[a-z0-9][a-z0-9_]{0,62}", args.name):
        raise ValueError("名称只接受小写英数字和下划线，不能以下划线开头。")
    actor = CAST.get(args.actor)
    if actor and args.kind not in ("full", "portrait", "cg", "card"):
        raise ValueError("人物框仅供立绘、事件或卡图使用。")
    if args.reaction is not None and (not actor or not args.reaction.strip()):
        raise ValueError("--reaction 需要选择 --actor，并填写表情描述。")
    if actor:
        subject = actor.prompt(args.reaction, full=args.kind == "full")
    else:
        subject = args.prompt or (args.file.read_text("utf-8-sig") if args.file else "")
    if not subject.strip():
        raise ValueError("主体描述不能为空。")
    negative = ", ".join(filter(None, (actor.avoid if actor else "", args.avoid)))
    words = (compose_actor(args.kind, subject.strip(), negative) if actor else
             compose(args.kind, subject.strip(), negative, args.kind in ("full", "portrait")))
    seed = args.seed if args.seed is not None else (actor.seed if actor else secrets.randbelow(4294967294) + 1)
    if not 1 <= seed <= 4294967295:
        raise ValueError("种子必须在 1 至 4294967295 之间。")
    return PRESETS[args.kind], seed, words


def main():
    args = arguments()
    if args.command == "list":
        for key, cfg in PRESETS.items():
            print(f"{key:10s} {cfg.width:4} × {cfg.height:4}  {'透明' if cfg.alpha else '场景'}")
        print("人物", *CAST)
        return
    if args.command == "check":
        results = [inspect_png(path, args.kind) for path in args.files]
        return 0 if all(results) else 2
    if args.command == "status":
        provider.use_client_python()
        asyncio.run(provider.request())
        return
    if args.generate:
        provider.use_client_python()
    cfg, seed, words = plan(args)
    reference = None
    if args.reference:
        strength = 0.62 if args.strength is None else args.strength
        if args.portrait or args.region or args.kind not in ("portrait", "cg") or not 0.01 <= strength <= 0.99:
            raise ValueError("整图参考仅用于 portrait 和 cg，强度范围为 0.01 至 0.99，不能同时使用局部重绘。")
        if args.reference.name.endswith(".face.png") or not inspect_png(args.reference, args.kind):
            raise ValueError("请选择同规格完整 PNG。")
        reference = args.reference.read_bytes(), strength
    elif args.strength is not None:
        raise ValueError("--strength 需要配合 --reference 使用。")
    local = {}
    if args.portrait or args.region:
        from nai.expression import prepare
        if not args.portrait or args.kind != "portrait":
            raise ValueError("只有 portrait 规格可传 --portrait 和 --region。")
        local = prepare(args.portrait, args.region)
    name = f"{args.name}_{args.kind}_{seed}"
    path = OUTPUT / (name + ".png")
    model = MODEL + "-inpainting" if local else MODEL
    record = (f"{model}  {cfg.width} × {cfg.height}  alpha={cfg.alpha}  seed={seed}\n"
              f"steps={STEPS}  cfg={SCALE}  k_euler_ancestral  karras  rescale=0  samples=1\n" +
              "\n".join(f"{key} = {value}" for key, value in words.items() if value) + "\n")
    if local:
        record += f"infill = {args.portrait.name}  regions = {args.region}  strength = {local['strength']}\n"
    if reference:
        record += f"reference = {args.reference.name}  strength = {strength}\n"
    print(record, path, flush=True)
    if not args.generate:
        print("离线预览。加 --generate 才提交。")
        return
    OUTPUT.mkdir(parents=True, exist_ok=True)
    if path.with_suffix(".txt").exists():
        raise FileExistsError(name)
    # 独占同一输出文件，避免双击或并发重试重复扣量。
    with path.open("xb") as dest:
        try:
            from nai.pacing import generation_slot
            with generation_slot(OUTPUT):
                image = asyncio.run(provider.request((cfg, seed, words), local, reference=reference))
        except BaseException:
            dest.close()
            path.unlink()
            raise
        dest.write(image)
    path.with_suffix(".txt").write_text(record, encoding="utf-8")
    return 0 if inspect_png(path, args.kind, fixed_pose=bool(local)) else 2


if __name__ == "__main__":
    try:
        sys.exit(main())
    except FileExistsError:
        sys.exit("同名结果已存在，未发起生成。换种子或输出 ID 后再试。")
    except (ValueError, OSError) as exc:
        sys.exit(str(exc))
    except Exception as exc:
        sys.exit(f"操作失败（{type(exc).__name__}）。请检查网络与客户端版本，未自动重试。")
