"""Packs the icon pictures from make-assets.swift into src/AgenTidy.App/Assets/AgenTidy.ico."""
import struct
from pathlib import Path

app = Path(__file__).resolve().parent.parent / "src" / "AgenTidy.App"
pictures = sorted((app / "obj" / "icon").glob("*.png"), key=lambda path: int(path.stem))
data = [path.read_bytes() for path in pictures]
offset = 6 + 16 * len(data)
header = struct.pack("<HHH", 0, 1, len(data))
for path, picture in zip(pictures, data):
    side = int(path.stem) % 256
    header += struct.pack("<BBBBHHII", side, side, 0, 0, 1, 32, len(picture), offset)
    offset += len(picture)
(app / "Assets" / "AgenTidy.ico").write_bytes(header + b"".join(data))
