#!/usr/bin/env python3
"""Compose localized App Store images from real, unmodified app captures.

Raw captures remain untouched. Upload only the separate generated output directory.
Requires Pillow; install scripts/requirements-screenshots.txt in a Python venv.
"""
import argparse
import html
from urllib.parse import quote
import json
import shutil
import tempfile
from pathlib import Path

from PIL import Image, ImageColor, ImageDraw, ImageFilter, ImageFont, ImageOps

ROOT = Path(__file__).resolve().parents[1]
LOCALES = ("de-DE", "en-US", "es-ES", "fr-FR")
# Blues of the app icon, dark at the top so the white caption stays readable.
BACKGROUND = ("#0a2596", "#0a63d8")
# Cards a storyboard entry can enlarge with "focus": x in the card's left padding per device,
# then the first and last card, counted among the white areas of that column (0 is the title bar).
FOCUS = {
    "free-to-spend": ({"iPhone": 0.046, "iPad": 0.084, "Mac": 0.234}, 3, 3),
    "fixed-costs-total": ({"iPhone": 0.046, "iPad": 0.082, "Mac": 0.234}, 1, 1),
    "fixed-costs-hints": ({"iPhone": 0.046, "iPad": 0.082, "Mac": 0.234}, 2, 4),
    "month-categories": ({"iPhone": 0.046, "iPad": 0.243, "Mac": 0.365}, -2, -2),
}


def find_font(explicit=None):
    candidates = [explicit] if explicit else []
    candidates += [
        "/System/Library/Fonts/Supplemental/Arial Bold.ttf",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
    ]
    for candidate in candidates:
        if candidate and Path(candidate).is_file():
            return str(candidate)
    raise ValueError("No font found. Pass --font /path/to/bold-font.ttf")


def fit_font(draw, text, font, maximum, width):
    for size in range(maximum, 11, -1):
        face = ImageFont.truetype(font, size)
        if all(draw.textlength(line, font=face) <= width for line in text.splitlines()):
            return face
    raise ValueError(f"Caption cannot fit: {text}")


def device_group(name):
    if name.startswith("iPhone"):
        return "iPhone"
    return "iPad" if name.startswith("iPad") else "Mac"


def find_card(raw, column, first, last):
    """Bounds of a white card, or of a stack of cards, on the light grey page.

    The column runs through the left padding of the cards, so no text interrupts it. Counting cards
    instead of storing heights keeps this working when a translation wraps onto another line.
    """
    w, h = raw.size
    x = round(column * w)

    def white(px, py):
        return min(raw.getpixel((px, py))) >= 253

    cards, start = [], None
    for y in range(h + 1):
        inside = y < h and white(x, y)
        if inside and start is None:
            start = y
        elif not inside and start is not None:
            if y - start > h * 0.02:
                cards.append((start, y))
            start = None
    if not -len(cards) <= first <= last < len(cards):
        raise ValueError(f"Only {len(cards)} cards found, the screen layout changed; adjust FOCUS")
    top, bottom = cards[first][0], cards[last][1]
    left = right = x
    while left > 0 and white(left - 1, (cards[first][0] + cards[first][1]) // 2):
        left -= 1
    # Near its top or bottom edge a card has at least one row that is white across the full width.
    # Both edges count: a scrolled capture can cut off the top.
    for offset in range(2, round(min(w, h) * 0.02)):
        for row in (top + offset, bottom - 1 - offset):
            edge = x
            while edge < w - 1 and white(edge + 1, row):
                edge += 1
            right = max(right, edge)
    if right - left < w * 0.3:
        raise ValueError(f"Card {first} is only {right - left}px wide; adjust FOCUS")
    # At the column the rounded corners hide the outermost rows; the middle of the card shows its real edges.
    middle = (left + right) // 2
    while top > 0 and white(middle, top - 1):
        top -= 1
    while bottom < h and white(middle, bottom):
        bottom += 1
    return left, top, right + 1, bottom


def focus_probe(file, caption):
    if not caption.get("focus"):
        return None
    columns, first, last = FOCUS[caption["focus"]]
    return columns[device_group(Path(file).name)], first, last


def rounded(image, radius):
    # Draw the mask larger and scale it down, Pillow does not smooth rounded corners.
    mask = Image.new("L", (image.width * 3, image.height * 3), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, mask.width - 1, mask.height - 1), radius * 3, fill=255)
    return mask.resize(image.size, Image.Resampling.LANCZOS)


