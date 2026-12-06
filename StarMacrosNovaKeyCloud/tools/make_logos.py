#!/usr/bin/env python3
"""Generate the app + web logos from the new Star Technologies artwork.

The source JPEGs have a pure black background.  We remove only the black that
is connected to the border so the dark facets inside the star/letters stay
intact, then resize with premultiplied alpha to avoid dark fringes.

Usage:
    python tools/make_logos.py --preview-only
    python tools/make_logos.py
"""
from __future__ import annotations

import argparse
import base64
import struct
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
DOWNLOADS = Path.home() / "Downloads"
DEFAULT_STAR = DOWNLOADS / "WhatsApp Image 2026-12-03 at 15.50.31.jpeg"
DEFAULT_BRAND = DOWNLOADS / "WhatsApp Image 2026-12-03 at 15.50.31 (1).jpeg"
DEFAULT_PREVIEW = Path.home() / "AppData/Local/Temp/opencode/smkc-logo-preview.png"

SENTINELS = [
    (247, 0, 239), (0, 247, 173), (239, 0, 247), (0, 173, 247),
    (247, 13, 229), (13, 247, 165), (229, 13, 247), (0, 165, 239),
    (239, 29, 211), (29, 239, 151), (211, 29, 239), (0, 151, 229),
]

# Outer silhouette of the 3D star (no swooshes).  Keeping the star alone gives
# a clean mark that reads at 16-32 px and leaves the dark 3D facets intact.
STAR_POLYGON = [
    (626, 205), (805, 420), (1125, 468), (845, 670), (995, 865),
    (655, 730), (365, 865), (415, 670), (190, 468), (485, 420),
]


def content_bbox(im: Image.Image, threshold: int = 6) -> tuple[int, int, int, int]:
    arr = np.asarray(im.convert("RGB"), dtype=np.uint8)
    lum = arr.max(axis=2)
    ys, xs = np.where(lum > threshold)
    if len(xs) == 0:
        return (0, 0, im.width, im.height)
    return (int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1)


