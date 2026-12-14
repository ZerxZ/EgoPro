"""按旧版 ART_PROMPTS.md 的日常造型分离人物框与共用画风。"""
from dataclasses import dataclass


@dataclass(frozen=True)
class Character:
    seed: int
    look: str
    avoid: str

    def prompt(self):
        return ("girl, silver hair, white hair, icy blue hair highlights, blue eyes, "
                "silver accessories, white and pale ice blue clothes, " + self.look)


CAST = {
    "ryugu_aori": Character(
        1123152694,
        "mature female, office lady, tall, center-parted bangs, forehead visible, both eyes visible, 1.45::neat low bun, hair bun, swept back hair ::, "
        "1.5::mole under eye ::, 1.3::distinct beauty mark under left eye ::, thin silver-framed glasses, "
        "gentle smile, serene expression, dignified, body turned to the left, one hand on hip, other hand adjusting glasses, "
        "white turtleneck knit sweater, white midi pencil skirt, open ice blue and white tailored blazer coat, "
        "sleek silver lapel trim, delicate silver necklace with small ice blue teardrop gem, minimalist silver drop earrings, "
        "navy blue low heel pumps",
        "long hair, long wavy hair, loose hair, hair over one eye, ponytail, twintails, crystals, ice crystals, rock, ice, scenery"),
    "ryugu_aone": Character(
        2332368620,
        "young woman, ojou-sama, elegant, wispy blunt bangs, both eyes visible, waist-length hair, long wavy hair, soft waves, "
        "1.5::mole on cheek ::, 1.3::distinct beauty mark on right cheek ::, gentle smile, body turned to the right, "
        "slight head tilt, hands gently clasped, white lace-collar blouse, ice blue ribbon bow with small sapphire jewel, "
        "open light ice blue knit cardigan, white high-waisted pleated long skirt, minimalist silver hairpin, "
        "ice blue mary jane shoes",
        "hair bun, glasses, hair over one eye, ponytail, blazer, drill hair, ringlets, crystals, very long hair"),
    "ryugu_aoya": Character(
        1846800017,
        "reserved young bookworm, kuudere, expressionless, long straight hair, heavy long bangs, hair over one eye, "
        "1.5::mole under mouth ::, 1.3::distinct beauty mark near mouth ::, upturned eyes, simple silver hairclip, "
        "shy posture, body angled slightly left, carrying a thick closed hardcover book in both hands, "
        "modest loose white blouse with sailor collar, ice blue thin ribbon, oversized light ice blue knit cardigan, "
        "long sleeves, ankle-length ice blue plaid pleated skirt, opaque tights, dark loafers, wholesome",
        "glasses, hair bun, wavy hair, ponytail, dragon wings, dragon tail, midriff, short skirt, bare shoulders"),
}
