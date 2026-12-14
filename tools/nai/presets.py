"""生成规格仅供离线制图，运行游戏时不读取 Python。"""
from dataclasses import dataclass

STEPS = 28
SCALE = 7.0
MIN_ENERGY = 55  # 保留 50% 外再留余量，读数缺失时也停止
MODEL = "nai-diffusion-5-full"


@dataclass(frozen=True)
class Preset:
    width: int
    height: int
    alpha: bool
    composition: str


PRESETS = {
    "full": Preset(832, 1216, True, "1girl, solo, 1.5::full body, feet, shoes, standing, wide shot ::, "
                   "centered, looking at viewer, space above head, space below feet, visual novel sprite"),
    "portrait": Preset(832, 1216, True, "1girl, solo, cowboy shot, looking at viewer, visual novel sprite"),
    "card": Preset(896, 896, False, "fantasy illustration, dynamic composition, centered subject, detailed background"),
    "cg": Preset(1216, 832, False, "cinematic composition, visual novel cg, event cg, detailed background, dramatic lighting"),
    "bg": Preset(1024, 576, False, "wide shot, scenery, no humans, visual novel background, atmospheric perspective"),
    "icon": Preset(512, 512, True, "single object, centered, game icon, bold silhouette, simple shapes"),
}

STYLE = ("1.1::artist:ask (askzy) ::, 0.8::artist:torino aqua ::, 0.7::artist:hiten (hitenkei) ::, "
         "official style, anime coloring, cel shading, sharp lineart, crisp shadows, year 2024, "
         "high complexity, masterpiece, top aesthetic, very aesthetic, best quality, no text")
AVOID = ("nsfw, lowres, artistic error, film grain, scan artifacts, worst quality, bad quality, jpeg artifacts, "
         "chromatic aberration, dithering, halftone, screentone, multiple views, logo, bad anatomy, bad hands, "
         "text, error, missing fingers, extra digit, fewer digits, cropped, signature, watermark, username, blurry, "
         "border, frame, 3d, realistic, painterly, oil painting, watercolor")


def compose(kind, subject, avoid, character, *, ryugu=False):
    template = PRESETS[kind]
    base = template.composition
    if not ryugu:
        base = base.removeprefix("1girl, ")
    negative = AVOID
    if template.alpha:
        base += ", simple background, transparent background, has alpha"
        negative += ", shadow, drop shadow, complex background, background scenery"
    if kind in ("full", "portrait"):
        negative += ", multiple girls, 2girls, split screen, reference sheet"
    if kind == "full":
        base += ", The whole figure fits comfortably in the canvas with clear margins on all sides."
        negative += ", 1.5::out of frame, feet out of frame, cowboy shot, upper body, close-up, cut off shoes ::"
    return dict(prompt=", ".join(filter(None, (base, STYLE, "" if character else subject))),
                negative_prompt=", ".join(filter(None, (negative, "" if character else avoid))),
                character=subject if character else "", character_negative=avoid if character else "")
