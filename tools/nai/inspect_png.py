"""读取 PNG 规格及透明图的轮廓边距。不做裁切或改写。"""
import struct
import zlib

from .presets import PRESETS


def _scan_alpha(data, w, h):
    # NAI 5 的 straight_alpha 输出为非交错 8 位 RGBA。只还原 A 通道。
    stride = 4 * w + 1
    stream = zlib.decompressobj()
    raw = stream.decompress(data, stride * h + 1)
    if not stream.eof or len(raw) != stride * h:
        raise ValueError("PNG 像素数据长度异常")
    prev = bytearray(w)
    left, top, right, bottom = w, h, -1, -1
    for y in range(h):
        row = y * stride
        op = raw[row]
        if op > 4:
            raise ValueError("不支持的 PNG 行滤镜")
        alpha = bytearray(raw[row+4:row+stride:4])
        for x, val in enumerate(alpha):
            a = alpha[x-1] if x else 0
            b = prev[x]
            if op == 4:
                c = prev[x-1] if x else 0
                pa, pb, pc = abs(b-c), abs(a-c), abs(a+b-2*c)
                guess = a if pa <= pb and pa <= pc else (b if pb <= pc else c)
            else:
                guess = (0, a, b, (a+b)//2)[op]
            alpha[x] = (val + guess) & 255
            if alpha[x] >= 64:
                if x < left: left = x
                if x > right: right = x
                if y < top: top = y
                bottom = y
        prev = alpha
    if bottom < 0:
        raise ValueError("没有可见主体")
    return left, top, w-1-right, h-1-bottom


def inspect_png(path, kind, *, fixed_pose=False):
    spec = PRESETS[kind]
    blob = path.read_bytes()
    if not blob.startswith(b"\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR") or len(blob) < 33:
        raise ValueError(f"{path.name} 不是 PNG")
    w, h, depth, color, _, _, interlaced = struct.unpack_from(">IIBBBBB", blob, 16)
    print(f"{path.name}  {w} × {h}", end="  ")
    if (w, h) != (spec.width, spec.height):
        print(f"预期 {spec.width} × {spec.height}")
        return False
    if spec.alpha and (depth, color, interlaced) != (8, 6, 0):
        print("需要非交错 RGBA8")
        return False
    pixels = bytearray()
    i = 8
    while i + 12 <= len(blob):
        length, key = struct.unpack_from(">I4s", blob, i)
        end = i + length + 8
        if end+4 > len(blob) or zlib.crc32(blob[i+4:end]) != struct.unpack_from(">I", blob, end)[0]:
            raise ValueError(f"{path.name} PNG 区块损坏")
        if key == b"IDAT":
            pixels.extend(blob[i+8:end])
        if key == b"IEND":
            break
        i = end+4
    else:
        raise ValueError(f"{path.name} PNG 不完整")
    if not pixels:
        raise ValueError("PNG 没有像素")
    if spec.alpha:
        l, t, r, b = _scan_alpha(pixels, w, h)
        print(f"边距（左 上 右 下） {l} {t} {r} {b}", end="  ")
        margin = t if kind == "portrait" else min(l, t, r, b)
        if margin < 6 and not fixed_pose:
            print("主体贴边，请检查原图")
            return False
    print("OK")
    return True
