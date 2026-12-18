"""
Si Pitung: Legends of Batavia - Android & Google Play art generator.
Created by Ariana Mischa Fadhila from Syubadubin Studios.

Generates from the existing Rodin key art in assets/art (requires Pillow):
  * Android launcher icons (legacy + round + adaptive foreground) for every density
      -> src/SiPitung.Android/Resources/mipmap-*/
  * Google Play hi-res icon 512x512           -> fastlane/metadata/android/<locale>/images/icon.png
  * Google Play feature graphic 1024x500       -> fastlane/metadata/android/<locale>/images/featureGraphic.png
  * Promo/TV banner 1280x720                   -> store/playstore/graphics/promo_banner_1280x720.png

Usage:  python installer/android/generate_android_art.py
"""
from __future__ import annotations

import os
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageOps

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "assets" / "art"
FONTS = ROOT / "assets" / "fonts"
RES = ROOT / "src" / "SiPitung.Android" / "Resources"
META = ROOT / "fastlane" / "metadata" / "android"
GRAPHICS = ROOT / "store" / "playstore" / "graphics"
LOCALES = ["en-US", "id"]

BRASS = (226, 168, 62)
BRASS_LIGHT = (255, 214, 120)
OBSIDIAN = (11, 12, 18)
CYAN = (28, 229, 208)
EMBER = (232, 53, 37)
PARCHMENT = (243, 236, 224)

DENSITIES = {"mdpi": 1.0, "hdpi": 1.5, "xhdpi": 2.0, "xxhdpi": 3.0, "xxxhdpi": 4.0}


def font(name: str, size: int) -> ImageFont.FreeTypeFont:
    return ImageFont.truetype(str(FONTS / name), size)


