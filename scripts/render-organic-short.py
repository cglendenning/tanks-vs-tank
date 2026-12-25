import argparse
import hashlib
import json
import shutil
import subprocess
import tempfile
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

REPO_ROOT = Path(__file__).resolve().parent.parent
FONT_PATH = str(REPO_ROOT / "Assets/Art/BlackOpsOne-Regular.ttf")
MUSIC_PATH = str(REPO_ROOT / "Assets/Music/InGame.mp3")
DEFAULT_SOURCE = str(REPO_ROOT / "Store/media/2.0.7/creatives/app-store-preview-1920x886.mp4")

BG = (4, 9, 12)
GOLD = (255, 184, 71)
WHITE = (255, 255, 255)
ORANGE = (255, 92, 20)
MUTED = (199, 219, 224)

ENCODE_ARGS = [
    "-c:v", "libx264",
    "-profile:v", "high",
    "-pix_fmt", "yuv420p",
    "-r", "30",
    "-crf", "19",
    "-preset", "medium"
]


def fit_font(text, max_w, max_h, start_size):
    size = start_size
    while size > 20:
        font = ImageFont.truetype(FONT_PATH, size)
        bb = font.getbbox(text)
        if (bb[2] - bb[0]) <= max_w and (bb[3] - bb[1]) <= max_h:
            return font, bb
        size -= 2
    font = ImageFont.truetype(FONT_PATH, 20)
    return font, font.getbbox(text)


def wrap_lines(text, max_chars=22):
    words = text.split()
    lines = []
    current = []
    for word in words:
        candidate = " ".join(current + [word])
        if current and len(candidate) > max_chars:
            lines.append(" ".join(current))
            current = [word]
        else:
            current.append(word)
    if current:
        lines.append(" ".join(current))
    return lines[:2]


def draw_centered_block(draw, lines, w, box_y, box_h, color, max_size, stroke_w=7):
    total_lines = len(lines)
    slot_h = box_h // max(1, total_lines)
    rendered = []
    for line in lines:
        font, bb = fit_font(line, int(w * 0.90), int(slot_h * 0.80), max_size)
        rendered.append((line, font, bb))
    total_h = sum(bb[3] - bb[1] for _, _, bb in rendered) + (total_lines - 1) * 14
    cursor_y = box_y + (box_h - total_h) // 2
    for line, font, bb in rendered:
        tw, th = bb[2] - bb[0], bb[3] - bb[1]
        x = (w - tw) // 2 - bb[0]
        y = cursor_y - bb[1]
        draw.text((x, y), line, font=font, fill=color + (255,), stroke_width=stroke_w, stroke_fill=(0, 0, 0, 240))
        cursor_y += th + 14


