#!/usr/bin/env python3
"""
Generate macOS Rashtreeya.icns with all 11 official Apple Retina PNG-backed layers
(16px through 1024px) directly inside Standard Sandbox.

- If Human's canonical master PNG exists at <workspace>/Logo/Rashtreeya.png,
  composites it cleanly onto an Apple HIG macOS squircle with Indian Tricolour Civic framing.
- Until Human delivers Logo/Rashtreeya.png (P0.02), deterministically renders the swappable
  Rashtreeya Logo Slot (Civic Aperture on Constitutional Obsidian #080B14 with Deep Civic Saffron
  #FF9933, Ashoka Chakra Navy #4F74D6/#7B9CF0, and India Forest Green #22A855) so packaging works
  immediately and upgrades atomically when the final logo drops in.
"""

from __future__ import annotations

import io
import math
import pathlib
import struct
import sys
from PIL import Image, ImageDraw, ImageFilter


def build_logo_slot_fallback(size: int = 1024) -> Image.Image:
    """Render the Rashtreeya Civic Aperture Logo Slot onto a HIG macOS squircle."""
    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    pad = int(round(size * 0.09765625))  # 100px at 1024
    tile_size = size - pad * 2
    radius = int(round(tile_size * 0.225))

    # 1. Soft macOS contact elevation shadow.
    shadow_mask = Image.new("L", (size, size), 0)
    shadow_offset = int(round(size * 0.014))
    ImageDraw.Draw(shadow_mask).rounded_rectangle(
        (pad, pad + shadow_offset, size - pad, size - pad + shadow_offset),
        radius=radius,
        fill=76,
    )
    shadow_blur = shadow_mask.filter(ImageFilter.GaussianBlur(radius=size * 0.022))
    shadow_layer = Image.new("RGBA", (size, size), (4, 7, 16, 255))
    shadow_layer.putalpha(shadow_blur)
    canvas.alpha_composite(shadow_layer)

    # 2. Constitutional Obsidian squircle gradient (#141928 -> #080B14).
    grad = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    grad_px = grad.load()
    for y in range(size):
        ty = max(0.0, min(1.0, (y - pad) / max(1, tile_size)))
        r = int(round(20 - 12 * ty))
        g = int(round(25 - 14 * ty))
        b = int(round(40 - 20 * ty))
        for x in range(size):
            grad_px[x, y] = (r, g, b, 255)

    hi_mask = Image.new("L", (size * 2, size * 2), 0)
    ImageDraw.Draw(hi_mask).rounded_rectangle(
        (pad * 2, pad * 2, (size - pad) * 2, (size - pad) * 2),
        radius=radius * 2,
        fill=255,
    )
    grad.putalpha(hi_mask.resize((size, size), Image.Resampling.LANCZOS))
    canvas.alpha_composite(grad)

    # 3. Render crisp 2x supersampled Civic Aperture geometry & subtle Tricolour hairline.
    hi = Image.new("RGBA", (size * 2, size * 2), (0, 0, 0, 0))
    d = ImageDraw.Draw(hi)
    s = 2

    # Outer Saffron specular border
    d.rounded_rectangle(
        (pad * s, pad * s, (size - pad) * s, (size - pad) * s),
        radius=radius * s,
        outline=(255, 153, 51, 108),
        width=10 * s,
    )

    # Subtle top Tricolour civic hairline
    hair_y = int(round((pad + tile_size * 0.115) * s))
    seg_w = int(round(tile_size * 0.17 * s))
    gap = int(round(16 * s))
    cx = size  # center in 2x coordinates
    d.line((cx - seg_w - gap - seg_w // 2, hair_y, cx - gap - seg_w // 2, hair_y), fill=(255, 153, 51, 240), width=14 * s)
    d.line((cx - seg_w // 2, hair_y, cx + seg_w // 2, hair_y), fill=(248, 250, 252, 224), width=14 * s)
    d.line((cx + gap + seg_w // 2, hair_y, cx + seg_w + gap + seg_w // 2, hair_y), fill=(34, 168, 85, 240), width=14 * s)

    # Outer Civic Aperture ring (Saffron top-left, Ashoka Navy core, Forest Green bottom-right)
    cy = int(round((size * 0.525) * s))
    r_outer = int(round(tile_size * 0.30 * s))
    r_navy = int(round(tile_size * 0.20 * s))
    r_core = int(round(tile_size * 0.072 * s))
    r_pupil = int(round(tile_size * 0.028 * s))

    outer_box = (cx - r_outer, cy - r_outer, cx + r_outer, cy + r_outer)
    d.arc(outer_box, start=180, end=330, fill=(255, 153, 51, 255), width=26 * s)
    d.arc(outer_box, start=330, end=45, fill=(248, 250, 252, 235), width=26 * s)
    d.arc(outer_box, start=45, end=180, fill=(34, 168, 85, 255), width=26 * s)

    navy_box = (cx - r_navy, cy - r_navy, cx + r_navy, cy + r_navy)
    d.ellipse(navy_box, outline=(79, 116, 214, 255), width=20 * s)

    # 8-spoke Dharmic optical compass
    for idx in range(8):
        ang = math.radians(idx * 45.0)
        x1 = cx + math.cos(ang) * (r_core * 1.45)
        y1 = cy + math.sin(ang) * (r_core * 1.45)
        x2 = cx + math.cos(ang) * (r_navy * 0.94)
        y2 = cy + math.sin(ang) * (r_navy * 0.94)
        d.line((x1, y1, x2, y2), fill=(123, 156, 240, 255), width=14 * s)

    # Central Saffron Lens Core
    d.ellipse((cx - r_core, cy - r_core, cx + r_core, cy + r_core), fill=(255, 153, 51, 255))
    d.ellipse((cx - r_pupil, cy - r_pupil, cx + r_pupil, cy + r_pupil), fill=(20, 11, 2, 255))

    canvas.alpha_composite(hi.resize((size, size), Image.Resampling.LANCZOS))
    return canvas


def build_from_canonical_png(logo_png_path: pathlib.Path, size: int = 1024) -> Image.Image:
    """Composite Human-delivered canonical Logo/Rashtreeya.png onto a HIG macOS squircle."""
    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    pad = int(round(size * 0.09765625))
    tile_size = size - pad * 2
    radius = int(round(tile_size * 0.225))

    shadow_mask = Image.new("L", (size, size), 0)
    shadow_offset = int(round(size * 0.014))
    ImageDraw.Draw(shadow_mask).rounded_rectangle(
        (pad, pad + shadow_offset, size - pad, size - pad + shadow_offset),
        radius=radius,
        fill=70,
    )
    shadow_layer = Image.new("RGBA", (size, size), (8, 11, 20, 255))
    shadow_layer.putalpha(shadow_mask.filter(ImageFilter.GaussianBlur(radius=size * 0.022)))
    canvas.alpha_composite(shadow_layer)

    tile = Image.new("RGBA", (size, size), (248, 250, 252, 255))
    hi_mask = Image.new("L", (size * 2, size * 2), 0)
    ImageDraw.Draw(hi_mask).rounded_rectangle(
        (pad * 2, pad * 2, (size - pad) * 2, (size - pad) * 2),
        radius=radius * 2,
        fill=255,
    )
    tile.putalpha(hi_mask.resize((size, size), Image.Resampling.LANCZOS))
    canvas.alpha_composite(tile)

    logo = Image.open(logo_png_path).convert("RGBA")
    target_px = int(round(tile_size * 0.90))
    logo_resized = logo.resize((target_px, target_px), Image.Resampling.LANCZOS)
    offset = (size - target_px) // 2
    canvas.alpha_composite(logo_resized, (offset, offset))
    return canvas


def png_bytes(img: Image.Image) -> bytes:
    buf = io.BytesIO()
    img.save(buf, format="PNG", optimize=True)
    return buf.getvalue()


def main() -> int:
    if len(sys.argv) < 2 or len(sys.argv) > 3:
        print(f"Usage: {sys.argv[0]} <output.icns> [optional-preview-1024.png]", file=sys.stderr)
        return 2

    out_icns = pathlib.Path(sys.argv[1]).resolve()
    out_icns.parent.mkdir(parents=True, exist_ok=True)

    script_dir = pathlib.Path(__file__).resolve().parent
    repo_root = script_dir.parent.parent.parent
    canonical_logo_png = repo_root / "Logo" / "Rashtreeya.png"

    if canonical_logo_png.is_file():
        master = build_from_canonical_png(canonical_logo_png, size=1024)
        source_label = canonical_logo_png.name
    else:
        master = build_logo_slot_fallback(size=1024)
        source_label = "Rashtreeya Logo Slot (Civic Aperture fallback pending Logo/Rashtreeya.png)"

    if len(sys.argv) == 3:
        preview_path = pathlib.Path(sys.argv[2]).resolve()
        preview_path.parent.mkdir(parents=True, exist_ok=True)
        master.save(preview_path, format="PNG", optimize=True)

    icns_entries = [
        (b"icp4", 16),
        (b"icp5", 32),
        (b"ic11", 32),
        (b"icp6", 64),
        (b"ic12", 64),
        (b"ic07", 128),
        (b"ic08", 256),
        (b"ic13", 256),
        (b"ic09", 512),
        (b"ic14", 512),
        (b"ic10", 1024),
    ]

    png_cache: dict[int, bytes] = {}
    body = bytearray()
    for tag, px in icns_entries:
        if px not in png_cache:
            layer = master if px == 1024 else master.resize((px, px), Image.Resampling.LANCZOS)
            png_cache[px] = png_bytes(layer)
        payload = png_cache[px]
        body.extend(tag)
        body.extend(struct.pack(">I", len(payload) + 8))
        body.extend(payload)

    icns_bytes = b"icns" + struct.pack(">I", len(body) + 8) + bytes(body)
    out_icns.write_bytes(icns_bytes)

    print(
        f"Generated {out_icns} from {source_label} "
        f"({len(icns_bytes)} bytes, {len(icns_entries)} Retina ICNS layers)"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
