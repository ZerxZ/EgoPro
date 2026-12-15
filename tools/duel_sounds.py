"""Rebuild EgoPro's original duel cues from oscillators and seeded noise.

Run with Python 3.10+ from the repository. No samples, plug-ins or third-party packages.
"""

from array import array
from io import BytesIO
from math import cos, exp, pi, sin, sqrt, tanh, tau
from pathlib import Path
from random import Random
import sys
import wave

RATE = 24000
DEST = Path(__file__).resolve().parents[1] / "apps/game/features/duel/audio"


class Clip:
    def __init__(self, duration: float, seed: int):
        self.pcm = [0.0] * round(RATE * duration)
        self.rng = Random(seed)

    def tone(self, at, gain, hz, decay, sweep=0.0, glide=.032, rise=.002):
        """Exponentially falling (or rising) pitch with a continuous phase."""
        start = round(at * RATE)
        for i in range(start, min(len(self.pcm), start + round(7 * decay * RATE))):
            t = (i - start) / RATE
            phase = hz * t + sweep * glide * (1 - exp(-t / glide))
            env = min(1, t / rise) * exp(-t / decay)
            self.pcm[i] += gain * env * sin(tau * phase)

    def air(self, at, gain, low, high, rise, decay, q=.85, acceleration=1):
        """Sweep filtered noise; an accelerating pass reaches top speed just before contact."""
        start = round(at * RATE)
        x1 = x2 = y1 = y2 = 0.0
        for i in range(start, min(len(self.pcm), start + round((rise + 6 * decay) * RATE))):
            t = (i - start) / RATE
            phase = min(1, t / (rise + 1.4 * decay)) ** acceleration
            omega = tau * low * (high / low) ** phase / RATE
            a = sin(omega) / (2 * q)
            x = self.rng.uniform(-1, 1)
            y = (a * (x - x2) + 2 * cos(omega) * y1 - (1 - a) * y2) / (1 + a)
            x2, x1, y2, y1 = x1, x, y1, y
            env = sin(.5 * pi * t / rise) ** 2 if t < rise else exp((rise - t) / decay)
            self.pcm[i] += gain * env * y

    def splinters(self, start, count, lifetime, level):
        """Brittle edges snap, then a few fragments strike the board and bounce."""
        choose = self.rng.uniform
        for n in range(count):
            at = start + self.rng.random() ** 2 * lifetime
            hz = choose(780, 2600)
            gain = level * choose(.35, 1) * exp(-(at - start) / lifetime)
            self.air(at, gain * 2.8, 1.45 * hz, .65 * hz, .0006, choose(.002, .008))
            self.tone(at, gain, hz, choose(.006, .023), rise=.0006)
            self.tone(at, .36 * gain, 1.83 * hz, .009, rise=.0003)
            if n % 3 == 0:
                bounce = at + choose(.035, .137)
                self.air(bounce, gain, hz, .65 * hz, .001, .007)
                self.tone(bounce, .34 * gain, hz, .018)

    def save(self, name, drive=1.45, silence=0):
        # Short, shaded early reflections give the clips a common room.
        source = self.pcm.copy()
        for delay, wet in [(19, .105), (32, -.072), (51, .051), (79, .035)]:
            reflection = 0.0
            offset = round(delay * RATE / 1000)
            for i in range(offset, len(source)):
                reflection += .48 * (source[i-offset] - reflection)
                self.pcm[i] += wet * reflection

        # Round percussive peaks before the high pass so saturation cannot add DC.
        peak = max(map(abs, self.pcm))
        previous = filtered = 0.0
        for i, sample in enumerate(self.pcm):
            sample = tanh(drive * sample / peak)
            filtered = sample - previous + .993 * filtered
            previous = sample
            edge = min(1, i / 24, (len(source) - 1 - i) / (.045 * RATE))
            self.pcm[i] = filtered * sin(.5 * pi * edge) ** 2

        peak = max(map(abs, self.pcm))
        values = array("h", (round(26500 * s / peak) for s in self.pcm))
        values.extend([0] * round(silence * RATE))
        rms = sqrt(sum(x * x for x in values) / len(values)) / 32768
        if sys.byteorder == "big":
            values.byteswap()
        buffer = BytesIO()
        with wave.open(buffer, "wb") as file:
            file.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
            file.writeframes(values.tobytes())
        target = DEST / (name + ".wav")
        if not target.exists() or target.read_bytes() != buffer.getvalue():
            target.write_bytes(buffer.getvalue())
        print(f"{name:10} {len(values) / RATE:.3f}s  RMS {rms:.3f}")


