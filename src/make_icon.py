"""Draws the launcher icon (original artwork) and writes app.ico + docs/images/icon.png.
Pure Python, no dependencies. Run: python tools_make_icon.py"""
import math, struct, zlib, os

BG = (27, 30, 37)        # #1B1E25
AMBER = (242, 169, 59)   # #F2A93B
DARK = (20, 22, 27)      # #14161B

def coverage(x, y):
    """Return (bg_alpha, color) for a point in unit space [0,1]^2."""
    # Rounded square tile
    r = 0.22
    cx = min(max(x, r), 1 - r); cy = min(max(y, r), 1 - r)
    if (x - cx) ** 2 + (y - cy) ** 2 > r * r:
        return None
    # "D": vertical bar + half ring
    bar = 0.24 <= x <= 0.36 and 0.20 <= y <= 0.80
    dx, dy = x - 0.44, y - 0.50
    d = math.hypot(dx, dy)
    ring = dx >= 0 and 0.18 <= d <= 0.30
    top = 0.36 <= x <= 0.44 and (0.20 <= y <= 0.32 or 0.68 <= y <= 0.80)
    # play triangle inside the D
    tx, ty = x - 0.40, y - 0.50
    tri = tx >= 0 and abs(ty) <= 0.11 - tx * 0.6 and tx <= 0.18
    if tri:
        return AMBER
    if bar or ring or top:
        return AMBER
    return BG

def render(size, ss=4):
    rows = []
    for py in range(size):
        row = bytearray()
        for px in range(size):
            acc = [0, 0, 0, 0]
            for sy in range(ss):
                for sx in range(ss):
                    c = coverage((px + (sx + .5) / ss) / size, (py + (sy + .5) / ss) / size)
                    if c is None: continue
                    acc[0] += c[0]; acc[1] += c[1]; acc[2] += c[2]; acc[3] += 255
            n = ss * ss
            a = acc[3] // n
            if a:
                k = acc[3] // 255
                row += bytes((acc[0] // k, acc[1] // k, acc[2] // k, a))
            else:
                row += b"\0\0\0\0"
        rows.append(bytes(row))
    return rows

def png(size):
    rows = render(size)
    raw = b"".join(b"\0" + r for r in rows)
    def chunk(t, d): return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))

here = os.path.dirname(os.path.abspath(__file__))
sizes = [16, 24, 32, 48, 64, 128, 256]
images = [png(s) for s in sizes]
header = struct.pack("<HHH", 0, 1, len(sizes))
offset = 6 + 16 * len(sizes)
entries = b""
for s, img in zip(sizes, images):
    entries += struct.pack("<BBBBHHII", s % 256, s % 256, 0, 0, 1, 32, len(img), offset)
    offset += len(img)
open(os.path.join(here, "app.ico"), "wb").write(header + entries + b"".join(images))
open(os.path.join(here, "..", "docs", "images", "icon.png"), "wb").write(images[-1])
print("wrote app.ico and docs/images/icon.png")
