#!/usr/bin/env python3
"""Дополняет PNG прозрачными точками справа и снизу до размеров, кратных 4: иначе Unity не сжимает картинку и игра долго качается.
Запуск: python3 unity/Tools~/pad4.py unity/Assets/Resources/Art/Kit unity/Assets/Resources/Art/Portraits2"""
import os, struct, sys, zlib

def chunks(d):
    i = 8
    while i < len(d):
        n, = struct.unpack('>I', d[i:i+4]); yield d[i+4:i+8], d[i+8:i+8+n]; i += 12 + n

def pad(p):
    d = open(p, 'rb').read(); idat = b''
    for t, c in chunks(d):
        if t == b'IHDR': w, h, bd, ct, _, _, il = struct.unpack('>IIBBBBB', c)
        elif t == b'IDAT': idat += c
    W, H = (w + 3) // 4 * 4, (h + 3) // 4 * 4
    if (W, H) == (w, h): return False
    if bd != 8 or ct not in (2, 6) or il: print('пропуск (формат)', p); return False
    b = 4 if ct == 6 else 3; st = w * b; raw = zlib.decompress(idat); prev = bytearray(st); out = bytearray()
    for y in range(h):
        f = raw[y*(st+1)]; r = bytearray(raw[y*(st+1)+1:(y+1)*(st+1)])
        for x in range(st):
            a = r[x-b] if x >= b else 0; u = prev[x]; c = prev[x-b] if x >= b else 0
            if f == 1: r[x] = (r[x]+a) & 255
            elif f == 2: r[x] = (r[x]+u) & 255
            elif f == 3: r[x] = (r[x]+(a+u)//2) & 255
            elif f == 4:
                q = a+u-c; pa, pb, pc = abs(q-a), abs(q-u), abs(q-c); r[x] = (r[x]+(a if pa <= pb and pa <= pc else u if pb <= pc else c)) & 255
        prev = r
        # RGB без прозрачности дополняем повтором края
        out += b'\0' + r + (r[-b:-1] + b'\0' if b == 4 else r[-b:]) * (W - w)
    last = (bytes(prev) + bytes(prev[-b:]) * (W - w)) if b == 3 else bytes(W * b)
    out += (b'\0' + last) * (H - h)
    ck = lambda t, c: struct.pack('>I', len(c)) + t + c + struct.pack('>I', zlib.crc32(t + c))
    open(p, 'wb').write(b'\x89PNG\r\n\x1a\n' + ck(b'IHDR', struct.pack('>IIBBBBB', W, H, 8, ct, 0, 0, 0)) + ck(b'IDAT', zlib.compress(bytes(out), 9)) + ck(b'IEND', b''))
    return True

n = 0
for root in sys.argv[1:]:
    for dp, _, fs in os.walk(root):
        for f in fs:
            if f.endswith('.png'): n += pad(os.path.join(dp, f))
print('дополнено', n)