def charge():
    # Three narrowing bands of air draw loose grains into a taut, rising resonance.
    c = Clip(.885, 421)
    c.air(0, .91, 830, 230, .37, .22, .62)
    c.air(.034, 2.10, 80, 320, .756, .029, 1.24, 2)
    c.air(.126, 1.83, 185, 1020, .683, .019, 1.85, 3)
    c.air(.399, .91, 450, 2250, .425, .011, 2.3, 4)
    c.tone(.113, .32, 99, .912, -41, .422, .644)
    c.tone(.329, .26, 199, .769, -55, .270, .482)
    c.tone(.598, .14, 501, .384, -69, .119, .215)
    # Two short rising warning calls. Keep the centre frequencies audible on phone speakers.
    # These are the two lamps on the final blow bands, in seconds at normal speed.
    for onset, duration, note in [(.055, .23, 622.), (.415, .275, 740.)]:
        c.air(onset, .38, 2820, 960, .003, .026)
        c.tone(onset, .42, 116, .092, 135, .011)
        for i in range(round(duration * RATE)):
            t = i / RATE
            u = t / duration
            envelope = min(1., t / .012, (duration - t) / .064)
            phase = tau * note * (t - .013 * (1. - exp(-t / .038)))
            voice = .42 * sin(phase) + .18 * sin(phase * 2.012) + .079 * sin(phase * 3)
            voice += .28 * sin(phase * .5 + .37 * sin(phase))
            c.pcm[round(onset * RATE) + i] += voice * envelope * (.94 + .06 * cos(6 * pi * u))
    for i in range(24):
        x = i / 23
        at = .055 + .765 * (1 - (1 - x) ** 1.65) + c.rng.uniform(-.006, .006)
        c.air(at, .12 + .31 * x, c.rng.uniform(990, 2350), 740, .007, .005)
    # Keep an exact 55 ms of silence after the fade, even after filtering and reflections.
    c.save("charge", silence=.055)


def attack():
    # A quiet, upward metallic interval followed by a much broader rush.
    c = Clip(.56, 271)
    c.air(0, .83, 480, 2150, .068, .045)
    c.air(0, .68, 2380, 960, .005, .021)
    c.tone(0, .28, 168, .038, 43, .012)
    c.tone(.011, .084, 660, .080, 12, .008, .005)
    c.tone(.062, .059, 990, .140, 5, .012, .010)
    c.tone(.064, .027, 1485, .120, 9, .010, .015)
    c.save("poise")

    # 0.90 s strike, winding up from .23 to .48. Duck under the separate hit at 225 ms.
    c = Clip(.310, 577)
    c.air(0, .73, 510, 155, .045, .045, .65)
    c.air(.009, 1.82, 105, 480, .154, .018, .83, 3)
    c.air(.032, 1.34, 250, 1950, .167, .008, .93, 4)
    c.air(.119, .55, 500, 3720, .080, .006, .72, 3)
    c.air(.167, .91, 340, 170, .033, .010)
    c.save("rush")

    # A bright edge, a blunt resonating core and a much wider rolling aftershock.
    c = Clip(.630, 619)
    c.air(0, 2.45, 3320, 1050, .001, .006, .62)
    c.air(.002, 2.6, 1240, 470, .003, .028, .65)
    c.tone(.001, .83, 238, .034, 81, .005, .0007)
    c.tone(.003, .76, 128, .073, 122, .007)
    c.tone(.004, 1.31, 57, .128, 99, .015, .003)
    c.air(.005, 3.25, 480, 128, .013, .086, .62)
    c.air(.017, 1.18, 1740, 240, .004, .064)
    c.air(.039, 1.95, 235, 84, .043, .142, .81)
    c.splinters(.008, 11, .131, .185)
    c.save("impact", drive=1.94)


def life():
    # Damage is a short descending pulse. The much longer fifth is reserved for zero LP.
    c = Clip(.39, 911)
    c.tone(0, .51, 84, .084, 165, .014)
    c.tone(.002, .24, 166, .055, 99, .015)
    c.air(0, .99, 2100, 260, .005, .077)
    for i, f in enumerate((782, 587, 392)):
        c.tone(.018 + i * .039, .090, f, .031, 11, .009)
    c.save("damage")

    c = Clip(1.34, 359)
    c.air(0, 1.8, 880, 98, .048, .255)
    c.air(.036, .58, 2200, 550, .089, .23)
    c.tone(.016, .64, 55, .36, 80, .030, .016)
    c.tone(.011, .33, 110, .22, 111, .049, .019)
    c.tone(.019, .14, 165, .29, 23, .046, .021)
    c.tone(.048, .14, 82.4, .30, 11, .16, .089)
    for i, f in enumerate((659, 440, 330, 220)):
        c.tone(.062 + .055 * i, .083, f, .217, 4, .015, .020)
    c.save("depleted")


def departure():
    # A sharp split, branching cracks, then progressively smaller pieces settling.
    c = Clip(.595, 409)
    c.air(0, 1.85, 2350, 810, .001, .014, .64)
    c.tone(0, .74, 145, .043, 113, .008)
    c.air(.005, 2.7, 620, 123, .008, .063, .72)
    for at, level in [(.014, 1.0), (.037, .76), (.081, .64), (.117, .48)]:
        c.air(at, 1.65 * level, 2920, 870, .001, .014)
        c.air(at, 1.9 * level, 880, 490, .003, .023)
    c.splinters(.006, 22, .143, .214)
    c.air(.056, .73, 2350, 490, .045, .11)
    c.splinters(.159, 21, .261, .125)
    c.save("fracture", drive=2.35)

    c = Clip(.30, 311)
    c.air(0, .91, 359, 1110, .065, .054)
    c.air(.03, .41, 2111, 430, .081, .045)
    c.tone(.009, .147, 143, .083, 154, .063, .056)
    c.save("flutter")

    c = Clip(.165, 431)
    for t, gain in [(0, 1), (.029, .53)]:
        c.air(t, .93 * gain, 1620, 500, .004, .019)
        c.tone(t, .44 * gain, 226, .022, 112, .007)
        c.tone(t + .006, .26 * gain, 443, .018)
    c.save("settle")


if __name__ == "__main__":
    DEST.mkdir(parents=True, exist_ok=True)
    charge()
    attack()
    life()
    departure()
