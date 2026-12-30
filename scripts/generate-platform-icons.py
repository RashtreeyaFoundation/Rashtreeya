#!/usr/bin/env python3
"""
Generate Windows MSIX PNG visual assets and Linux Snap PNG icon deterministically
using the same canonical Logo/Rashtreeya.png (when present) or Rashtreeya Logo Slot
Civic Aperture renderer used by generate-macos-icns.py.

Usage:
  ./scripts/generate-platform-icons.py --windows-assets <dir>
  ./scripts/generate-platform-icons.py --linux-icon <path.png>
"""

from __future__ import annotations

import argparse
import importlib.util
import pathlib
import sys
from PIL import Image


def load_master_icon(script_dir: pathlib.Path) -> tuple[Image.Image, str]:
    icns_mod_path = script_dir / "generate-macos-icns.py"
    spec = importlib.util.spec_from_file_location("rashtreeya_icns", icns_mod_path)
    if spec is None or spec.loader is None:
        raise RuntimeError(f"Could not load {icns_mod_path}")
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)

    repo_root = script_dir.parent.parent.parent
    canonical_logo_png = repo_root / "Logo" / "Rashtreeya.png"
    if canonical_logo_png.is_file():
        return mod.build_from_canonical_png(canonical_logo_png, size=1024), canonical_logo_png.name
    return mod.build_logo_slot_fallback(size=1024), "Rashtreeya Logo Slot (Civic Aperture fallback)"


def make_centered_plate(master: Image.Image, width: int, height: int, bg=(8, 11, 20, 255)) -> Image.Image:
    canvas = Image.new("RGBA", (width, height), bg)
    icon_dim = int(round(min(width, height) * 0.72))
    resized = master.resize((icon_dim, icon_dim), Image.Resampling.LANCZOS)
    canvas.alpha_composite(resized, ((width - icon_dim) // 2, (height - icon_dim) // 2))
    return canvas


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--windows-assets", type=pathlib.Path)
    parser.add_argument("--linux-icon", type=pathlib.Path)
    args = parser.parse_args()

    if not args.windows_assets and not args.linux_icon:
        parser.error("Specify --windows-assets <dir> and/or --linux-icon <path.png>.")

    script_dir = pathlib.Path(__file__).resolve().parent
    master, source_label = load_master_icon(script_dir)

    if args.windows_assets:
        out_dir = args.windows_assets.resolve()
        out_dir.mkdir(parents=True, exist_ok=True)
        square_specs = [
            ("StoreLogo.png", 50),
            ("Square44x44Logo.png", 44),
            ("Square150x150Logo.png", 150),
        ]
        for filename, px in square_specs:
            master.resize((px, px), Image.Resampling.LANCZOS).save(out_dir / filename, format="PNG", optimize=True)
        make_centered_plate(master, 310, 150).save(out_dir / "Wide310x150Logo.png", format="PNG", optimize=True)
        make_centered_plate(master, 620, 300).save(out_dir / "SplashScreen.png", format="PNG", optimize=True)
        print(f"Generated 5 Windows MSIX PNG assets in {out_dir} from {source_label}")

    if args.linux_icon:
        out_icon = args.linux_icon.resolve()
        out_icon.parent.mkdir(parents=True, exist_ok=True)
        master.resize((256, 256), Image.Resampling.LANCZOS).save(out_icon, format="PNG", optimize=True)
        print(f"Generated Linux Snap icon {out_icon} (256x256) from {source_label}")

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
