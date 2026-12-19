#!/usr/bin/env python3
"""Automated sprite-sheet slicer, chroma-key remover, and dark-BG QC generator.

For 《CHRONO-ECHO // 时序回响》 Unity 2022.3 LTS asset pipeline.
Requires: Python 3.10+ and Pillow.
"""

from __future__ import annotations

import argparse
import json
import math
import sys
import tempfile
from dataclasses import dataclass
from pathlib import Path
from typing import Optional

from PIL import Image, ImageDraw, ImageFont

DEFAULT_RAW_DIR = Path(r"E:\Entertainment\game\art_raw")
DEFAULT_OUT_DIR = Path(r"E:\Entertainment\game\ChronoEchoUnity\Assets\Resources\Art\Sliced")
DEFAULT_QC_DIR = DEFAULT_RAW_DIR / "_QC"

SUPPORTED_EXTENSIONS: tuple[str, ...] = (".png", ".jpeg", ".jpg")

QC_BG_COLOR = (0x14, 0x18, 0x24, 0xFF)  # #141824
QC_GRID_COLOR = (0x44, 0x50, 0x6A, 0xFF)
QC_TEXT_COLOR = (0xC8, 0xD4, 0xE8, 0xFF)
QC_EMPTY_COLOR = (0x1E, 0x24, 0x34, 0xFF)


@dataclass(frozen=True)
class AtlasSpec:
    index: int
    name: str
    cols: int
    rows: int
    chroma_key: bool = True
    key_rows: Optional[frozenset[int]] = None

    def should_key_row(self, row: int, force_key_backgrounds: bool = False) -> bool:
        if force_key_backgrounds:
            return True
        if self.key_rows is not None:
            return row in self.key_rows
        return self.chroma_key


ATLAS_SPECS: tuple[AtlasSpec, ...] = (
    AtlasSpec(1, "Hero_Master", 8, 8, chroma_key=True),
    AtlasSpec(2, "Enemies_Master", 6, 6, chroma_key=True),
    AtlasSpec(3, "Archon_Master", 4, 4, chroma_key=True),
    AtlasSpec(4, "Tileset_Master", 8, 8, chroma_key=True),
    AtlasSpec(5, "Props_Master", 6, 6, chroma_key=True),
    AtlasSpec(6, "VFX_Master", 8, 8, chroma_key=True),
    AtlasSpec(7, "Background_Far", 1, 2, chroma_key=False, key_rows=frozenset({1})),
    AtlasSpec(8, "Background_Near", 1, 2, chroma_key=False, key_rows=frozenset({0, 1})),
)


def ensure_within_dir(target: Path, base_dir: Path) -> Path:
    """Path traversal guard: ensure target resolves strictly inside base_dir."""
    resolved_base = base_dir.resolve()
    resolved_target = target.resolve()
    if resolved_target == resolved_base:
        return resolved_target
    try:
        resolved_target.relative_to(resolved_base)
    except ValueError as exc:
        raise ValueError(
            f"Refusing to write outside output directory: {resolved_target} not in {resolved_base}"
        ) from exc
    return resolved_target


def find_atlas_file(raw_dir: Path, spec: AtlasSpec) -> Optional[Path]:
    """Find <Name>.{png,jpeg,jpg} or <01>_<Name>.{png,jpeg,jpg} (case-insensitive) in raw_dir."""
    if not raw_dir.exists():
        return None
    candidates: set[str] = set()
    for ext in SUPPORTED_EXTENSIONS:
        candidates.add(f"{spec.name}{ext}".lower())
        candidates.add(f"{spec.index:02d}_{spec.name}{ext}".lower())
        candidates.add(f"{spec.index}_{spec.name}{ext}".lower())
    for entry in sorted(raw_dir.iterdir()):
        if entry.is_file() and entry.name.lower() in candidates:
            return entry
    return None


def _magenta_distance(r: int, g: int, b: int) -> float:
    dr = r - 255
    db = b - 255
    return math.sqrt(dr * dr + g * g + db * db)


