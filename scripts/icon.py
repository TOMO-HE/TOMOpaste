"""Build the TOMOpaste dot-matrix app mark with the Python standard library."""
import math
import struct
import zlib
from pathlib import Path

ASSETS = Path(__file__).resolve().parents[1] / "assets"
DOTS = [(0.205 + x * .096, .24 + y * .096)
        for y, row in enumerate(("11111", "00100", "00100", "00100", "00100"))
        for x, filled in enumerate(row) if filled == "1"]


def png(size):
    bitmap = bytearray()
    for row in range(size):
        bitmap.append(0)
        for col in range(size):
            x, y = (col + .5) / size, (row + .5) / size
            corner = math.hypot(max(0, abs(x-.5)-.33), max(0, abs(y-.5)-.33))
            alpha = round(255 * max(0, min(1, (.14-corner)*size+.5)))
            rgb = (21, 22, 25)
            if any(math.hypot(x-dx, y-dy) < .035 for dx, dy in DOTS):
                rgb = (242, 243, 245)
            if ((.67 < x < .87 and (.45 < y < .48 or .72 < y < .75)) or
                    (.45 < y < .75 and (.67 < x < .70 or .84 < x < .87))):
                rgb = (160, 166, 178)
            if math.hypot(x-.80, y-.71) < .065:
                rgb = (255, 72, 80)
            bitmap.extend((*rgb, alpha))

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(bitmap, 9)) + chunk(b"IEND", b""))


frames = [(size, png(size)) for size in (16, 32, 48, 64, 128, 256)]
ico = bytearray(struct.pack("<HHH", 0, 1, len(frames)))
offset = 6 + len(frames) * 16
for size, data in frames:
    ico.extend(struct.pack("<BBBBHHII", size % 256, size % 256, 0, 0, 1, 32, len(data), offset))
    offset += len(data)
(ASSETS / "tomo.ico").write_bytes(ico + b"".join(data for _, data in frames))
(ASSETS / "tomo.png").write_bytes(frames[-1][1])
icns = b"".join(tag + struct.pack(">I", len(data) + 8) + data
                for tag, data in [(b"icp4", frames[0][1]), (b"icp5", frames[1][1]),
                                  (b"ic07", frames[4][1]), (b"ic08", frames[5][1]),
                                  (b"ic09", png(512))])
(ASSETS / "tomo.icns").write_bytes(b"icns" + struct.pack(">I", len(icns) + 8) + icns)