def build_overlay_png(out_path, w, h, top_text, bottom_text, badge_text):
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    if top_text:
        draw.rectangle([0, 72, w, 392], fill=(4, 9, 12, 185))
        draw.rectangle([90, 386, w - 90, 392], fill=ORANGE + (235,))
        draw_centered_block(draw, wrap_lines(top_text.upper(), 18), w, 96, 276, GOLD, 86, stroke_w=7)

    if badge_text:
        pill_w, pill_h = 620, 72
        px = (w - pill_w) // 2
        py = 1455
        draw.rounded_rectangle([px, py, px + pill_w, py + pill_h], radius=14, fill=ORANGE + (235,))
        font, bb = fit_font(badge_text.upper(), pill_w - 40, pill_h - 18, 42)
        tw, th = bb[2] - bb[0], bb[3] - bb[1]
        draw.text((px + (pill_w - tw) // 2 - bb[0], py + (pill_h - th) // 2 - bb[1]), badge_text.upper(), font=font, fill=WHITE + (255,))

    if bottom_text:
        draw.rectangle([0, 1555, w, 1735], fill=(4, 9, 12, 190))
        draw_centered_block(draw, wrap_lines(bottom_text.upper(), 24), w, 1568, 152, WHITE, 52, stroke_w=5)

    img.save(out_path, "PNG")


def build_endcard_mp4(work_dir, w, h, dur, subtitle, out_path):
    png = work_dir / "endcard.png"
    img = Image.new("RGB", (w, h), BG)
    draw = ImageDraw.Draw(img)
    draw.rectangle([120, int(h * 0.34), w - 120, int(h * 0.34) + 8], fill=ORANGE)
    draw_centered_block(draw, ["TREAD SHRED"], w, int(h * 0.36), 190, WHITE, 132, stroke_w=0)
    draw_centered_block(draw, wrap_lines(subtitle.upper(), 22), w, int(h * 0.49), 150, GOLD, 64, stroke_w=0)
    draw_centered_block(draw, ["IOS APP STORE & GOOGLE PLAY"], w, int(h * 0.60), 90, MUTED, 40, stroke_w=0)
    draw.rectangle([120, int(h * 0.68), w - 120, int(h * 0.68) + 8], fill=ORANGE)
    img.save(png, "PNG")
    subprocess.run(
        [
            "ffmpeg", "-loglevel", "error", "-y",
            "-loop", "1", "-t", f"{dur:.2f}", "-i", str(png),
            "-vf", f"fps=30,scale={w}:{h},setsar=1",
            "-an", *ENCODE_ARGS, str(out_path)
        ],
        check=True
    )


def crop_filter_for_mode(mode, w, h):
    if mode == "zoom_left":
        fh = 900
        return f"scale=-2:{fh}:flags=lanczos,crop={w}:{fh}:max(0\\,(iw-{w})/2-140):0"
    if mode == "zoom_right":
        fh = 900
        return f"scale=-2:{fh}:flags=lanczos,crop={w}:{fh}:min(iw-{w}\\,(iw-{w})/2+140):0"
    if mode == "punch_in":
        fh = 1040
        return f"scale=-2:{fh}:flags=lanczos,crop={w}:{fh}:(iw-{w})/2:0"
    if mode == "fit_wide":
        fh = ((w * 886 // 1920) // 2) * 2
        return f"scale={w}:{fh}:flags=lanczos"
    fh = 880
    return f"scale=-2:{fh}:flags=lanczos,crop={w}:{fh}:(iw-{w})/2:0"


def probe_duration(path):
    out = subprocess.check_output(
        ["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", str(path)],
        text=True
    ).strip()
    return float(out)


def render_short(recipe, out_path, cycle=0):
    w, h = 1080, 1920
    source = str((REPO_ROOT / recipe.get("source", "Store/media/2.0.7/creatives/app-store-preview-1920x886.mp4")).resolve())
    if not Path(source).is_file():
        source = DEFAULT_SOURCE
    src_dur = probe_duration(source)
    segments = recipe.get("segments") or [
        {"start": 0.5, "dur": 4.5, "mode": "zoom_center", "top": recipe["hook_top"], "bottom": recipe["hook_bottom"], "badge": recipe.get("badge", "ZERO ADS · OFFLINE")},
        {"start": 10.5, "dur": 4.5, "mode": "zoom_right", "top": recipe.get("mid_top", "60 FPS TANK COMBAT"), "bottom": recipe["hook_bottom"], "badge": recipe.get("badge", "ZERO ADS · OFFLINE")},
        {"start": 22.0, "dur": 3.0, "mode": "fit_wide", "top": "UPGRADES THAT LAST", "bottom": "IOS & ANDROID · LINK IN DESC", "badge": "PLAY FREE"}
    ]

    work = Path(tempfile.mkdtemp(prefix="ts-short-"))
    try:
        parts = []
        shift = (cycle % 5) * 0.35
        sat = 1.0 + ((cycle % 3) * 0.03)
        for idx, seg in enumerate(segments):
            dur = float(seg["dur"])
            raw_start = float(seg["start"]) + (shift if dur <= 6.0 else shift * 0.5)
            start = max(0.0, min(raw_start, max(0.0, src_dur - dur - 0.2)))
            mode = seg.get("mode", "zoom_center")
            fg_filter = crop_filter_for_mode(mode, w, h)
            overlay_png = work / f"ov_{idx}.png"
            build_overlay_png(
                overlay_png, w, h,
                seg.get("top", ""),
                seg.get("bottom", ""),
                seg.get("badge", "")
            )
            seg_out = work / f"seg_{idx}.mp4"
            subprocess.run(
                [
                    "ffmpeg", "-loglevel", "error", "-y",
                    "-ss", f"{start:.2f}", "-t", f"{dur:.2f}", "-i", source,
                    "-i", str(overlay_png),
                    "-filter_complex",
                    f"[0:v]fps=30,eq=saturation={sat:.2f},split[a][b];"
                    f"[a]scale={w}:{h}:force_original_aspect_ratio=increase,crop={w}:{h},boxblur=26:2,eq=brightness=-0.26[bg];"
                    f"[b]{fg_filter}[fg];"
                    f"[bg][fg]overlay=(W-w)/2:(H-h)/2[mid];"
                    f"[mid][1:v]overlay=0:0,setsar=1[v]",
                    "-map", "[v]", "-an", *ENCODE_ARGS, str(seg_out)
                ],
                check=True
            )
            parts.append(seg_out)

        end_variants = [
            recipe.get("end_subtitle", "NO ADS. JUST COMBAT."),
            "120 MISSIONS. ZERO ADS.",
            "60 FPS OFFLINE TANK ACTION",
            "UPGRADE. SHRED. REPEAT."
        ]
        end_sub = end_variants[cycle % len(end_variants)]
        end_mp4 = work / "end.mp4"
        build_endcard_mp4(work, w, h, 2.2, end_sub, end_mp4)
        parts.append(end_mp4)

        concat_file = work / "concat.txt"
        concat_file.write_text("\n".join(f"file '{p}'" for p in parts) + "\n", encoding="utf-8")
        total = sum(probe_duration(p) for p in parts)
        music_offset = (int(hashlib.sha256(f"{recipe['id']}:{cycle}".encode()).hexdigest()[:6], 16) % 38)
        fade_st = max(0.0, total - 1.4)
        Path(out_path).parent.mkdir(parents=True, exist_ok=True)
        subprocess.run(
            [
                "ffmpeg", "-loglevel", "error", "-y",
                "-f", "concat", "-safe", "0", "-i", str(concat_file),
                "-stream_loop", "-1", "-ss", str(music_offset), "-i", MUSIC_PATH,
                "-filter_complex", f"[1:a]atrim=0:{total:.3f},afade=t=out:st={fade_st:.3f}:d=1.4,volume=0.82[a]",
                "-map", "0:v", "-map", "[a]",
                "-c:v", "copy", "-c:a", "aac", "-b:a", "128k", "-ar", "44100", "-ac", "2",
                "-shortest", "-movflags", "+faststart", str(out_path)
            ],
            check=True
        )
    finally:
        shutil.rmtree(work, ignore_errors=True)
    return Path(out_path)


def main():
    parser = argparse.ArgumentParser(description="Render a unique 1080x1920 Tread Shred Short from a queue recipe")
    parser.add_argument("--queue", default=str(REPO_ROOT / "scripts/organic-queue.json"))
    parser.add_argument("--post-id", required=True)
    parser.add_argument("--cycle", type=int, default=0)
    parser.add_argument("--out", required=True)
    args = parser.parse_args()

    queue = json.loads(Path(args.queue).read_text(encoding="utf-8"))
    recipe = next((p for p in queue["posts"] if p["id"] == args.post_id), None)
    if recipe is None:
        raise SystemExit(f"Post id not found: {args.post_id}")
    out = render_short(recipe, args.out, cycle=args.cycle)
    print(f"Rendered {out} ({round(out.stat().st_size / (1024 * 1024), 2)} MB, {probe_duration(out):.2f}s)")


if __name__ == "__main__":
    main()
