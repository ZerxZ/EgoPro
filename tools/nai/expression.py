"""为同一张 832 × 1216 透明立绘准备 NAI 5 局部重绘请求。"""
from base64 import b64encode
from pathlib import Path
import struct
import zlib

from .inspect_png import inspect_png


def mask_data(width, height, areas):
    """原图像素坐标的椭圆。服务端以 8 × 8 像素为一个潜空间单元。"""
    def chunk(name, data):
        return struct.pack(">I", len(data)) + name + data + struct.pack(">I", zlib.crc32(name + data))

    w, h = width // 8, height // 8
    raw = bytearray()
    for y in range(h):
        raw.append(0)
        for x in range(w):
            inside = any(((8*x+4-cx)/rx)**2 + ((8*y+4-cy)/ry)**2 <= 1 for cx, cy, rx, ry in areas)
            raw.extend(b"\xff" * 4 if inside else b"\x00" * 4)
    header = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b"")


def prepare(source: Path, regions):
    # 既有立绘保持原姿势和原边距，避免切表情时身体位移。
    if not regions or not inspect_png(source, "portrait", fixed_pose=True):
        raise ValueError("局部重绘需要合规的透明近景立绘和 --region 中心X 中心Y 半宽 半高。")
    for x, y, rx, ry in regions:
        if not (8 <= rx <= 180 and 8 <= ry <= 180 and rx <= x <= 832-rx and ry <= y <= 1216-ry):
            raise ValueError("超出立绘或表情范围。")
    return dict(image=b64encode(source.read_bytes()).decode("ascii"),
                mask=b64encode(mask_data(832, 1216, regions)).decode("ascii"),
                strength=0.8, noise=0.0)
