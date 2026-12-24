"""Crop the MOI nationwide, north-up 20 m GeoTIFF (unpacked .tif + .tfw).
Usage: python3 tools/import_taipei.py path/to/DEM.tif [output.bytes]
Requires Pillow. Does not fetch data or extract archives.
"""
import argparse
import math
from pathlib import Path
from struct import pack, unpack
from PIL import Image

EAST, NORTH, STEP, RADIUS = 306200, 2774600, 20, 200
SIDE = 2 * RADIUS + 1
DEFAULT = Path(__file__).resolve().parents[1] / 'Assets/Resources/Atlas/Taipei.bytes'


def crop(path):
    dx, ry, rx, dy, x, y = map(float, path.with_suffix('.tfw').read_text().split())
    if (dx, ry, rx, dy) != (STEP, 0, 0, -STEP):
        raise ValueError('Expected north-up TWD97 TM2 121, 20 metre spacing')
    col, row = (EAST-x)/dx, (NORTH-y)/dy
    if not col.is_integer() or not row.is_integer():
        raise ValueError('Target is not on the source lattice')
    left, top = int(col)-RADIUS, int(row)-RADIUS
    # Inspect tags only. Stream the selected row ranges instead of decoding Taiwan into RAM.
    Image.MAX_IMAGE_PIXELS = 220_000_000
    with Image.open(path) as src:
        if src.format != 'TIFF' or src.mode != 'F' or min(left, top) < 0 or \
                left+SIDE > src.width or top+SIDE > src.height:
            raise ValueError('Expected a Float32 GeoTIFF covering Taipei')
        tags = src.tag_v2
        if tags[259] != 1 or tags[278] != 1 or tags[339] != (3,) or tags[258] != (32,):
            raise ValueError('Expected uncompressed, single row Float32 strips')
        if tags[33550][:2] != (STEP, STEP) or tags[33922][:5] != (0, 0, 0, x, y):
            raise ValueError('World file differs from TIFF registration')
        offsets = tags[273]
        nodata = float(tags[42113])
    result = bytearray(pack('<4siii', b'TW20', EAST, NORTH, SIDE))
    with path.open('rb') as stream:
        if stream.read(4) != b'II*\0':
            raise ValueError('Expected little-endian TIFF')
        for j in reversed(range(top, top+SIDE)):
            stream.seek(offsets[j]+left*4)
            data = stream.read(SIDE*4)
            if any(v == nodata or not math.isfinite(v) or not -100 <= v <= 4000
                   for v in unpack(f'<{SIDE}f', data)):
                raise ValueError(f'Missing or invalid terrain in source row {j}')
            result.extend(data)
    return result


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('source', type=Path)
    parser.add_argument('output', type=Path, nargs='?', default=DEFAULT)
    args = parser.parse_args()
    data = crop(args.source)
    args.output.write_bytes(data)
    print(f'{args.output}: {SIDE} x {SIDE} samples, {len(data)} bytes')