def paste_with_shadow(canvas, image, mask, position, blur, opacity):
    shadow = Image.new("L", canvas.size, 0)
    shadow.paste(mask.point(lambda v: v * opacity // 255), (position[0], position[1] + blur // 2))
    canvas.paste(Image.new("RGB", canvas.size, "#000000"), mask=shadow.filter(ImageFilter.GaussianBlur(blur)))
    canvas.paste(image, position, mask)


def centered(draw, y, text, face, fill, width, spacing=0):
    # Measure letters with a descender, so the gap below does not depend on the wording.
    lines = "\n".join("Ap" for _ in text.splitlines())
    box = draw.multiline_textbbox((width // 2, y), lines, font=face, spacing=spacing, anchor="ma", align="center")
    draw.multiline_text((width // 2, y), text, font=face, fill=fill, spacing=spacing, anchor="ma", align="center")
    return box[3]


def background(size):
    top, bottom = (Image.new("RGB", size, ImageColor.getrgb(color)) for color in BACKGROUND)
    return Image.composite(bottom, top, Image.linear_gradient("L").resize(size))


def compose(source, caption, font, probe=None):
    with Image.open(source) as original:
        rgba = original.convert("RGBA")
    w, h = rgba.size
    landscape = w > h
    phone = h / w > 2
    # The output keeps the exact ASC dimensions; the capture is scaled as a whole, never cropped or stretched.
    canvas = background((w, h))
    draw = ImageDraw.Draw(canvas)
    header = round(h * (0.265 if landscape else 0.19 if phone else 0.225))
    margin = round(w * 0.04)
    inner = w - 2 * margin
    title_font = fit_font(draw, caption["title"], font, round(w * (0.042 if landscape else 0.09 if phone else 0.066)), inner)
    y = centered(draw, round(h * (0.03 if landscape else 0.024)), caption["title"], title_font, "#ffffff", w, round(h * 0.005))
    if caption.get("detail"):
        detail_font = fit_font(draw, caption["detail"], font, round(w * (0.019 if landscape else 0.038 if phone else 0.031)), inner)
        y = centered(draw, y + round(h * 0.012), caption["detail"], detail_font, "#d5e2ff", w)
    if caption.get("feature"):
        feature_font = fit_font(draw, caption["feature"], font, round(w * (0.014 if landscape else 0.03 if phone else 0.022)), inner)
        y = centered(draw, y + round(h * 0.01), caption["feature"], feature_font, "#ffd166", w)
    if y >= header:
        raise ValueError(f"Caption overlaps app image: {source}")

    bezel = 0 if landscape else round(w * 0.012)
    available = (inner - 2 * bezel, h - header - round(h * 0.02) - 2 * bezel)
    app = ImageOps.contain(rgba, available, Image.Resampling.LANCZOS)
    left, top = (w - app.width) // 2, header + bezel
    blur = round(w * 0.012)
    if landscape:
        # Mac windows bring their own transparent rounded corners.
        paste_with_shadow(canvas, app.convert("RGB"), app.getchannel("A"), (left, top), blur, 130)
    else:
        radius = round(app.width * (0.12 if phone else 0.035))
        frame = Image.new("RGB", (app.width + 2 * bezel, app.height + 2 * bezel), "#0a0d14")
        paste_with_shadow(canvas, frame, rounded(frame, radius + bezel), (left - bezel, top - bezel), blur, 130)
        canvas.paste(app.convert("RGB"), (left, top), rounded(app, radius))

    if probe:
        # Enlarge one card of the same capture in place, so it stays readable in search results.
        box = find_card(rgba.convert("RGB"), *probe)
        scale = app.width / w
        factor = min(1.3, (w - margin) / ((box[2] - box[0]) * scale))
        card = rgba.convert("RGB").crop(box)
        card = card.resize((round(card.width * scale * factor), round(card.height * scale * factor)), Image.Resampling.LANCZOS)
        cx = left + (box[0] + box[2]) / 2 * scale
        cy = top + (box[1] + box[3]) / 2 * scale
        gap = margin // 2
        px = round(min(max(cx - card.width / 2, gap), w - gap - card.width))
        py = round(min(max(cy - card.height / 2, header + gap), h - gap - card.height))
        paste_with_shadow(canvas, card, rounded(card, round(min(w, h) * 0.022)), (px, py), blur, 150)
    return canvas


def prepare_jobs(source, storyboard):
    jobs = []
    expected_groups = None
    for locale in LOCALES:
        captions = storyboard.get(locale)
        if not captions:
            raise ValueError(f"Missing storyboard locale: {locale}")
        files = sorted((source / locale).glob("*.png"))
        groups = {}
        for file in files:
            for caption in captions:
                suffix = caption["source"] + ".png"
                if file.name == suffix:
                    groups.setdefault("", {})[caption["source"]] = file
                elif file.name.endswith("-" + suffix):
                    prefix = file.name[:-len(suffix)]
                    groups.setdefault(prefix, {})[caption["source"]] = file
        if not groups:
            raise ValueError(f"No captures in {source / locale}")
        if expected_groups is None:
            expected_groups = set(groups)
        elif set(groups) != expected_groups:
            raise ValueError(f"Device groups differ between locales: {locale}; rerun captures")
        for prefix, captures in groups.items():
            missing = [c["source"] for c in captions if c["source"] not in captures]
            if missing:
                raise ValueError(f"Incomplete {locale}/{prefix}: missing {', '.join(missing)}; rerun captures")
            sizes = set()
            for order, caption in enumerate(captions, 1):
                file = captures[caption["source"]]
                with Image.open(file) as image:
                    sizes.add(image.size)
                target = f"{prefix}{order:02d}-{caption['source'].split('-', 1)[1]}.png"
                # iPad and Mac show a second column; "featureWide" labels Pro content that only appears there.
                if "featureWide" in caption and not prefix.startswith("iPhone"):
                    caption = {**caption, "feature": caption["featureWide"]}
                jobs.append((locale, file, target, caption))
            if len(sizes) != 1:
                raise ValueError(f"Mixed capture dimensions in {locale}/{prefix}: {sizes}")
    return jobs


def render(source, output, storyboard_path=ROOT / "fastlane/screenshot-storyboard.json", font=None):
    source, output = Path(source).resolve(), Path(output).resolve()
    if source == output or source in output.parents or output in source.parents:
        raise ValueError("Raw and store directories must be separate sibling trees")
    storyboard = json.loads(Path(storyboard_path).read_text())
    jobs = prepare_jobs(source, storyboard)
    font_path = find_font(font)
    # Render the complete set successfully before replacing any previous upload PNGs.
    with tempfile.TemporaryDirectory(prefix="finanz-store-") as temp:
        stage = Path(temp)
        for locale, raw, target, caption in jobs:
            folder = stage / locale
            folder.mkdir(exist_ok=True)
            compose(raw, caption, font_path, focus_probe(raw, caption)).save(folder / target)
        for locale in LOCALES:
            folder = output / locale
            folder.mkdir(parents=True, exist_ok=True)
            for stale in folder.glob("*.png"):
                stale.unlink()
            for generated in (stage / locale).glob("*.png"):
                shutil.copy2(generated, folder / generated.name)
    galleries = []
    for locale in LOCALES:
        images = sorted((output / locale).glob("*.png"))
        pictures = "".join(
            f'<a href="{quote(locale + "/" + image.name)}"><img loading="lazy" src="{quote(locale + "/" + image.name)}" alt="{html.escape(image.stem)}"></a>'
            for image in images
        )
        galleries.append(f'<h2>{locale}</h2><div class="gallery">{pictures}</div>')
    preview = """<!doctype html><html lang="de"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Finanzübersicht – Store-Screenshots</title><style>
body{margin:24px;background:#f3f6f4;color:#183c30;font:16px/1.6 system-ui}h1{font-size:24px}h2{margin-top:32px}.gallery{display:flex;flex-wrap:wrap;gap:18px;align-items:start}.gallery a{display:block;max-width:100%;width:360px}img{display:block;width:100%;height:auto;border:1px solid #ccd8d1}
</style><h1>Store-Screenshots · DE / EN / ES / FR</h1><p>Lokale Vorschau. Zum Vergrößern ein Bild öffnen. Es wurde nichts hochgeladen.</p>""" + "".join(galleries) + "</html>"
    (output / "index.html").write_text(preview)
    return len(jobs)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--font")
    args = parser.parse_args()
    try:
        count = render(args.source, args.output, font=args.font)
    except (ValueError, OSError) as error:
        parser.exit(1, f"Screenshot rendering failed: {error}\n")
    print(f"Rendered {count} localized store screenshots into {args.output}")


if __name__ == "__main__":
    main()