def portrait_face(size: int, zoom: float = 1.0) -> Image.Image:
    """Square crop centred on Si Pitung's face (red visor + peci) from the Rodin portrait."""
    src = Image.open(ART / "portrait_pitung.png").convert("RGB")
    w, h = src.size
    side = int(min(w, h) * 0.66 / zoom)
    cx, cy = int(w * 0.545), int(h * 0.27)
    left = max(0, min(w - side, cx - side // 2))
    top = max(0, min(h - side, cy - side // 2))
    crop = src.crop((left, top, left + side, top + side))
    return crop.resize((size, size), Image.LANCZOS)


def brass_frame(img: Image.Image, radius_ratio: float, ring_ratio: float) -> Image.Image:
    """Rounded-square mask with a double Kuningan brass ring and a subtle vignette."""
    size = img.size[0]
    out = img.convert("RGBA")
    vignette = Image.new("L", (size, size), 0)
    ImageDraw.Draw(vignette).ellipse((-size * 0.25, -size * 0.25, size * 1.25, size * 1.25), fill=255)
    vignette = vignette.filter(ImageFilter.GaussianBlur(size * 0.12))
    dark = Image.new("RGBA", (size, size), OBSIDIAN + (255,))
    out = Image.composite(out, dark, ImageOps.autocontrast(vignette))

    radius = int(size * radius_ratio)
    d = ImageDraw.Draw(out)
    ring = max(2, int(size * ring_ratio))
    inset = ring // 2
    d.rounded_rectangle((inset, inset, size - 1 - inset, size - 1 - inset), radius=radius, outline=BRASS + (255,), width=ring)
    inner = ring * 2 + max(1, ring // 2)
    d.rounded_rectangle((inner, inner, size - 1 - inner, size - 1 - inner), radius=max(1, radius - inner),
                        outline=CYAN + (150,), width=max(1, ring // 3))

    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, size - 1, size - 1), radius=radius, fill=255)
    out.putalpha(mask)
    return out


def circle_icon(img: Image.Image) -> Image.Image:
    size = img.size[0]
    out = img.convert("RGBA")
    d = ImageDraw.Draw(out)
    ring = max(2, int(size * 0.045))
    d.ellipse((ring // 2, ring // 2, size - 1 - ring // 2, size - 1 - ring // 2), outline=BRASS + (255,), width=ring)
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).ellipse((0, 0, size - 1, size - 1), fill=255)
    out.putalpha(mask)
    return out


def launcher_icons() -> None:
    for name, scale in DENSITIES.items():
        folder = RES / f"mipmap-{name}"
        folder.mkdir(parents=True, exist_ok=True)
        legacy = int(48 * scale)
        hi = portrait_face(legacy * 4)
        brass_frame(hi, 0.22, 0.05).resize((legacy, legacy), Image.LANCZOS).save(folder / "ic_launcher.png")
        circle_icon(portrait_face(legacy * 4)).resize((legacy, legacy), Image.LANCZOS).save(folder / "ic_launcher_round.png")

        # Adaptive icon foreground: 108dp canvas, launcher masks show the centre ~72dp.
        fg_size = int(108 * scale)
        fg = portrait_face(fg_size * 2, zoom=0.80).resize((fg_size, fg_size), Image.LANCZOS)
        fg.save(folder / "ic_launcher_foreground.png")
    print("  launcher icons -> Resources/mipmap-*")


def play_icon() -> Image.Image:
    # Google Play applies its own rounded mask: deliver a full-bleed square (no transparency).
    icon = portrait_face(1024)
    d = ImageDraw.Draw(icon)
    ring = 26
    d.rectangle((ring // 2, ring // 2, 1023 - ring // 2, 1023 - ring // 2), outline=BRASS, width=ring)
    d.rectangle((ring + 10, ring + 10, 1023 - ring - 10, 1023 - ring - 10), outline=CYAN, width=6)
    return icon.resize((512, 512), Image.LANCZOS).convert("RGB")


def draw_text_shadow(d: ImageDraw.ImageDraw, xy, text, fnt, fill, shadow=(0, 0, 0), offset=3, anchor="la"):
    x, y = xy
    for dx, dy in ((offset, offset), (offset + 1, offset + 1)):
        d.text((x + dx, y + dy), text, font=fnt, fill=shadow, anchor=anchor)
    d.text((x, y), text, font=fnt, fill=fill, anchor=anchor)


def cover(img: Image.Image, w: int, h: int, focus_x: float = 0.5, focus_y: float = 0.5) -> Image.Image:
    sw, sh = img.size
    scale = max(w / sw, h / sh)
    img = img.resize((int(sw * scale + 0.5), int(sh * scale + 0.5)), Image.LANCZOS)
    left = int((img.size[0] - w) * focus_x)
    top = int((img.size[1] - h) * focus_y)
    return img.crop((left, top, left + w, top + h))


def title_banner(w: int, h: int, tagline: str) -> Image.Image:
    base = cover(Image.open(ART / "hero_keyart.png").convert("RGB"), w, h, 0.42, 0.40)
    # Left-to-right obsidian gradient keeps the logotype legible without hiding the hero.
    grad = Image.new("L", (w, 1))
    for x in range(w):
        t = x / w
        grad.putpixel((x, 0), int(235 * max(0.0, 1.0 - t * 1.65)))
    grad = grad.resize((w, h))
    shade = Image.new("RGB", (w, h), OBSIDIAN)
    base = Image.composite(shade, base, grad)

    d = ImageDraw.Draw(base)
    s = h / 500.0
    x0 = int(46 * s)
    draw_text_shadow(d, (x0, int(110 * s)), "SI PITUNG", font("serif_pusaka.ttf", int(104 * s)), BRASS_LIGHT, offset=int(4 * s))
    draw_text_shadow(d, (x0 + int(4 * s), int(232 * s)), "LEGENDS OF BATAVIA", font("display_tactical.ttf", int(40 * s)), PARCHMENT, offset=int(3 * s))
    d.rectangle((x0 + int(4 * s), int(292 * s), x0 + int(360 * s), int(296 * s)), fill=EMBER)
    draw_text_shadow(d, (x0 + int(4 * s), int(318 * s)), tagline, font("display_tactical.ttf", int(25 * s)), CYAN, offset=int(2 * s))
    return base


def store_graphics() -> None:
    GRAPHICS.mkdir(parents=True, exist_ok=True)
    icon = play_icon()
    icon.save(GRAPHICS / "icon_512.png")
    taglines = {
        "en-US": "INDONESIAN MYTHPUNK ARENA FPS",
        "id": "FPS ARENA MYTHPUNK NUSANTARA",
    }
    for loc in LOCALES:
        img_dir = META / loc / "images"
        img_dir.mkdir(parents=True, exist_ok=True)
        icon.save(img_dir / "icon.png")
        feature = title_banner(1024, 500, taglines[loc])
        feature.save(img_dir / "featureGraphic.png")
        if loc == "en-US":
            feature.save(GRAPHICS / "feature_graphic_1024x500.png")
            title_banner(1280, 720, taglines[loc]).save(GRAPHICS / "promo_banner_1280x720.png")
    print("  play icon, feature graphic, promo banner -> fastlane/metadata & store/playstore/graphics")


def main() -> int:
    print("Generating Android / Google Play art...")
    launcher_icons()
    store_graphics()
    print("Done.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
