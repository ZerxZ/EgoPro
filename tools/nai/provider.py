"""仅显式联网命令加载已安装的 NovelAI 客户端。"""
from base64 import b64encode
import os
from pathlib import Path
import shutil
import subprocess
import sys

from .presets import MIN_ENERGY, MODEL, PRESETS, SCALE, STEPS


def use_client_python():
    try:
        from novelai_image_mcp.nai.models import GenerationRequest
        return
    except ImportError:
        pass
    if shutil.which("uv"):
        path = subprocess.check_output(["uv", "tool", "dir"], text=True).strip()
        exe = Path(path) / "novelai-image-mcp" / ("Scripts/python.exe" if os.name == "nt" else "bin/python")
        if exe.is_file() and exe.absolute() != Path(sys.executable).absolute():
            raise SystemExit(subprocess.call([str(exe), "-X", "utf8", *sys.argv]))
    raise SystemExit("未找到可用的 novelai-image-mcp 环境。请参考 tools/nai/README.md。")


def allow(data):
    usage = data.get("usage") or {}
    energy = usage.get("percent")
    if type(energy) not in (int, float) or not 0 <= energy <= 100:
        raise ValueError("未读取到有效的 NAI 5 小图能量，已停止。")
    print(f"NAI 5 小图能量 {energy}%", flush=True)
    if not (data.get("active") is True and data.get("tier") == 3 and
            usage.get("isNegative") is False and energy > MIN_ENERGY):
        raise ValueError(f"小图权限不可用或能量 ≤ {MIN_ENERGY}%，停止生成。")


async def request(job=None, local=None, *, reference=None):
    from novelai_image_mcp.nai.client import NovelAIClient
    from novelai_image_mcp.nai.auth import NovelAICredentials
    from novelai_image_mcp.nai.constants import Action, Model
    from novelai_image_mcp.nai.models import CharacterPrompt, GenerationRequest

    token = os.environ.get("NOVELAI_TOKEN")
    if not token:
        raise ValueError("当前环境缺少 NOVELAI_TOKEN。")
    client = NovelAIClient(NovelAICredentials(token=token))
    try:
        allow(await client.get_subscription())
        if job is None:
            return
        cfg, seed, words = job
        if cfg.width * cfg.height > 832 * 1216 or STEPS > 28 or Model.V5.value != MODEL:
            raise ValueError("规格超出小图范围。")
        chars = ()
        if words["character"]:
            chars = (CharacterPrompt(words["character"], words["character_negative"]),)
        options = dict(model=Model.V5_INPAINT, action=Action.INPAINT, **local) if local else dict(model=Model.V5)
        if reference is not None:
            if local or cfg not in (PRESETS["portrait"], PRESETS["cg"]):
                raise ValueError("整图参考仅用于立绘或事件插画。")
            image, strength = reference
            options.update(action=Action.IMG2IMG, image=b64encode(image).decode("ascii"),
                           strength=strength, noise=0.0, add_original_image=False)
        spec = GenerationRequest(**options, width=cfg.width, height=cfg.height, steps=STEPS, scale=SCALE,
                                 sampler="k_euler_ancestral", noise_schedule="karras", cfg_rescale=0.0,
                                 prompt=words["prompt"], negative_prompt=words["negative_prompt"],
                                 character_prompts=chars, use_coords=bool(chars), straight_alpha=cfg.alpha and not local,
                                 n_samples=1, seed=seed, quality=True)
        if spec.estimate_anlas_cost(opus=True) != 0:
            raise ValueError("此请求超出 Opus 小图范围。")
        return (await client.generate(spec))[0].data
    finally:
        await client.aclose()