def cutout_black(im: Image.Image, thresh: int = 36,
                 feather_lo: float = 20.0, feather_hi: float = 82.0) -> Image.Image:
    """Return RGBA with the border-connected black background removed."""
    im = im.convert("RGB")
    w, h = im.size
    work = im.copy()

    # Seed from every border quarter.  The glow tails touch the image edges,
    # so a single corner flood fill is not always enough.
    seeds = []
    for x in range(0, w, max(1, w // 24)):
        seeds.append((x, 0))
        seeds.append((x, h - 1))
    for y in range(0, h, max(1, h // 24)):
        seeds.append((0, y))
        seeds.append((w - 1, y))

    idx = 0
    for seed in seeds:
        px = work.getpixel(seed)
        if px in SENTINELS:
            continue
        try:
            ImageDraw.floodfill(work, seed, SENTINELS[idx % len(SENTINELS)], thresh=thresh)
            idx += 1
        except Exception:
            pass

    filled = np.asarray(work, dtype=np.uint8)
    rgb = np.asarray(im, dtype=np.uint8)
    bg = np.zeros((h, w), dtype=bool)
    for color in SENTINELS:
        bg |= np.all(filled == np.array(color, dtype=np.uint8), axis=2)

    alpha = np.where(bg, 0.0, 255.0).astype(np.float32)
    lum = rgb.max(axis=2).astype(np.float32)

    # Feather the first ring around the removed background: the glow fades out
    # instead of ending in a hard, dark cut.
    padded = np.pad(bg, 1, constant_values=False)
    neighbour_bg = (padded[:-2, 1:-1] | padded[2:, 1:-1] |
                    padded[1:-1, :-2] | padded[1:-1, 2:])
    rim = (~bg) & neighbour_bg
    soft = np.clip((lum - feather_lo) / (feather_hi - feather_lo), 0.0, 1.0) * 255.0
    alpha[rim] = np.minimum(alpha[rim], soft[rim])
    alpha[bg] = 0.0

    out = np.dstack([rgb.astype(np.float32), alpha])
    return Image.fromarray(np.clip(np.rint(out), 0, 255).astype(np.uint8), "RGBA")


def star_icon(im: Image.Image, blur: int = 6) -> Image.Image:
    """Cut the star out with its hand-traced silhouette, dropping the swooshes."""
    mask = Image.new("L", im.size, 0)
    ImageDraw.Draw(mask).polygon(STAR_POLYGON, fill=255)
    mask = mask.filter(ImageFilter.GaussianBlur(blur))
    out = im.convert("RGBA")
    out.putalpha(mask)
    # Centre the crop on the star itself, not on the wide swoosh tails.
    xs = [p[0] for p in STAR_POLYGON]
    ys = [p[1] for p in STAR_POLYGON]
    cx, cy = (min(xs) + max(xs)) // 2, (min(ys) + max(ys)) // 2
    side = 1000
    x0 = min(max(0, cx - side // 2), max(0, out.width - side))
    y0 = min(max(0, cy - side // 2), max(0, out.height - side))
    return out.crop((x0, y0, x0 + side, y0 + side))


def add_glow(im: Image.Image, radius: int = 26, opacity: float = 0.52,
             color: tuple[int, int, int] = (255, 196, 20)) -> Image.Image:
    """Restore a soft gold halo around the masked star."""
    mask = im.getchannel("A").filter(ImageFilter.GaussianBlur(radius))
    mask = mask.point(lambda value: int(value * opacity))
    glow = Image.new("RGBA", im.size, color + (0,))
    glow.putalpha(mask)
    return Image.alpha_composite(glow, im)


def resize_premultiplied(im: Image.Image, size: tuple[int, int]) -> Image.Image:
    """LANCZOS resize in premultiplied-alpha space (no dark halos)."""
    arr = np.asarray(im.convert("RGBA"), dtype=np.float32) / 255.0
    a = arr[..., 3]
    pre = np.dstack([arr[..., 0] * a, arr[..., 1] * a, arr[..., 2] * a, a])
    out = np.zeros((size[1], size[0], 4), dtype=np.float32)
    for channel in range(4):
        plane = Image.fromarray(pre[..., channel].astype(np.float32), mode="F")
        out[..., channel] = np.asarray(plane.resize(size, Image.Resampling.LANCZOS))
    out_a = np.clip(out[..., 3], 0.0, 1.0)
    out_rgb = np.clip(out[..., :3], 0.0, out_a[..., None])
    safe = np.where(out_a > 1e-6, out_a, 1.0)
    out_rgb = out_rgb / safe[..., None]
    result = np.dstack([out_rgb, out_a])
    return Image.fromarray(np.rint(np.clip(result, 0.0, 1.0) * 255.0).astype(np.uint8), "RGBA")


def bmp_frame(im: Image.Image) -> bytes:
    """32-bit BMP/DIB icon frame with an AND mask (maximum compatibility)."""
    im = im.convert("RGBA")
    w, h = im.size
    arr = np.asarray(im, dtype=np.uint8)
    xor = arr[:, :, [2, 1, 0, 3]][::-1].tobytes()

    row_bytes = ((w + 31) // 32) * 4
    mask = bytearray(row_bytes * h)
    alpha = arr[:, :, 3]
    for y in range(h):
        src_y = h - 1 - y
        row = y * row_bytes
        for x in range(w):
            if alpha[src_y, x] < 128:
                mask[row + (x >> 3)] |= 0x80 >> (x & 7)

    header = struct.pack("<IiiHHIIiiII", 40, w, h * 2, 1, 32, 0, w * h * 4, 0, 0, 0, 0)
    return header + xor + bytes(mask)


def save_ico(im: Image.Image, path: Path, sizes: list[int] | None = None) -> None:
    """Write a mixed BMP/PNG ICO: small frames as DIB, large ones as PNG."""
    sizes = sizes or [16, 24, 32, 48, 64, 128, 256]
    frames: list[tuple[int, bytes]] = []
    for size in sizes:
        frame = im if size == im.width else resize_premultiplied(im, (size, size))
        # DIB frames for every size: GDI+ (System.Drawing) ignores the PNG
        # frame at 256 px and would fall back to a blurry 128 px image.
        frames.append((size, bmp_frame(frame)))

    directory = bytearray(struct.pack("<HHH", 0, 1, len(frames)))
    offset = 6 + 16 * len(frames)
    for size, data in frames:
        directory += struct.pack("<BBBBHHII", size if size < 256 else 0,
                                 size if size < 256 else 0, 0, 0, 1, 32,
                                 len(data), offset)
        offset += len(data)
    path.write_bytes(bytes(directory) + b"".join(data for _, data in frames))


def write_assets_js(star_png: Path, brand_png: Path, favicon_ico: Path, out: Path) -> None:
    star = base64.b64encode(star_png.read_bytes()).decode("ascii")
    brand = base64.b64encode(brand_png.read_bytes()).decode("ascii")
    favicon = base64.b64encode(favicon_ico.read_bytes()).decode("ascii")
    out.write_text(
        "// Generated by tools/make_logos.py - do not edit by hand.\n"
        f'export const STAR_PNG_BASE64 = "{star}";\n'
        f'export const BRAND_PNG_BASE64 = "{brand}";\n'
        f'export const FAVICON_ICO_BASE64 = "{favicon}";\n',
        encoding="utf-8",
    )


def preview(star: Image.Image, brand: Image.Image, path: Path) -> None:
    canvas = Image.new("RGB", (1120, 720), (10, 10, 11))
    draw = ImageDraw.Draw(canvas)
    draw.rectangle((0, 0, 560, 720), fill=(246, 243, 235))
    draw.text((24, 18), "Claro", fill=(30, 30, 30))
    draw.text((584, 18), "Oscuro", fill=(247, 243, 228))

    big = resize_premultiplied(star, (420, 420))
    canvas.paste(big, (70, 60), big)
    canvas.paste(big, (630, 60), big)

    # Actual icon sizes, upscaled with nearest for inspection.
    x = 30
    for size in (16, 24, 32, 48, 64):
        small = resize_premultiplied(star, (size, size))
        scale = 4
        shown = small.resize((size * scale, size * scale), Image.Resampling.NEAREST)
        canvas.paste(shown, (x, 520), shown)
        draw.text((x, 500), f"{size}px", fill=(30, 30, 30))
        x += size * scale + 20

    bw = 500
    bmark = resize_premultiplied(brand, (bw, round(bw * brand.height / brand.width)))
    canvas.paste(bmark, (40, 620 - bmark.height // 2 + 40), bmark)

    bw2 = 420
    bmark2 = resize_premultiplied(brand, (bw2, round(bw2 * brand.height / brand.width)))
    canvas.paste(bmark2, (610, 560), bmark2)

    path.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(path, format="PNG")
    print(f"preview: {path}")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--star", type=Path, default=DEFAULT_STAR)
    parser.add_argument("--brand", type=Path, default=DEFAULT_BRAND)
    parser.add_argument("--preview-only", action="store_true")
    parser.add_argument("--preview", type=Path, default=DEFAULT_PREVIEW)
    args = parser.parse_args()

    star_src = Image.open(args.star).convert("RGB")
    brand_src = Image.open(args.brand).convert("RGB")

    star = add_glow(star_icon(star_src))
    brand = cutout_black(brand_src)

    # Wordmark crop: a little breathing room around the glow.
    bx0, by0, bx1, by1 = content_bbox(brand_src, 4)
    margin = 28
    brand = brand.crop((max(0, bx0 - margin), max(0, by0 - margin),
                        min(brand.width, bx1 + margin), min(brand.height, by1 + margin)))

    if args.preview_only:
        preview(star, brand, args.preview)
        return

    assets = ROOT / "Assets"
    web_src = ROOT / "cloudflare" / "src"
    assets.mkdir(exist_ok=True)

    app_png = resize_premultiplied(star, (256, 256))
    app_png.save(assets / "StarMacros.png", format="PNG", optimize=True)
    app_png.save(assets / "StarMacrosStar.png", format="PNG", optimize=True)
    save_ico(star, assets / "StarMacros.ico")

    # JPEG version used by the old branding folder (no alpha, black backdrop).
    jpg_w = 1402
    jpg_h = round(brand.height * jpg_w / brand.width)
    flat = resize_premultiplied(brand, (jpg_w, jpg_h))
    black = Image.new("RGB", flat.size, (0, 0, 0))
    black.paste(flat, (0, 0), flat)
    black.save(assets / "StarMacros.jpg", format="JPEG", quality=94, subsampling=0)

    # Web copies are palette-quantised: visually identical at display size but
    # ~7 KB (star) and ~30 KB (wordmark) instead of 34 KB / 197 KB.
    web_star = resize_premultiplied(star, (192, 192))
    web_star = web_star.quantize(colors=256, method=Image.Quantize.FASTOCTREE,
                                 dither=Image.Dither.FLOYDSTEINBERG)
    web_star.save(web_src.parent / "star.png", format="PNG", optimize=True)

    brand_w = 600
    web_brand = resize_premultiplied(brand, (brand_w, round(brand_w * brand.height / brand.width)))
    web_brand = web_brand.quantize(colors=256, method=Image.Quantize.FASTOCTREE,
                                   dither=Image.Dither.FLOYDSTEINBERG)
    web_brand.save(web_src.parent / "brand.png", format="PNG", optimize=True)
    web_favicon = web_src.parent / "favicon.ico"
    save_ico(star, web_favicon, sizes=[16, 32, 48])

    write_assets_js(web_src.parent / "star.png", web_src.parent / "brand.png",
                    web_favicon, web_src / "assets.js")

    print(f"star app png: {(assets / 'StarMacros.png').stat().st_size} bytes")
    print(f"star ico:     {(assets / 'StarMacros.ico').stat().st_size} bytes")
    print(f"brand jpg:    {(assets / 'StarMacros.jpg').stat().st_size} bytes")
    print(f"web star png: {(web_src.parent / 'star.png').stat().st_size} bytes")
    print(f"web brand png:{(web_src.parent / 'brand.png').stat().st_size} bytes")


if __name__ == "__main__":
    main()
