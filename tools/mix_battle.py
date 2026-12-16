"""Mix the built-in tracks for a 30 fps 37-motion clip. Never capture the desktop."""
from pathlib import Path
import json
import re
import subprocess
import sys
import wave

GAME = Path(__file__).resolve().parents[1] / "apps/game"
RATE = 48000


def render(encoder: str, folder: Path) -> None:
    sheet = json.loads((folder / "mix.json").read_text(encoding="utf-8"))
    duration = sheet["frames"] / 30
    music = sheet["music"]
    args = [encoder, "-v", "error", "-nostdin", "-y", "-stream_loop", "1",
            "-ss", str(music["offset"]), "-i", str(GAME / "features/duel/music/meridian.ogg")]
    fade = duration - .8
    filters = [f"[0:a]asetpts=PTS-STARTPTS,aresample={RATE},volume={music['volume']},afade=t=out:st={fade}:d=0.75[m]"]
    tracks = ["[m]"]
    for index, (frame, cue, volume, pitch) in enumerate(sheet["events"], 1):
        if not re.fullmatch("[a-z_]+", cue):
            raise ValueError(f"Unknown sound {cue}")
        path = GAME / "audio/clips" / (cue + ".wav")
        with wave.open(str(path)) as clip:
            frequency = round(clip.getframerate() * pitch)
        args.extend(["-i", str(path)])
        filters.append(f"[{index}:a]asetrate={frequency},aresample={RATE},volume={volume},"
                       f"pan=stereo|c0=c0|c1=c0,adelay={frame * (RATE // 30)}S:all=1[s{index}]")
        tracks.append(f"[s{index}]")
    filters.append("".join(tracks) + f"amix=inputs={len(tracks)}:normalize=0,"
                   f"alimiter=limit=0.94:level=0:latency=1,apad,atrim=end_sample={sheet['frames'] * (RATE // 30)}[out]")
    run = subprocess.run(args + ["-filter_complex", ";".join(filters), "-map", "[out]",
                                 str(folder / "mix.wav")])
    if run.returncode:
        raise SystemExit(run.returncode)


if __name__ == "__main__":
    render(sys.argv[1], Path(sys.argv[2]))
