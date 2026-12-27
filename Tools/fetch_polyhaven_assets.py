"""Fetch the CC0 Poly Haven models used by Vanlife.

Run from the project folder:  python Tools/fetch_polyhaven_assets.py
Only the 1K FBX and the diffuse/normal JPG maps are kept, to stay lightweight.
"""
import json
import os
import sys
import time
import urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MODEL_DIR = os.path.join(ROOT, "Assets", "Resources", "PolyHaven", "Models")
TEX_DIR = os.path.join(ROOT, "Assets", "Resources", "PolyHaven", "Tex")
META_PATH = os.path.join(ROOT, "Assets", "Resources", "PolyHaven", "polyhaven_sources.json")

MODELS = [
    "metal_office_desk", "desk_lamp_arm_01", "sofa_02", "modern_arm_chair_01",
    "dining_chair_02", "drawer_cabinet", "electric_stove", "old_bed_frame",
    "modern_wooden_cabinet", "coffee_table_round_01", "wooden_bookshelf_worn",
    "potted_plant_01", "classic_laptop", "lightbulb_led", "office_notepads",
    "wooden_axe", "rock_07", "rock_09", "covered_car", "metal_toolbox",
    "cardboard_box_01", "stone_fire_pit",
    # Added with the realism update: street lamp, storage, camp and decor models.
    "wooden_crate_01", "metal_tool_chest", "painted_wooden_bench", "metal_jerrycan",
    "vintage_oil_lamp", "barrel_03", "wooden_ladder", "old_tyre", "street_lamp_01",
]
UA = {"User-Agent": "VanlifeGameAssetFetcher/1.0 (Unity educational project)"}


def get_json(url):
    return json.load(urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=60))


def download(url, path, retries=3):
    if os.path.exists(path) and os.path.getsize(path) > 100:
        return False
    os.makedirs(os.path.dirname(path), exist_ok=True)
    last = None
    for attempt in range(retries):
        try:
            req = urllib.request.Request(url, headers=UA)
            with urllib.request.urlopen(req, timeout=120) as r, open(path + ".part", "wb") as f:
                while True:
                    block = r.read(1024 * 256)
                    if not block:
                        break
                    f.write(block)
            os.replace(path + ".part", path)
            return True
        except Exception as exc:  # noqa: BLE001
            last = exc
            time.sleep(1 + attempt)
    raise RuntimeError(f"Download failed: {url}: {last}")


def main():
    os.makedirs(MODEL_DIR, exist_ok=True)
    os.makedirs(TEX_DIR, exist_ok=True)
    sources = {}
    for name in MODELS:
        try:
            files = get_json("https://api.polyhaven.com/files/" + name)
            info = get_json("https://api.polyhaven.com/info/" + name)
            fbx = files["fbx"]["1k"]["fbx"]
            fbx_path = os.path.join(MODEL_DIR, name + ".fbx")
            download(fbx["url"], fbx_path)
            kept = []
            for role, map_key in (("diff", "Diffuse"), ("nor_gl", "nor_gl")):
                entry = files.get(map_key, {}).get("1k", {}).get("jpg")
                if not entry:
                    continue
                dest = os.path.join(TEX_DIR, f"{name}_{role}.jpg")
                download(entry["url"], dest)
                kept.append(os.path.basename(dest))
            sources[name] = {
                "name": info.get("name", name),
                "author": ", ".join(info.get("authors", {}).keys()),
                "license": "CC0 1.0 Universal (Poly Haven)",
                "url": "https://polyhaven.com/a/" + name,
                "textures": kept,
            }
            print(f"[ok] {name}  {os.path.getsize(fbx_path) // 1024} KB")
        except Exception as exc:  # noqa: BLE001
            print(f"[FAIL] {name}: {exc}", file=sys.stderr)
            sources[name] = {"error": str(exc), "url": "https://polyhaven.com/a/" + name}
    with open(META_PATH, "w", encoding="utf-8") as f:
        json.dump(sources, f, indent=2)
    ok = sum(1 for v in sources.values() if "error" not in v)
    print(f"Done: {ok}/{len(MODELS)} models")


if __name__ == "__main__":
    main()
