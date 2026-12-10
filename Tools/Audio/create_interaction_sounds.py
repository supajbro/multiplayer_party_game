"""One-shot, explicit authoring of original Couch Guys interaction WAVs.

Standard-library synthesis only. Never runs on Unity import or Play mode.
Existing assets are left intact unless --overwrite is explicitly provided.
"""
import argparse
import hashlib
import math
import random
import struct
import wave
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/_Project/Audio/Interactions"
RATE = 44100

# name, duration, starting Hz, ending Hz, noise, modulation, rhythm
PALETTE = [
    ("Grab", .22, 180, 700, .16, 24, 0),
    ("Release", .22, 600, 140, .12, 18, 0),
    ("CargoLoad", .45, 90, 440, .3, 12, 5),
    ("CargoUnload", .4, 440, 100, .25, 10, 4),
    ("CouchImpact", .38, 135, 48, .55, 16, 0),
    ("CouchDrag", 1, 75, 75, .8, 7, 6),
    ("Pickup", .3, 440, 1040, .05, 10, 7),
    ("Equip", .18, 240, 500, .3, 32, 12),
    ("ReloadStart", .48, 150, 270, .6, 18, 9),
    ("ReloadComplete", .23, 140, 660, .35, 12, 0),
    ("ThrowCharge", 1, 160, 160, .04, 9, 5),
    ("ThrowReady", .25, 660, 1100, .02, 8, 8),
    ("Throw", .35, 850, 90, .4, 16, 0),
    ("Drop", .22, 180, 65, .5, 14, 0),
    ("Shutdown", .7, 600, 45, .18, 20, 8),
    ("Reboot", .8, 180, 950, .04, 12, 8),
    ("Revive", 1, 330, 330, .04, 8, 4),
    ("Exhausted", .55, 330, 95, .22, 28, 9),
    ("Recharged", .35, 440, 880, .02, 6, 6),
    ("TruckEnter", .4, 100, 60, .65, 9, 5),
    ("TruckExit", .35, 90, 220, .55, 12, 5),
    ("BoardEnter", .3, 130, 750, .12, 26, 0),
    ("BoardExit", .28, 700, 100, .1, 18, 0),
    ("TrolleyGrab", .2, 320, 130, .5, 30, 0),
    ("TrolleyRelease", .2, 200, 420, .4, 20, 0),
    ("TrolleyRoll", 1, 110, 110, .7, 12, 11),
    ("GrappleAttach", .2, 900, 260, .2, 22, 0),
    ("GrapplePull", 1, 170, 170, .12, 13, 0),
    ("GrappleRelease", .3, 400, 110, .15, 30, 0),
    ("Depleted", .4, 260, 65, .15, 22, 7),
    ("RailgunCharge", 1, 220, 220, .08, 18, 0),
    ("RailgunBeam", 1, 110, 110, .18, 28, 0),
    ("Overheat", .6, 900, 100, .8, 30, 8),
    ("Cooled", .3, 520, 1040, .04, 8, 6),
    ("Recycle", .7, 100, 780, .5, 18, 9),
    ("Emote", .6, 240, 580, .03, 24, 9),
    ("Hit", .075, 800, 440, .3, 12, 0),
    ("Elimination", .22, 520, 1040, .18, 8, 9),
    ("UseTape", 1, 140, 200, .85, 24, 7),
    ("UseSpray", 2, 700, 400, .95, 6, 0),
    ("UseOil", 3, 150, 90, .15, 8, 4),
]
LOOPS = {"CouchDrag", "ThrowCharge", "Revive", "TrolleyRoll", "GrapplePull", "RailgunCharge", "RailgunBeam"}


def guid(name):
    return hashlib.md5(("CouchGuys.OriginalInteractionAudio." + name).encode()).hexdigest()


def synth(spec):
    name, duration, start, end, noise, modulation, rhythm = spec
    rng = random.Random(name)
    samples = []
    phase = low_noise = previous = 0.0
    total = round(duration * RATE)
    looping = name in LOOPS
    for i in range(total):
        t = i / RATE
        p = i / max(1, total - 1)
        freq = start * (end / start) ** p
        freq *= 1 + .04 * math.sin(2 * math.pi * modulation * t)
        phase += 2 * math.pi * freq / RATE
        tone = .65 * math.sin(phase) + .22 * math.sin(phase * 2) + .08 * math.sin(phase * 3)
        low_noise += .14 * (rng.uniform(-1, 1) - low_noise)
        pulse = .4 + .6 * max(0, math.cos(2 * math.pi * rhythm * t)) ** 4 if rhythm else 1
        # Percussive physical layer under the robot voice.
        thump = math.sin(2 * math.pi * 65 * t) * math.exp(-t * 32)
        envelope = min(1, t / .008) * (1 - p) ** 1.7
        if looping:
            envelope = 1
            thump = 0
        raw = ((1 - noise) * tone + noise * low_noise * 3) * pulse + .2 * thump
        # Smooth the brittle high frequencies before limiting.
        previous += .38 * (raw - previous)
        samples.append(previous * envelope)
    if looping:
        # Equal-power overlap joins the noisy/modulated ends without a periodic silence.
        n = round(.05 * RATE)
        for i in range(n):
            a = i / (n - 1)
            samples[i] = samples[-n + i] * (1 - a) + samples[i] * a
        samples = samples[:-n]
    peak = max(abs(v) for v in samples) or 1
    return [v * .72 / peak for v in samples]


def write_wav(path, samples):
    with wave.open(str(path), "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(RATE)
        f.writeframes(b"".join(struct.pack("<h", round(max(-1, min(1, v)) * 32767)) for v in samples))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--overwrite", action="store_true")
    args = parser.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    preview = []
    for spec in PALETTE:
        name = spec[0]
        path = OUT / (name + ".wav")
        samples = synth(spec)
        if not path.exists() or args.overwrite:
            write_wav(path, samples)
        meta = path.with_suffix(".wav.meta")
        if not meta.exists():
            meta.write_text(f"fileFormatVersion: 2\nguid: {guid(name)}\nAudioImporter:\n  externalObjects: {{}}\n  serializedVersion: 7\n  defaultSettings:\n    serializedVersion: 2\n    loadType: 0\n    sampleRateSetting: 0\n    sampleRateOverride: 44100\n    compressionFormat: 0\n    quality: 1\n    conversionMode: 0\n  platformSettingOverrides: {{}}\n  forceToMono: 1\n  normalize: 0\n  preloadAudioData: 1\n  loadInBackground: 0\n  ambisonic: 0\n  3D: 1\n  userData: Original procedural synthesis - Couch Guys\n  assetBundleName: \n  assetBundleVariant: \n")
        preview.extend(samples)
        preview.extend([0.] * round(.3 * RATE))
    preview_path = ROOT / "artifacts/audio/InteractionSoundPreview.wav"
    preview_path.parent.mkdir(parents=True, exist_ok=True)
    write_wav(preview_path, preview)
    print(f"Authored {len(PALETTE)} original mono PCM WAVs; preview: {preview_path}")


if __name__ == "__main__":
    main()
