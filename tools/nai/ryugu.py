"""龙宫成年三姐妹的四个造型。主体、表演与衣装分别保留，换表情时只替换表演段。"""
from dataclasses import dataclass

from .presets import compose


@dataclass(frozen=True)
class Character:
    seed: int
    identity: str
    expression: str
    outfit: str
    avoid: str
    shoes: str

    def prompt(self, reaction=None, *, full=False):
        parts = [self.identity, self.expression if reaction is None else reaction, self.outfit]
        if full:
            parts.append(self.shoes)
        return ", ".join(parts)


# 按美术档案第二节保留人物框之外的主框与负面词顺序。
_BASE = (
    "1girl, solo, cowboy shot, looking at viewer, 1.1::artist:ask (askzy) ::, 0.8::artist:torino aqua ::, "
    "0.7::artist:hiten (hitenkei) ::, visual novel sprite, official style, anime coloring, cel shading, "
    "sharp lineart, crisp shadows, simple background, black background, transparent background, has alpha, "
    "year 2024, high complexity, masterpiece, top aesthetic, very aesthetic, best quality, no text"
)
_NEGATIVE = (
    "nsfw, lowres, artistic error, film grain, scan artifacts, worst quality, bad quality, jpeg artifacts, "
    "very displeasing, chromatic aberration, dithering, halftone, screentone, multiple views, logo, "
    "too many watermarks, negative space, blank page, bad anatomy, bad hands, text, error, missing fingers, "
    "extra digit, fewer digits, cropped, low quality, signature, watermark, username, blurry, shadow, drop shadow, "
    "complex background, background scenery, border, frame, 3d, realistic, painterly, oil painting, watercolor, "
    "multiple girls, 2girls, flat chest, small breasts, medium breasts"
)


def compose_actor(kind, subject, avoid):
    if kind not in ("portrait", "full"):
        return compose(kind, subject, avoid, True, ryugu=True)
    base, negative = _BASE, _NEGATIVE
    if kind == "full":
        base = base.replace("cowboy shot", "1.5::full body, feet, shoes, standing, wide shot ::, centered, "
                                          "space above head, space below feet")
        negative += ", out of frame, cowboy shot, upper body, close-up, cut off shoes"
    return dict(prompt=base, negative_prompt=negative, character=subject, character_negative=avoid)


CAST = {
    "ryugu_aori": Character(
        1123152692,
        "girl, mature female, office lady, tall, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, "
        "taut turtleneck, tight knit sweater, silver hair, white hair, icy blue hair highlights, center-parted bangs, "
        "forehead visible, both eyes visible, 1.35::very long flowing silver hair, swept back, hair behind shoulders, "
        "silky straight hair with softly curved ends ::, blue eyes, 1.5::mole under eye ::, "
        "1.3::distinct beauty mark under left eye ::, thin silver-framed glasses",
        "gentle smile, serene expression, dignified",
        "body turned to the left, one hand on hip, other hand adjusting glasses, white turtleneck knit sweater, "
        "white pencil skirt, open ice blue and white tailored blazer coat, sleek silver lapel trim, "
        "delicate silver necklace with small ice blue teardrop gem, minimalist silver drop earrings",
        "hair bun, short hair, tied hair, updo, ringlets, bangs over eyes, hair over one eye, ponytail, twintails",
        "navy blue low heel pumps"),
    "ryugu_aone": Character(
        2332368618,
        "girl, young woman, ojou-sama, elegant, voluptuous, curvy, 1.3::gigantic breasts ::, hyper breasts, "
        "taut blouse, strained shirt, silver hair, white hair, icy blue hair highlights, wispy blunt bangs, "
        "both eyes visible, very long wavy hair, loose curls, blue eyes, 1.5::mole on cheek ::, "
        "1.3::distinct beauty mark on right cheek ::",
        "intense gaze, gentle smile, subtle yandere aura",
        "body turned to the right, slight head tilt, leaning slightly forward, hands gently clasped near chest, "
        "white lace-collar blouse, ice blue ribbon bow with small sapphire jewel, open light ice blue knit cardigan, "
        "white high-waisted pleated long skirt, minimalist silver hairpin",
        "hair bun, glasses, hair over one eye, ponytail, blazer",
        "ice blue mary jane shoes"),
    "ryugu_aoya": Character(
        1846800017,
        "adult woman, 25 years old, mature facial features, kuudere, voluptuous, curvy, "
        "1.3::gigantic breasts ::, hyper breasts, fitted sailor collar blouse, silver hair, white hair, "
        "icy blue hair highlights, long straight hair, heavy long bangs, hair over one eye, blue eyes, "
        "1.5::mole under mouth ::, 1.3::distinct beauty mark near mouth ::, upturned eyes",
        "expressionless, aloof",
        "slightly hunched shy posture, body angled slightly left, carrying a thick hardcover book with both arms, "
        "white sailor-collar blouse, ice blue thin ribbon, open oversized light ice blue knit cardigan, long sleeves, "
        "ice blue plaid pleated midi skirt, simple silver hairclip",
        "glasses, hair bun, wavy hair, ponytail, dragon wings, dragon tail, child, teen, schoolgirl, cleavage",
        "dark loafers"),
    "ryugu_aoya_stream": Character(
        1312564157,
        "adult woman, 25 years old, mature facial features, vtuber cosplay, playful, voluptuous, curvy, "
        "1.3::gigantic breasts ::, hyper breasts, fitted dress, silver hair, white hair, icy blue hair highlights, "
        "long hair, high ponytail, long side-swept bangs, hairclip holding bangs, both eyes visible, blue eyes, "
        "1.5::mole under mouth ::, 1.3::distinct beauty mark near mouth ::",
        "half-closed eyes, teasing smirk, slight blush",
        "dynamic standing pose, S-curve posture, body angled sideways, leaning forward, one hand on hip, "
        "other finger to lips, sleek white dragon horns headband, small translucent ice blue dragon wings on back, "
        "white dragon tail, white and ice blue off-shoulder frilly cosplay dress, delicate silver choker with blue "
        "crystal, fitted silver-white corset waist, pleated skirt, white thighhighs",
        "glasses, hair bun, hair over one eye, school uniform, child, teen, schoolgirl, nudity, see-through",
        "ice blue heeled boots"),
}