def remove_magenta_chroma_key(
    image: Image.Image,
    tolerance: float = 95.0,
    dark_edges: bool = False,
) -> tuple[Image.Image, int]:
    """Remove #FF00FF magenta background and suppress JPEG purple fringe spill.

    Preserves cyan, blue, white, gold, and red glow pixels by requiring strong
    magenta dominance (both R and B high, G low) when outside tight #FF00FF distance.

    Returns (processed RGBA image, count of keyed-out pixels).
    """
    rgba = image.convert("RGBA")
    width, height = rgba.size
    buf = bytearray(rgba.tobytes())
    total = width * height
    keyed_mask = bytearray(total)
    keyed_count = 0

    tol = max(0.0, float(tolerance))
    soft_tol = tol * 1.45

    # Pass 1: hard chroma-key removal for pixels near pure #FF00FF or strongly magenta-dominant.
    for i in range(total):
        off = i * 4
        r = buf[off]
        g = buf[off + 1]
        b = buf[off + 2]
        a = buf[off + 3]
        if a == 0:
            keyed_mask[i] = 1
            continue
        dist = _magenta_distance(r, g, b)
        is_magenta_dominant = r > 165 and b > 165 and g < 110 and (min(r, b) - g) > 65
        if dist <= tol or is_magenta_dominant:
            buf[off] = 0
            buf[off + 1] = 0
            buf[off + 2] = 0
            buf[off + 3] = 0
            keyed_mask[i] = 1
            keyed_count += 1

    # Thin ironwork picks up JPEG chroma bleed several pixels into the silhouette.
    # Use a fixed mask so suppression cannot spread into interior artwork.
    if dark_edges:
        from PIL import ImageFilter
        edge = Image.frombytes("L", (width, height), bytes(keyed_mask)).filter(
            ImageFilter.MaxFilter(9)
        ).tobytes()

    # Pass 2: soft JPEG fringe cleanup (despill) on pixels adjacent to removed background
    # where R > G + 25 and B > G + 25, or very close to the magenta tolerance band.
    for y in range(height):
        row_off = y * width
        for x in range(width):
            i = row_off + x
            if keyed_mask[i]:
                continue
            off = i * 4
            r = buf[off]
            g = buf[off + 1]
            b = buf[off + 2]
            a = buf[off + 3]
            if dark_edges and edge[i]:
                spill = min(r, b) - g
                # Require both channels and reject asymmetric red/blue highlights.
                if spill >= 8 and abs(r - b) <= spill + 24:
                    buf[off] = r - spill
                    buf[off + 2] = b - spill
                    # Keep dark metal opaque, fade strongly contaminated edges.
                    buf[off + 3] = round(a * max(0.12, 1 - max(0, spill - 28) / 150))
                continue
            if not (r > g + 25 and b > g + 25):
                continue

            is_border = False
            for dy in (-1, 0, 1):
                ny = y + dy
                if ny < 0 or ny >= height:
                    continue
                nrow = ny * width
                for dx in (-1, 0, 1):
                    if dx == 0 and dy == 0:
                        continue
                    nx = x + dx
                    if 0 <= nx < width and keyed_mask[nrow + nx]:
                        is_border = True
                        break
                if is_border:
                    break

            dist = _magenta_distance(r, g, b)
            excess = min(r, b) - g
            if is_border and excess > 25:
                # Suppress magenta fringe halo on border pixels while preserving luminance.
                magenta_strength = max(0.0, min(1.0, (excess - 25) / 140.0))
                new_r = int(round(r - excess * (0.65 + 0.35 * magenta_strength)))
                new_b = int(round(b - excess * (0.65 + 0.35 * magenta_strength)))
                buf[off] = max(0, min(255, new_r))
                buf[off + 1] = g
                buf[off + 2] = max(0, min(255, new_b))
                if dist <= soft_tol or (r > 130 and b > 130 and g < 120):
                    alpha_factor = max(0.15, min(1.0, 1.0 - 0.75 * magenta_strength))
                    buf[off + 3] = int(round(a * alpha_factor))
            elif dist <= soft_tol and soft_tol > tol and g < 120:
                despill_strength = max(0.0, 1.0 - (dist - tol) / max(1.0, soft_tol - tol))
                new_r = int(round(r - excess * despill_strength))
                new_b = int(round(b - excess * despill_strength))
                buf[off] = max(0, min(255, new_r))
                buf[off + 1] = g
                buf[off + 2] = max(0, min(255, new_b))
                alpha_factor = max(0.15, min(1.0, (dist - tol) / (soft_tol - tol)))
                buf[off + 3] = int(round(a * alpha_factor))

    result = Image.frombytes("RGBA", (width, height), bytes(buf))
    return result, keyed_count


