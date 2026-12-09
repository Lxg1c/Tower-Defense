"""Prepare the game's combat cues from the local Unity audio packs."""

import argparse
import io
import math
import os
from pathlib import Path
import shutil
import struct
import subprocess
import tarfile
import tempfile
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
CONSTRUCTION_SOURCES = (
    "TII_SCIEnrg_NanoTechnologyArmor_Normal_Step2_DESIGNED_02.wav",
    "TII_SCIEnrg_NanoTechnologyArmor_Normal_Step1_DESIGNED_05.wav",
)
CONSTRUCTION_GUID = "cf4f78fdc44b4349a3e834e6c11f43da"
GRENADE_DIRECTORY = ROOT / "Assets/Grenade Sound FX/Grenade"
DEATH_CUES = (
    ("RobotDeath", "d40e3520b3725c7499c961a990f4c739", "Grenade8Short.wav", .43, .29),
    ("TowerDeath", "3f3f0c420fe6520468ec6f126a6118f5", "Grenade1Short.wav", .72, .50),
)
CONSTRUCTION_MIX = (
    "[0:a]atrim=start=0.18:end=2.86,asetpts=PTS-STARTPTS,atempo=1.55,atempo=1.48,"
    "highpass=85,afade=in:d=0.035,afade=out:st=0.82:d=0.31[layer];"
    "[1:a]atrim=start=0.226:end=0.88,asetpts=PTS-STARTPTS,atempo=1.2,highpass=610,"
    "afade=in:d=0.025,afade=out:st=0.26:d=0.27,volume=0.35[edge];"
    "[layer][edge]amix=inputs=2:duration=first:normalize=0,apad,atrim=duration=1.33,volume=5.8dB[a]"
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


def read_package_clips(package, wanted):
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


def restore_construction_sound(destination, clips, ffmpeg):
    with tempfile.TemporaryDirectory() as work:
        layers = [Path(work) / name for name in CONSTRUCTION_SOURCES]
        for layer in layers:
            layer.write_bytes(clips[layer.name])
        output = Path(work) / "ConstructionProjection.wav"
        subprocess.run(
            [ffmpeg, "-hide_banner", "-loglevel", "error", "-i", str(layers[0]), "-i", str(layers[1]),
             "-filter_complex", CONSTRUCTION_MIX, "-map", "[a]", "-ac", "1", "-ar", "48000",
             "-c:a", "pcm_s16le", str(output)],
            check=True,
        )
        shutil.copyfile(output, destination / output.name)
    (destination / "ConstructionProjection.wav.meta").write_text(
        META.format(guid=CONSTRUCTION_GUID, pack="TII 3 Steps Audio (SCI FI Package)",
                    original="NanoTechnologyArmor Step2 02 and Step1 05"),
        encoding="utf-8",
    )


def restore(package, destination, ffmpeg=None):
    wanted = {cue[2] for cue in TII_CUES}
    if ffmpeg is not None:
        wanted.update(CONSTRUCTION_SOURCES)
    tii = read_package_clips(package, wanted)
    destination.mkdir(parents=True, exist_ok=True)
    for cue in EPIC_CUES:
        write_cue(destination, cue, (EPIC_AUDIO / cue[2]).read_bytes(), "Epic Toon FX")
    for cue in TII_CUES:
        write_cue(destination, cue, tii[cue[2]], "TII 3 Steps Audio (SCI FI Package) (Asset Store 384690)")
    if ffmpeg is not None:
        restore_construction_sound(destination, tii, ffmpeg)


def restore_death_sounds(source, destination, ffmpeg):
    for name, guid, original, duration, fade_start in DEATH_CUES:
        output = destination / f"{name}.wav"
        if output.is_file() and output.with_suffix(".wav.meta").is_file():
            continue
        filters = (
            f"atempo=1.5,highpass=75,apad,atrim=duration={duration},"
            f"afade=out:st={fade_start}:d={round(duration - fade_start, 2)}"
        )
        subprocess.run(
            [ffmpeg, "-hide_banner", "-loglevel", "error", "-y", "-i", str(source / original),
             "-af", filters, "-ac", "1", "-ar", "48000", "-c:a", "pcm_s16le", str(output)],
            check=True,
        )
        output.with_suffix(".wav.meta").write_text(
            META.format(guid=guid, pack="Grenade Sound FX (Asset Store 147490)", original=original),
            encoding="utf-8",
        )


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("package", type=Path, nargs="?", help="Downloaded TII .unitypackage")
    parser.add_argument("--ffmpeg", default=shutil.which("ffmpeg"),
                        help="Path to FFmpeg for the construction sound (defaults to PATH)")
    parser.add_argument("--grenade-directory", type=Path, default=GRENADE_DIRECTORY,
                        help="Imported Grenade Sound FX folder containing Grenade1Short.wav and Grenade8Short.wav")
    args = parser.parse_args()
    package = args.package
    if package is None and (appdata := os.getenv("APPDATA")):
        cache = Path(appdata) / "Unity/Asset Store-5.x"
        package = next(cache.glob("Team Impulse Impact/**/TII 3 Steps AudioSCI FI Package.unitypackage"), None)
    if package is None or not package.is_file():
        parser.error("Download the TII package in Unity or pass the path to its .unitypackage file.")
    restore(package, DESTINATION, args.ffmpeg)
    if args.ffmpeg is None:
        print("Construction and death sounds require FFmpeg. Install it or pass --ffmpeg.")
    elif all((args.grenade_directory / cue[2]).is_file() for cue in DEATH_CUES):
        restore_death_sounds(args.grenade_directory, DESTINATION.parent, args.ffmpeg)
    else:
        print("Import Grenade Sound FX or pass --grenade-directory to restore death sounds.")
    print(f"Restored {len(EPIC_CUES) + len(TII_CUES)} combat cues in {DESTINATION}")


if __name__ == "__main__":
    main()
