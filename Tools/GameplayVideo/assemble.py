import argparse
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory


WIDTH, HEIGHT, FPS = 1920, 1080, 30
BACKGROUND = "0x0B1120"
ASS_HEADER = """[Script Info]
ScriptType: v4.00+
PlayResX: 1920
PlayResY: 1080

[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Title,Bahnschrift,56,&H00FCF5EE,&H00FCF5EE,&H0018100A,&H00000000,-1,0,0,0,100,100,1,0,1,0,0,7,0,0,0,1
Style: Label,Bahnschrift,30,&H00F3E9D7,&H00F3E9D7,&H0018100A,&H00000000,-1,0,0,0,100,100,1,0,1,0,0,7,0,0,0,1
Style: Body,Bahnschrift,36,&H00FAD7BD,&H00FAD7BD,&H0018100A,&H00000000,0,0,0,0,100,100,0,0,1,0,0,7,0,0,0,1

[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
"""


def run(ffmpeg, arguments, directory=None):
    subprocess.run([ffmpeg, "-hide_banner", "-loglevel", "error", "-y", *arguments],
                   cwd=directory, check=True)


def overlay(text, style, x, y):
    if not text:
        return ""
    if any(character in text for character in "\r\n{}\\"):
        raise ValueError(f"Unsupported caption text: {text!r}")
    return (
        f"Dialogue: 0,0:00:00.00,9:59:59.00,{style},,0,0,0,,"
        f"{{\\pos({x},{y})}}{text}\n"
    )


def source_arguments(source, duration, root):
    return ["-ss", str(source.get("start", 0)), "-t", str(duration), "-i",
            str((root / source["video"]).resolve())]


def video_filter(source, width, height):
    return (f"{source}fps={FPS},scale={width}:{height}:force_original_aspect_ratio=decrease"
            f":force_divisible_by=2:out_range=tv:out_color_matrix=bt709,"
            f"pad={width}:{height}:(ow-iw)/2:(oh-ih)/2,setsar=1")


def render(ffmpeg, shot, root, work, part, fade):
    duration = float(shot["seconds"])
    inputs = source_arguments(shot["main"], duration, root)
    captions = ASS_HEADER
    track = 0
    title = shot.get("title", "")
    detail = shot.get("detail", "")
    if "with" in shot:
        inputs += source_arguments(shot["with"], duration, root)
        left = video_filter("[0:v]", 864, 486)
        right = video_filter("[1:v]", 864, 486)
        filters = (
            f"{left}[left];{right}[right];"
            f"[left][right]hstack=inputs=2,pad={WIDTH}:{HEIGHT}:96:302:{BACKGROUND},"
            f"drawbox=x=958:y=302:w=4:h=486:color=0x9B7ADA:t=fill,subtitles=captions.ass"
        )
        captions += overlay(title, "Title", 96, 95)
        captions += overlay(shot["main"].get("label"), "Label", 96, 245)
        captions += overlay(shot["with"].get("label"), "Label", 982, 245)
        captions += overlay(detail, "Body", 96, 865)
        track = 1
    else:
        body = video_filter("[0:v]", 1728, 972)
        filters = f"{body},pad={WIDTH}:{HEIGHT}:96:54:{BACKGROUND},subtitles=captions.ass"
        captions += overlay(title, "Label", 96, 11)
        captions += overlay(detail, "Label", 96, 1029)

    (work / "captions.ass").write_text(captions, encoding="utf-8-sig")
    audio = inputs if shot.get("silent") is not True else [
        *inputs, "-f", "lavfi", "-t", str(duration), "-i", "anullsrc=r=48000:cl=stereo"]
    if shot.get("silent") is True:
        track = 2 if "with" in shot else 1
    if fade:
        filters += (f",fade=d={fade:.3f}:color={BACKGROUND},"
                    f"fade=t=out:st={duration - fade:.3f}:d={fade:.3f}:color={BACKGROUND}")
    audio_intro = fade or 0.035
    audio_outro = fade or 0.06
    run(ffmpeg, [*audio, "-filter_complex_threads", "1", "-filter_complex", filters + "[video]",
                 "-map", "[video]", "-map", f"{track}:a:0", "-t", str(duration),
                 "-af", f"afade=d={audio_intro:.3f},afade=t=out:st={duration - audio_outro:.3f}:d={audio_outro:.3f}",
                 "-c:v", "libx264", "-preset", "fast", "-crf", "17", "-pix_fmt", "yuv420p",
                 "-color_range", "tv", "-colorspace", "bt709", "-color_trc", "bt709", "-color_primaries", "bt709",
                 "-c:a", "aac", "-b:a", "192k", "-ar", "48000", "-ac", "2", str(part)], work)


def main():
    parser = argparse.ArgumentParser(description="Mount a gameplay video from single shots and comparisons.")
    parser.add_argument("plan", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--ffmpeg", default="ffmpeg")
    parser.add_argument("--fade", type=float, default=0,
                        help="Seconds to fade through a dark background at each cut.")
    args = parser.parse_args()
    ffmpeg = str(Path(args.ffmpeg).resolve()) if Path(args.ffmpeg).exists() else args.ffmpeg
    plan = json.loads(args.plan.read_text(encoding="utf-8-sig"))
    if not plan:
        parser.error("The montage must contain at least one shot.")
    if args.fade < 0 or any(float(shot["seconds"]) <= max(0.06, 2 * args.fade) for shot in plan):
        parser.error("Each shot must be longer than its two fades.")
    output = args.output.resolve()
    output.parent.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(prefix="gameplay-video-") as directory:
        work = Path(directory)
        rendered = []
        for index, shot in enumerate(plan):
            part = work / f"part-{index:02}.mp4"
            render(ffmpeg, shot, args.plan.resolve().parent, work, part, args.fade)
            rendered.append(part.name)
        (work / "parts.txt").write_text("".join(f"file '{name}'\n" for name in rendered))
        run(ffmpeg, ["-f", "concat", "-safe", "1", "-i", "parts.txt", "-c", "copy",
                     "-movflags", "+faststart", str(output)], work)


if __name__ == "__main__":
    main()
