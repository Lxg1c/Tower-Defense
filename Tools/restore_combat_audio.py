"""Prepare the game's combat cues from the local Unity audio packs."""

import argparse
import io
import math
import os
from pathlib import Path
import struct
import tarfile
import wave


ROOT = Path(__file__).resolve().parents[1]
DESTINATION = ROOT / "Assets/Tower-Defense/Audio/Combat"
EPIC_AUDIO = ROOT / "Assets/Epic Toon FX/Sound"

# Output name, stable Unity GUID, original clip, offset, length, fades in seconds.
EPIC_CUES = (
    ("R07Shot", "531c0ff36a93adc4087ec1d8395ab048", "etfx_shoot_laser.wav", 0, .32, 0, .05),
    ("CannonShot", "743995412bd33c1488e77ddbd6219d7f", "etfx_shoot_laser02.wav", 0, .31, 0, .05),
    ("CompanionShot", "548a063a31f2f05498d11e163074ad3d", "etfx_shoot_laser03.wav", 0, .30, 0, .05),
    ("UltimateCharge", "8f15a23b8283fcf468c4fd0637c96d5a", "etfx_explosion_chargeup.wav", .56, 1.30, .025, .012),
)
TII_CUES = (
    ("EnergyImpact", "e397386351e9cd9448b3b0e3703ad7ae",
     "TII_SCIWeap_LaserHit_Simple_Step3_DESIGNED_09.wav", 0, .20, 0, .06),
    ("EnergyExplosion", "369b362a98ee32644bea7b3ce41bcbe0",
     "TII_SCIWeap_BlackHoleExplosion_Complex_Step3_DESIGNED_04.wav", .02, .88, .003, .22),
)

META = """fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 0
    quality: 1
    conversionMode: 0
    preloadAudioData: 0
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 1
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData: {pack} / {original}
  assetBundleName: ''
  assetBundleVariant: ''
"""


def read_package_clips(package):
    wanted = {cue[2] for cue in TII_CUES}
    clips = {}
    with tarfile.open(package, "r|*") as archive:
        data = None
        for member in archive:
            name = member.name.rsplit("/", 1)[-1]
            if member.isdir():
                data = None
            elif name == "asset":
                data = archive.extractfile(member).read()
            elif name == "pathname" and data:
                path = archive.extractfile(member).read().decode("utf-8-sig").splitlines()[0]
                filename = path.rsplit("/", 1)[-1]
                if filename in wanted:
                    clips[filename] = data
                    if clips.keys() == wanted:
                        return clips
    raise ValueError(f"Clips missing in the TII package: {', '.join(sorted(wanted - clips.keys()))}")


def write_cue(destination, cue, data, pack):
    name, guid, original, offset, duration, attack, fade = cue
    fmt = data.index(b"fmt ")
    is_float = struct.unpack_from("<H", data, fmt + 8)[0] == 3
    with wave.open(io.BytesIO(data), "rb") as clip:
        channels = clip.getnchannels()
        width = clip.getsampwidth()
        rate = clip.getframerate()
        clip.setpos(round(offset * rate))
        raw = clip.readframes(round(duration * rate))

    frame_width = channels * width
    frames = len(raw) // frame_width
    attack_frames = round(attack * rate)
    fade_frames = round(fade * rate)
    pcm = bytearray()
    for frame, index in enumerate(range(0, len(raw), frame_width)):
        if is_float:
            values = struct.unpack_from("<" + "f" * channels, raw, index)
        else:
            values = [int.from_bytes(raw[i:i + width], "little", signed=True) / 2**(8 * width - 1)
                      for i in range(index, index + frame_width, width)]
        gain = 1.0
        if frame < attack_frames:
            gain = frame / attack_frames
        if fade_frames and frame >= frames - fade_frames:
            gain *= .5 - .5 * math.cos(math.pi * (frames - 1 - frame) / fade_frames)
        sample = round(sum(values) * gain * 32768 / channels)
        pcm.extend(struct.pack("<h", min(32767, max(-32768, sample))))

    with wave.open(str(destination / f"{name}.wav"), "wb") as clip:
        clip.setparams((1, 2, rate, frames, "NONE", "not compressed"))
        clip.writeframes(pcm)
    (destination / f"{name}.wav.meta").write_text(
        META.format(guid=guid, pack=pack, original=original), encoding="utf-8"
    )


def restore(package, destination):
    tii = read_package_clips(package)
    destination.mkdir(parents=True, exist_ok=True)
    for cue in EPIC_CUES:
        write_cue(destination, cue, (EPIC_AUDIO / cue[2]).read_bytes(), "Epic Toon FX")
    for cue in TII_CUES:
        write_cue(destination, cue, tii[cue[2]], "TII 3 Steps Audio (SCI FI Package) (Asset Store 384690)")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("package", type=Path, nargs="?", help="Downloaded TII .unitypackage")
    args = parser.parse_args()
    package = args.package
    if package is None and (appdata := os.getenv("APPDATA")):
        cache = Path(appdata) / "Unity/Asset Store-5.x"
        package = next(cache.glob("Team Impulse Impact/**/TII 3 Steps AudioSCI FI Package.unitypackage"), None)
    if package is None or not package.is_file():
        parser.error("Download the TII package in Unity or pass the path to its .unitypackage file.")
    restore(package, DESTINATION)
    print(f"Restored {len(EPIC_CUES) + len(TII_CUES)} combat cues in {DESTINATION}")


if __name__ == "__main__":
    main()