def parse_size(value: str) -> tuple[int, int]:
    parts = value.lower().split("x")
    if len(parts) != 2:
        raise argparse.ArgumentTypeError(f"Invalid size '{value}', expected WxH (e.g. 64x64)")
    try:
        w, h = int(parts[0]), int(parts[1])
    except ValueError as exc:
        raise argparse.ArgumentTypeError(f"Invalid integer dimensions in '{value}'") from exc
    if w <= 0 or h <= 0:
        raise argparse.ArgumentTypeError("Resize dimensions must be positive integers")
    return w, h


def _load_qc_font(size: int = 12) -> ImageFont.ImageFont:
    try:
        return ImageFont.load_default(size=size)
    except TypeError:
        return ImageFont.load_default()


def build_qc_contact_sheet(
    cells: list[Optional[Image.Image]],
    cols: int,
    rows: int,
    cell_w: int,
    cell_h: int,
    atlas_name: str,
    out_path: Path,
) -> None:
    """Render a dark-background (#141824) QC contact sheet with grid lines and indices."""
    pad = 2
    sheet_w = cols * (cell_w + pad) + pad
    sheet_h = rows * (cell_h + pad) + pad
    sheet = Image.new("RGBA", (sheet_w, sheet_h), QC_BG_COLOR)
    draw = ImageDraw.Draw(sheet)
    font = _load_qc_font(size=max(10, min(16, cell_h // 8)))

    for idx in range(cols * rows):
        col = idx % cols
        row = idx // cols
        x0 = pad + col * (cell_w + pad)
        y0 = pad + row * (cell_h + pad)
        x1 = x0 + cell_w - 1
        y1 = y0 + cell_h - 1

        cell_img = cells[idx] if idx < len(cells) else None
        if cell_img is None:
            draw.rectangle([x0, y0, x1, y1], fill=QC_EMPTY_COLOR, outline=QC_GRID_COLOR, width=1)
        else:
            draw.rectangle([x0, y0, x1, y1], fill=QC_BG_COLOR, outline=QC_GRID_COLOR, width=1)
            if cell_img.size != (cell_w, cell_h):
                preview = cell_img.resize((cell_w, cell_h), Image.Resampling.NEAREST)
            else:
                preview = cell_img
            sheet.alpha_composite(preview, (x0, y0))

        # Cell label badge in top-left corner
        label = f"r{row}c{col}"
        draw.text((x0 + 3, y0 + 2), label, fill=QC_TEXT_COLOR, font=font)

    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out_path, format="PNG")


def resolve_qc_dir(out_dir: Path, qc_dir: Optional[Path] = None) -> Path:
    """Resolve QC contact-sheet directory so Resources builds never bundle _QC sheets."""
    if qc_dir is not None:
        if "resources" in (part.lower() for part in qc_dir.resolve().parts):
            return DEFAULT_QC_DIR
        return qc_dir
    if any(part.lower() == "resources" for part in out_dir.resolve().parts):
        return DEFAULT_QC_DIR
    return out_dir / "_QC"


def slice_atlas(
    src_path: Path,
    spec: AtlasSpec,
    out_dir: Path,
    tolerance: float = 95.0,
    key_backgrounds: bool = False,
    nearest_resize: Optional[tuple[int, int]] = None,
    qc_dir: Optional[Path] = None,
) -> dict:
    """Slice a single atlas sheet, optionally chroma-keying per row and emitting QC sheet + manifest."""
    resolved_qc_dir = resolve_qc_dir(out_dir, qc_dir)
    atlas_out_dir = ensure_within_dir(out_dir / spec.name, out_dir)
    qc_out_path = ensure_within_dir(resolved_qc_dir / f"qc_{spec.name}.png", resolved_qc_dir)
    atlas_out_dir.mkdir(parents=True, exist_ok=True)

    with Image.open(src_path) as raw_img:
        img = raw_img.convert("RGBA")

    sheet_w, sheet_h = img.size
    cell_w = sheet_w // spec.cols
    cell_h = sheet_h // spec.rows
    if cell_w <= 0 or cell_h <= 0:
        raise ValueError(
            f"{src_path.name} ({sheet_w}x{sheet_h}) is too small for grid {spec.cols}x{spec.rows}"
        )

    qc_cells: list[Optional[Image.Image]] = []
    manifest_slices: list[dict] = []
    saved = 0
    skipped = 0
    keyed_pixels = 0
    keyed_rows: list[int] = []

    for row in range(spec.rows):
        row_keyed = spec.should_key_row(row, force_key_backgrounds=key_backgrounds)
        if row_keyed:
            keyed_rows.append(row)
        row_top = row * cell_h
        row_bottom = row_top + cell_h
        row_img = img.crop((0, row_top, cell_w * spec.cols, row_bottom))
        if row_keyed:
            row_img, row_keyed_px = remove_magenta_chroma_key(
                row_img, tolerance=tolerance, dark_edges=spec.name == "Background_Near" and row == 1
            )
            keyed_pixels += row_keyed_px

        for col in range(spec.cols):
            idx = row * spec.cols + col
            left = col * cell_w
            right = left + cell_w
            cell = row_img.crop((left, 0, right, cell_h))

            bbox = cell.getbbox()
            if bbox is None:
                skipped += 1
                qc_cells.append(None)
                continue

            if nearest_resize is not None:
                out_cell = cell.resize(nearest_resize, Image.Resampling.NEAREST)
                out_bbox = out_cell.getbbox() or (0, 0, nearest_resize[0], nearest_resize[1])
            else:
                out_cell = cell
                out_bbox = bbox

            filename = f"{spec.name}_r{row}_c{col}.png"
            slice_path = ensure_within_dir(atlas_out_dir / filename, out_dir)
            out_cell.save(slice_path, format="PNG")
            saved += 1
            qc_cells.append(out_cell)

            manifest_slices.append(
                {
                    "index": idx,
                    "row": row,
                    "col": col,
                    "filename": filename,
                    "width": out_cell.width,
                    "height": out_cell.height,
                    "chromaKeyed": row_keyed,
                    "bbox": list(out_bbox),
                }
            )

    any_keyed = len(keyed_rows) > 0
    qc_cell_w, qc_cell_h = nearest_resize if nearest_resize is not None else (cell_w, cell_h)
    build_qc_contact_sheet(
        cells=qc_cells,
        cols=spec.cols,
        rows=spec.rows,
        cell_w=qc_cell_w,
        cell_h=qc_cell_h,
        atlas_name=spec.name,
        out_path=qc_out_path,
    )

    manifest = {
        "atlas": spec.name,
        "source": str(src_path),
        "cols": spec.cols,
        "rows": spec.rows,
        "cellWidth": qc_cell_w,
        "cellHeight": qc_cell_h,
        "chromaKeyed": any_keyed,
        "keyedRows": keyed_rows,
        "tolerance": tolerance if any_keyed else None,
        "keyedPixels": keyed_pixels,
        "savedCount": saved,
        "skippedCount": skipped,
        "qcSheet": str(qc_out_path),
        "slices": manifest_slices,
    }
    manifest_path = ensure_within_dir(atlas_out_dir / "manifest.json", out_dir)
    manifest_path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8")
    return manifest


def run_self_test() -> int:
    """Synthesize a 2x2 #FF00FF test sheet and verify chroma-key, spill suppression, slicing, QC."""
    with tempfile.TemporaryDirectory(prefix="chrono_slice_selftest_") as tmp:
        tmp_root = Path(tmp)
        raw_dir = tmp_root / "raw"
        out_dir = tmp_root / "sliced"
        raw_dir.mkdir(parents=True, exist_ok=True)
        out_dir.mkdir(parents=True, exist_ok=True)

        # Build a 64x64 2x2 sheet (each cell 32x32) with #FF00FF background.
        sheet = Image.new("RGBA", (64, 64), (255, 0, 255, 255))
        draw = ImageDraw.Draw(sheet)

        protected = [(23, 190, 203), (215, 160, 49), (207, 28, 47), (54, 62, 85)]
        strip = Image.new("RGB", (8, 1))
        strip.putdata([(255, 0, 255), (52, 23, 61), (32, 20, 37), *protected, (255, 0, 255)])
        cleaned, _ = remove_magenta_chroma_key(strip, dark_edges=True)
        for x in (1, 2):
            r, g, b, a = cleaned.getpixel((x, 0))
            assert min(r, b) == g and a > 0
        for x, rgb in enumerate(protected, 3):
            assert cleaned.getpixel((x, 0)) == (*rgb, 255)
        assert resolve_qc_dir(DEFAULT_OUT_DIR, DEFAULT_OUT_DIR / "_QC") == DEFAULT_QC_DIR

        # Cell 0 (0,0): solid cyan square with a soft magenta fringe border
        draw.rectangle([7, 7, 24, 24], fill=(220, 40, 220, 255))  # soft magenta fringe
        draw.rectangle([8, 8, 23, 23], fill=(40, 220, 230, 255))  # core sprite

        # Cell 1 (1,0): warm amber diamond/box
        draw.rectangle([40, 8, 55, 23], fill=(250, 180, 50, 255))

        # Cell 2 (0,1): emerald box
        draw.rectangle([8, 40, 23, 55], fill=(60, 210, 120, 255))

        # Cell 3 (1,1): intentionally left empty (#FF00FF background only)

        test_sheet_path = raw_dir / "01_Test_Sheet.png"
        sheet.save(test_sheet_path, format="PNG")

        spec = AtlasSpec(index=1, name="Test_Sheet", cols=2, rows=2, chroma_key=True)
        found = find_atlas_file(raw_dir, spec)
        assert found == test_sheet_path, f"Expected to find {test_sheet_path}, got {found}"

        manifest = slice_atlas(
            src_path=found,
            spec=spec,
            out_dir=out_dir,
            tolerance=95.0,
        )

        assert manifest["savedCount"] == 3, f"Expected 3 saved cells, got {manifest['savedCount']}"
        assert manifest["skippedCount"] == 1, f"Expected 1 skipped empty cell, got {manifest['skippedCount']}"

        # Verify path traversal guard rejects escape attempts
        try:
            ensure_within_dir(out_dir / ".." / "escape.png", out_dir)
            raise AssertionError("Path traversal guard failed to raise ValueError")
        except ValueError:
            pass

        # Verify slice 0 has transparent corners and no pure magenta fringe left
        slice0_path = out_dir / "Test_Sheet" / manifest["slices"][0]["filename"]
        with Image.open(slice0_path) as s0:
            s0_rgba = s0.convert("RGBA")
            assert s0_rgba.getpixel((0, 0))[3] == 0, "Expected corner (0,0) to be transparent"
            assert s0_rgba.getpixel((31, 31))[3] == 0, "Expected corner (31,31) to be transparent"
            # Former fringe pixel at (7,7): either keyed transparent or despilled (R,B clamped to G)
            fringe_r, fringe_g, fringe_b, fringe_a = s0_rgba.getpixel((7, 7))
            if fringe_a > 0:
                assert fringe_r <= fringe_g and fringe_b <= fringe_g, (
                    f"Spill suppression failed at (7,7): RGBA=({fringe_r},{fringe_g},{fringe_b},{fringe_a})"
                )

        # Verify empty cell 3 has no saved file
        cell3_files = list((out_dir / "Test_Sheet").glob("*_r1_c1.png"))
        assert not cell3_files, f"Expected empty cell 3 to be skipped, found {cell3_files}"

        # Verify JPEG discovery and per-row chroma-keying (row 0 opaque, row 1 keyed)
        bg_sheet = Image.new("RGB", (32, 64), (255, 0, 255))
        bg_draw = ImageDraw.Draw(bg_sheet)
        bg_draw.rectangle([0, 0, 31, 31], fill=(255, 0, 255))  # row 0 stays opaque
        bg_draw.rectangle([8, 40, 23, 55], fill=(30, 200, 220))  # row 1 cyan shape on magenta
        bg_path = raw_dir / "Test_BG.jpeg"
        bg_sheet.save(bg_path, format="JPEG", quality=95)

        bg_spec = AtlasSpec(index=7, name="Test_BG", cols=1, rows=2, chroma_key=False, key_rows=frozenset({1}))
        found_bg = find_atlas_file(raw_dir, bg_spec)
        assert found_bg == bg_path, f"Expected to find JPEG {bg_path}, got {found_bg}"
        bg_manifest = slice_atlas(src_path=found_bg, spec=bg_spec, out_dir=out_dir, tolerance=95.0)
        assert bg_manifest["keyedRows"] == [1], f"Expected keyedRows=[1], got {bg_manifest['keyedRows']}"
        with Image.open(out_dir / "Test_BG" / "Test_BG_r0_c0.png") as r0:
            assert r0.convert("RGBA").getpixel((0, 0))[3] == 255, "Expected row 0 sky to remain opaque"
        with Image.open(out_dir / "Test_BG" / "Test_BG_r1_c0.png") as r1:
            assert r1.convert("RGBA").getpixel((0, 0))[3] == 0, "Expected row 1 magenta corner to be keyed"

        # Verify QC contact sheet exists and has #141824 dark background
        qc_path = Path(manifest["qcSheet"])
        assert qc_path.exists() and qc_path.stat().st_size > 0, "QC contact sheet missing or empty"
        with Image.open(qc_path) as qc_img:
            bg = qc_img.convert("RGBA").getpixel((0, 0))
            assert bg == QC_BG_COLOR, f"Expected QC background {QC_BG_COLOR}, got {bg}"

        # Verify manifest.json exists on disk
        manifest_file = out_dir / "Test_Sheet" / "manifest.json"
        assert manifest_file.exists(), "manifest.json not written"

        # Verify Resources out_dir routes QC sheets outside Assets/Resources to DEFAULT_QC_DIR
        assert resolve_qc_dir(DEFAULT_OUT_DIR) == DEFAULT_QC_DIR, (
            f"Expected Resources out_dir to route QC to {DEFAULT_QC_DIR}, got {resolve_qc_dir(DEFAULT_OUT_DIR)}"
        )
        custom_qc_dir = tmp_root / "custom_qc"
        custom_qc_manifest = slice_atlas(
            src_path=found,
            spec=spec,
            out_dir=out_dir,
            tolerance=95.0,
            qc_dir=custom_qc_dir,
        )
        assert Path(custom_qc_manifest["qcSheet"]).resolve().parent == custom_qc_dir.resolve(), (
            f"Expected custom --qc-dir output in {custom_qc_dir}, got {custom_qc_manifest['qcSheet']}"
        )
        assert Path(custom_qc_manifest["qcSheet"]).exists(), "Custom QC sheet not written"

    print("[PASS] slice_atlases self-test")
    return 0


def build_arg_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Slice CHRONO-ECHO sprite atlases, remove #FF00FF chroma-key, and emit dark-BG QC sheets."
    )
    parser.add_argument(
        "--raw-dir",
        type=Path,
        default=DEFAULT_RAW_DIR,
        help=f"Input directory containing raw PNG/JPEG sheets (default: {DEFAULT_RAW_DIR})",
    )
    parser.add_argument(
        "--out-dir",
        type=Path,
        default=DEFAULT_OUT_DIR,
        help=f"Output directory for sliced PNGs (default: {DEFAULT_OUT_DIR})",
    )
    parser.add_argument(
        "--qc-dir",
        type=Path,
        default=None,
        help=(
            f"Output directory for dark-BG QC contact sheets "
            f"(default: {DEFAULT_QC_DIR} when --out-dir is inside Resources, otherwise <out-dir>/_QC)"
        ),
    )
    parser.add_argument(
        "--tolerance",
        type=float,
        default=95.0,
        help="Euclidean RGB tolerance for #FF00FF chroma-key removal (default: 95)",
    )
    parser.add_argument(
        "--only",
        type=str,
        default=None,
        help="Only process a single atlas by name (case-insensitive, e.g. Hero_Master)",
    )
    parser.add_argument(
        "--key-backgrounds",
        action="store_true",
        help="Also run chroma-key removal on background layers 07-08",
    )
    parser.add_argument(
        "--nearest-resize",
        type=parse_size,
        default=None,
        help="Optional WxH nearest-neighbor cell normalization (e.g. 64x64)",
    )
    parser.add_argument(
        "--self-test",
        action="store_true",
        help="Run built-in self-test with synthetic 2x2 magenta sheet and exit",
    )
    return parser


def main(argv: Optional[list[str]] = None) -> int:
    parser = build_arg_parser()
    args = parser.parse_args(argv)

    if args.self_test:
        return run_self_test()

    only_filter = args.only.lower() if args.only else None
    specs = [s for s in ATLAS_SPECS if only_filter is None or s.name.lower() == only_filter]
    if only_filter and not specs:
        valid = ", ".join(s.name for s in ATLAS_SPECS)
        print(f"[ERROR] Unknown atlas '{args.only}'. Valid names: {valid}", file=sys.stderr)
        return 2

    processed = 0
    missing = 0
    for spec in specs:
        src = find_atlas_file(args.raw_dir, spec)
        if src is None:
            print(f"[SKIP] {spec.name} not found in {args.raw_dir}")
            missing += 1
            continue
        manifest = slice_atlas(
            src_path=src,
            spec=spec,
            out_dir=args.out_dir,
            tolerance=args.tolerance,
            key_backgrounds=args.key_backgrounds,
            nearest_resize=args.nearest_resize,
            qc_dir=args.qc_dir,
        )
        print(
            f"[OK] {spec.name}: saved={manifest['savedCount']} skipped={manifest['skippedCount']} "
            f"chromaKeyed={manifest['chromaKeyed']} keyedPixels={manifest['keyedPixels']} "
            f"qc={manifest['qcSheet']}"
        )
        processed += 1

    print(f"Done. processed={processed} missing={missing}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
