"""
Builds Google Play screenshot sets from real device captures (store/playstore/screenshots/raw).
Created by Ariana Mischa Fadhila from Syubadubin Studios.

Outputs (fastlane supply layout + flat copies for manual upload):
  fastlane/metadata/android/<locale>/images/phoneScreenshots/NN_name.jpg      1920x1080 (16:9 centre crop)
  fastlane/metadata/android/<locale>/images/sevenInchScreenshots/NN_name.jpg  1920x1200 (native 16:10)
  fastlane/metadata/android/<locale>/images/tenInchScreenshots/NN_name.jpg    1920x1200 (native 16:10)
  store/playstore/screenshots/{phone,tablet-7inch,tablet-10inch}/<locale>/...

Play requirements: PNG/JPEG (JPEG q92 keeps each file well under the 8 MB cap), 320-3840 px per side, long side <= 2x short side, 2-8 per device type.
"""
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
RAW = ROOT / "store" / "playstore" / "screenshots" / "raw"

# (output name, raw capture per locale). Gameplay captures are shared by both locales.
SETS = {
    "id": [
        ("01_menu_utama", "01_main_menu_id.png"),
        ("02_jakarta_neraka", "10_jakarta_a.png"),
        ("03_peta_enam_arena", "02_realms_map.png"),
        ("04_hutan_kalimantan", "12_kalimantan_a.png"),
        ("05_jurus_dan_pusaka", "04_arsenal_skills.png"),
        ("06_candi_borobudur", "15_borobudur_a.png"),
        ("07_kodeks_bestiary", "06_codex.png"),
        ("08_kota_tua_batavia", "11_kotatua_a.png"),
    ],
    "en-US": [
        ("01_main_menu", "08_main_menu_en.png"),
        ("02_hellfire_jakarta", "10_jakarta_a.png"),
        ("03_six_realms", "02_realms_map.png"),
        ("04_kalimantan_jungle", "12_kalimantan_a.png"),
        ("05_skills_and_arsenal", "04_arsenal_skills.png"),
        ("06_borobudur_summit", "15_borobudur_a.png"),
        ("07_codex_bestiary", "06_codex.png"),
        ("08_old_town_batavia", "11_kotatua_a.png"),
    ],
}


def crop_16x9(im: Image.Image) -> Image.Image:
    w, h = im.size
    target_h = round(w * 9 / 16)
    if target_h >= h:
        return im
    # keep the HUD bars: trim evenly top/bottom
    top = (h - target_h) // 2
    return im.crop((0, top, w, top + target_h))


def main() -> None:
    for locale, items in SETS.items():
        fl = ROOT / "fastlane" / "metadata" / "android" / locale / "images"
        outs = {
            "phone": [fl / "phoneScreenshots", ROOT / "store/playstore/screenshots/phone" / locale],
            "tablet7": [fl / "sevenInchScreenshots", ROOT / "store/playstore/screenshots/tablet-7inch" / locale],
            "tablet10": [fl / "tenInchScreenshots", ROOT / "store/playstore/screenshots/tablet-10inch" / locale],
        }
        for dirs in outs.values():
            for d in dirs:
                d.mkdir(parents=True, exist_ok=True)
                for old in list(d.glob("*.png")) + list(d.glob("*.jpg")):
                    old.unlink()
        for name, raw in items:
            src = RAW / raw
            if not src.exists():
                raise SystemExit(f"missing capture: {src}")
            im = Image.open(src).convert("RGB")
            phone = crop_16x9(im)
            for d in outs["phone"]:
                phone.save(d / f"{name}.jpg", quality=92, optimize=True, progressive=True)
            for key in ("tablet7", "tablet10"):
                for d in outs[key]:
                    im.save(d / f"{name}.jpg", quality=92, optimize=True, progressive=True)
        print(f"{locale}: {len(items)} screenshots x 3 device types")


if __name__ == "__main__":
    main()
