"""Раскадровки и текстуры частиц: считаются физикой, а не рисуются → Assets/Resources/Art/Fx/*.png.

Огонь и дым — двумерная модель газа (завихрения, подъём жара, остывание). Вода — капли в поле тяжести,
слитые в общую поверхность. Камни, лёд и листья — объёмные тела с настоящим светом.
Запуск: python3 sheets.py [имя ...]
"""
import os, sys
import numpy as np
from concurrent.futures import ProcessPoolExecutor
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates, zoom

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources/Art/Fx')


def ramp(v, stops):
    """Цвет по шкале: stops — [(значение, (r, g, b, a))]."""
    xs = [s[0] for s in stops]
    return np.stack([np.interp(v, xs, [s[1][k] for s in stops]) for k in range(len(stops[0][1]))], -1)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def noise(n, cells, rng, octaves=4):
    out = np.zeros((n, n)); amp = 1
    for _ in range(octaves):
        g = rng.random((cells + 3, cells + 3))
        y, x = np.mgrid[0:n, 0:n] / n * cells + 1
        out += amp * map_coordinates(g, [y, x], order=3, mode='wrap'); cells *= 2; amp *= 0.5
    out -= out.min()
    return out / out.max()


def sheet(frames, cols):
    """Кадры (h, w, 4) от 0 до 1 → один лист, слева направо и сверху вниз."""
    h, w = frames[0].shape[:2]; rows = -(-len(frames) // cols)
    big = np.zeros((rows * h, cols * w, 4))
    for i, f in enumerate(frames):
        big[i // cols * h:(i // cols + 1) * h, i % cols * w:(i % cols + 1) * w] = f
    return big


def save(name, img):
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, name + '.png'))


class Gas:
    """Газ на сетке: переносит жар и плотность, держит завихрения, убирает сжатие в частотной области."""

    def __init__(self, n):
        self.n = n; self.u = np.zeros((n, n)); self.v = np.zeros((n, n)); self.heat = np.zeros((n, n)); self.smoke = np.zeros((n, n))
        self.y, self.x = np.mgrid[0:n, 0:n].astype(float)
        k = np.fft.fftfreq(n); self.kx, self.ky = np.meshgrid(np.fft.rfftfreq(n), k); self.k2 = self.kx ** 2 + self.ky ** 2; self.k2[0, 0] = 1

    def carry(self, f, dt, order=1):
        return map_coordinates(f, [self.y - dt * self.v, self.x - dt * self.u], order=order, mode='constant')

    def step(self, dt, lift, curl, cool, thin, drag=0.0):
        w = np.gradient(self.v, axis=1) - np.gradient(self.u, axis=0)
        gy, gx = np.gradient(np.abs(w)); m = np.hypot(gx, gy) + 1e-5
        self.u += dt * curl * gy / m * w; self.v -= dt * curl * gx / m * w
        self.v -= dt * lift * self.heat                                  # ось y смотрит вниз, жар идёт вверх
        self.u, self.v = self.carry(self.u, dt) * (1 - drag * dt), self.carry(self.v, dt) * (1 - drag * dt)
        fu, fv = np.fft.rfft2(self.u), np.fft.rfft2(self.v); d = (self.kx * fu + self.ky * fv) / self.k2
        self.u, self.v = np.fft.irfft2(fu - d * self.kx, s=(self.n,) * 2), np.fft.irfft2(fv - d * self.ky, s=(self.n,) * 2)
        self.heat = np.clip(self.carry(self.heat, dt) - dt * cool * (0.25 + self.heat), 0, None)
        self.smoke = np.clip(self.carry(self.smoke, dt) - dt * thin, 0, None)


def fire():
    """Язык пламени: вспыхнул, пляшет, оторвался и догорел. 8×8 кадров."""
    n, rng, g = 256, np.random.default_rng(7), Gas(256); frames = []
    bumps = [(rng.uniform(-46, 46), rng.uniform(12, 24), rng.uniform(0, 6.3), rng.uniform(3, 8)) for _ in range(9)]; tear = noise(n, 14, rng)
    total, sub = 64, 5
    for f in range(total):
        for s in range(sub):
            t = (f + s / sub) / total; power = smooth(-0.04, 0.05, t) * (1 - smooth(0.6, 0.82, t)); src = np.zeros((n, n))
            for x, r, ph, sp in bumps:
                cx = n / 2 + x * (1 - 0.35 * t) + 9 * np.sin(ph + t * sp * 6); amp = 0.65 + 0.35 * np.sin(ph * 2 + t * sp * 9)
                src = np.maximum(src, amp * np.exp(-(((g.x - cx) / r) ** 2 + ((g.y - 212 + x * x / 130) / (r * 0.75)) ** 2)))
            src *= smooth(0.22, 0.62, np.roll(tear, int(-t * 420), 0))          # топливо рваное, иначе внизу видны шары
            g.heat = np.maximum(g.heat, src * power * 1.3); g.v -= src * power * 0.16
            g.u += (n / 2 - g.x) * 0.0009 * np.exp(-((g.y - 190) / 60) ** 2)  # воздух подсасывает к середине
            g.step(0.6, 0.56, 0.36, 0.034, 0)
        h = gaussian_filter(g.heat, 0.6)
        c = ramp(h, [(0, (.5, .03, 0, 0)), (.10, (.72, .07, .01, 0)), (.20, (.93, .20, .02, .72)), (.38, (1, .43, .04, .95)), (.62, (1, .72, .16, 1)), (.9, (1, .93, .55, 1)), (1.2, (1, 1, .88, 1))])
        c[..., 3] *= smooth(0, 14, np.minimum.reduce([g.x, n - 1 - g.x, n - 1 - g.y])) * smooth(0, 70, g.y)
        frames.append(half(c))
    save('fire', sheet(frames, 8))


def blast():
    """Взрыв: клубы раздуваются из точки, в щелях между ними светится жар, снаружи они чернеют и рвутся. 8×8 кадров."""
    n, rng = 256, np.random.default_rng(17); y, x = np.mgrid[0:n, 0:n].astype(float); k = 80; frames = []
    d = rng.normal(size=(k, 3)); d /= np.linalg.norm(d, axis=1)[:, None]; far = rng.uniform(.25, 1, k) ** .6; big = rng.uniform(.7, 1.25, k) * (1.25 - .55 * far); rough = [noise(n, 10, rng), noise(n, 22, rng)]
    for f in range(64):
        t = f / 63; R = 82 * (1 - np.exp(-t * 7.5)) + 10 * t; size = 9 + 24 * (1 - np.exp(-t * 6)) + 7 * t; top = np.full((n, n), -999.)
        warp = 1 + .34 * (np.roll(rough[0], int(-t * 50), 0) - .5) + .30 * (np.roll(rough[1], int(-t * 80), 0) - .5)
        for i in range(k):
            px, py, pz = n / 2 + d[i, 0] * R * far[i], n / 2 + d[i, 1] * R * far[i] - 16 * t, d[i, 2] * R * far[i]; r = size * big[i]; q = ((x - px) ** 2 + (y - py) ** 2) * warp ** 2
            top = np.maximum(top, np.where(q < r * r, pz + np.sqrt(np.clip(r * r - q, 0, None)), -999.))
        body = top > -900; z = np.where(body, top, -R); deep = np.clip((gaussian_filter(z, 7) - z) / (size * .55), 0, 1); light, _, nz = lit(gaussian_filter(z, .8), .8); light = np.clip(.45 + .6 * light, .25, 1)
        heat = np.clip(1.5 * np.exp(-t * 4.2) + (deep * 1.25 + .35 * (rough[1] - .5)) * np.exp(-t * 2.4) - .28 * smooth(.05, .3, t), 0, 1.4)
        glow = ramp(heat, [(0, (.10, .04, .02)), (.18, (.55, .09, .01)), (.38, (.96, .33, .03)), (.65, (1, .70, .16)), (1.0, (1, .95, .62)), (1.3, (1, 1, .92))]); hot = smooth(.08, .4, heat)[..., None]
        soot = np.array([.34, .28, .25]) * light[..., None] * (1 - .25 * t); hole = smooth(1.02 - 1.15 * smooth(.42, 1, t), 1.22 - 1.15 * smooth(.42, 1, t), 1 - rough[0] * .55 - rough[1] * .45)
        a = gaussian_filter(body.astype(float), 1.1) * (1 - hole) * (1 - .35 * smooth(.3, .9, t)) * (1 - smooth(.85, 1, t)) * smooth(0, 12, np.minimum.reduce([x, n - 1 - x, y, n - 1 - y])); frames.append(half(np.dstack([np.clip(glow * hot + soot * (1 - hot), 0, 1), a])))
    save('blast', sheet(frames, 8))


def half(c):
    """Вдвое меньше с учётом прозрачности."""
    p = c.copy(); p[..., :3] *= p[..., 3:]; p = (p[::2, ::2] + p[1::2, ::2] + p[::2, 1::2] + p[1::2, 1::2]) / 4
    p[..., :3] = np.where(p[..., 3:] > 1e-4, p[..., :3] / np.maximum(p[..., 3:], 1e-4), c[::2, ::2, :3])
    return p


def smoke():
    """Клуб пыли или дыма: раздувается и тает. Белый со своими тенями, цвет даёт частица. 6×6 кадров."""
    n, rng, g = 256, np.random.default_rng(3), Gas(256); frames = []
    r = np.hypot(g.x - n / 2, g.y - n / 2); lump = noise(n, 6, rng)
    g.smoke = smooth(104, 48, r + 74 * (lump - 0.5)) * (0.45 + 0.9 * noise(n, 9, rng)); push = np.exp(-(r / 40) ** 2) * (0.6 + 0.8 * noise(n, 5, rng)); g.heat = g.smoke * 0.16
    g.u = (g.x - n / 2) / 40 * push * 7 + 5 * (noise(n, 7, rng) - .5); g.v = (g.y - n / 2) / 40 * push * 7 + 5 * (noise(n, 7, rng) - .5)
    for f in range(36):
        for _ in range(3):
            g.u += (g.x - n / 2) / 40 * np.exp(-(r / 90) ** 2) * 0.12; g.v += (g.y - n / 2) / 40 * np.exp(-(r / 90) ** 2) * 0.12
            g.step(0.8, 0.12, 0.34, 0.004, 0.0022, 0.015)
        d = gaussian_filter(g.smoke, 3 + f * 0.12); gy, gx = np.gradient(gaussian_filter(np.minimum(d, 1), 2.2))
        light = np.clip(0.80 + 2.4 * (gy * 0.8 + gx * 0.5), 0.35, 1.05); fade = 1 - smooth(0.45, 1, f / 35)
        a = smooth(0.02, 1.0, d) * 0.9 * fade * smooth(0, 16, np.minimum.reduce([g.x, n - 1 - g.x, g.y, n - 1 - g.y]))
        frames.append(half(np.dstack([light, light, light, a])))
    save('smoke', sheet(frames, 6))


def lit(height, scale, light=(-0.45, -0.6, 0.66)):
    """Свет по карте высот: рассеянный и блик."""
    gy, gx = np.gradient(height * scale); nz = 1 / np.sqrt(gx ** 2 + gy ** 2 + 1); nx, ny = -gx * nz, -gy * nz
    l = np.array(light) / np.linalg.norm(light); d = nx * l[0] + ny * l[1] + nz * l[2]; h = l + np.array([0, 0, 1]); h /= np.linalg.norm(h)
    return d, np.clip(nx * h[0] + ny * h[1] + nz * h[2], 0, 1), nz


def splash():
    """Лопнул водяной шар, вид сверху: плёнка рвётся от середины, струи тянутся наружу и распадаются на капли. 6×6 кадров."""
    n, rng = 256, np.random.default_rng(11); y, x = np.mgrid[0:n, 0:n].astype(float); k = 420
    ang = rng.uniform(0, 2 * np.pi, k); jets = 0.5 + 0.5 * np.cos(ang * 9 + 1.3 * np.sin(ang * 2) + 0.7); film = rng.random(k) < 0.45
    far = np.where(film, rng.uniform(0.50, 0.72, k), rng.uniform(0.55, 1, k) * (0.62 + 0.42 * jets)); size = np.where(film, rng.uniform(6, 11, k), rng.uniform(3.4, 9.5, k)); frames = []
    swell = [noise(n, 7, rng), noise(n, 9, rng)]
    for f in range(36):
        t = f / 35; reach = 116 * (1 - np.exp(-(t + 0.05) * 4.4)); thin = np.where(film, 1 - smooth(0.12, 0.55, t), 1 - 0.55 * t); field = np.zeros((n, n))
        px, py = n / 2 + np.cos(ang) * far * reach, n / 2 + np.sin(ang) * far * reach + 26 * t * t; long = 1 + 1.5 * np.exp(-t * 3) * ~film
        for i in np.nonzero(thin > 0.08)[0]:
            s = size[i] * thin[i]; q = 4 * s * long[i]; x0, x1, y0, y1 = [int(np.clip(v, 0, n)) for v in (px[i] - q, px[i] + q + 1, py[i] - q, py[i] + q + 1)]
            if x1 <= x0 or y1 <= y0: continue
            dx, dy = x[y0:y1, x0:x1] - px[i], y[y0:y1, x0:x1] - py[i]; c, d = np.cos(ang[i]), np.sin(ang[i])
            field[y0:y1, x0:x1] += np.exp(-(((dx * c + dy * d) / long[i]) ** 2 + (dy * c - dx * d) ** 2) / (s * s))
        body = smooth(0.40, 0.58, field); web = np.exp(-(np.abs(np.roll(swell[0], f, 1) - np.roll(swell[1], -f, 0)) / .05) ** 2)  # солнечная сетка на воде
        h = np.sqrt(np.clip(field - 0.38, 0, 1.6)) * (1 + .22 * web); light, spec, nz = lit(gaussian_filter(h, 1.1), 11); rim = 1 - nz
        col = ramp(np.clip(0.02 + 0.42 * light + 0.75 * rim + 0.42 * web, 0, 1), [(0, (.01, .20, .55)), (.4, (.06, .48, .90)), (.72, (.34, .80, 1)), (1, (.90, 1, 1))]) + (spec ** 26)[..., None] * 1.1
        a = body * (0.62 + 0.38 * rim) * (1 - smooth(0.62, 1, t)) * smooth(0, 6, np.minimum.reduce([x, n - 1 - x, y, n - 1 - y])); frames.append(half(np.dstack([np.clip(col, 0, 1), a])))
    save('splash', sheet(frames, 6))


def drops():
    """Отдельные капли: толстое стекло воды, тёмный верх, светлое дно и блик. 16 форм."""
    n, rng, out = 128, np.random.default_rng(4), []; y, x = np.mgrid[0:n, 0:n].astype(float) - n / 2 + .5
    for i in range(16):
        parts = 1 + i % 3; field = np.zeros((n, n))
        for j in range(parts):
            r = rng.uniform(26, 34) / (1 + 0.35 * j); cx, cy = (0, 0) if j == 0 else rng.uniform(-26, 26, 2); field += np.exp(-(((x - cx) / r) ** 2 + ((y - cy) / (r * rng.uniform(.8, 1.15))) ** 2))
        body = smooth(.34, .44, field); h = np.sqrt(np.clip(field - .32, 0, 1)); _, spec, nz = lit(gaussian_filter(h, 1.5) * 34, 1); rim = 1 - nz; low = np.clip(.5 + y / 70, 0, 1)
        col = ramp(np.clip(.12 + .55 * low * (1 - rim) + .5 * rim * low, 0, 1), [(0, (.02, .24, .60)), (.45, (.12, .56, .95)), (.8, (.55, .90, 1)), (1, (.95, 1, 1))]) + (spec ** 40)[..., None] * 1.3
        out.append(half(np.dstack([np.clip(col, 0, 1), body * (.75 + .25 * rim)])))
    save('drops', sheet(out, 4))


def impact():
    """Удар по телу: сгусток силы рвётся изнутри, рваные клочья закручиваются и рассеиваются. Белый, цвет стихии даёт частица. 6×6 кадров."""
    n, rng, g = 256, np.random.default_rng(23), Gas(256); dx, dy = g.x - n / 2, g.y - n / 2; r = np.hypot(dx, dy) + 1e-3; frames = []
    lump, tear = noise(n, 5, rng), noise(n, 15, rng); g.heat = smooth(96, 60, r + 34 * (lump - .5)) * (.25 + 1.9 * tear ** 1.6)
    g.u, g.v = 13 * (noise(n, 7, rng) - .5), 13 * (noise(n, 7, rng) - .5)
    for f in range(36):
        for _ in range(2): g.step(0.6, 0.0, 0.42, 0.010, 0, 0.03)
        t = f / 35; wide = 0.30 + 0.72 * (1 - np.exp(-t * 6)) + 0.12 * t; h = map_coordinates(g.heat, [n / 2 + dy / wide, n / 2 + dx / wide], order=1, mode='constant')  # газ несжимаем, поэтому раздуваем сам кадр
        hole = 118 * wide * smooth(0.0, 0.75, t) * (.62 + .5 * lump); h = h * smooth(hole - 34, hole + 6, r + 1e-3) if f else h          # середина выгорает первой
        a = smooth(0.10, 0.62, h) * smooth(0, 14, np.minimum.reduce([g.x, n - 1 - g.x, g.y, n - 1 - g.y])) * (1 - smooth(.55, 1, t)); w = 0.30 + 0.70 * smooth(.2, 1.0, h)
        frames.append(half(np.dstack([w, w, w, a])))
    save('impact', sheet(frames, 6))


def solid(planes, n, spin, colour, rough, rng, glass=False):
    """Выпуклый осколок: пересечение полупространств, свет по граням."""
    y, x = (np.mgrid[0:n, 0:n] - n / 2 + .5) / (n / 2) * 1.12; near, far = np.full((n, n), -9.), np.full((n, n), 9.); face = np.zeros((n, n), int); P = planes[:, :3] @ spin.T
    for i, (a, b, c) in enumerate(P):
        rest = planes[i, 3] - a * x - b * y
        if c < -1e-3: far = np.minimum(far, np.inf) ; z = rest / c; face = np.where(z > near, i, face); near = np.maximum(near, z)
        elif c > 1e-3: far = np.minimum(far, rest / c)
    z0 = near; hit = z0 < far
    N = -P[face]; N *= np.sign(N[..., 2:]); N = -N; l = np.array([-.5, -.65, -.6]); l /= np.linalg.norm(l); d = np.clip(N @ l, 0, 1)
    h = l + np.array([0, 0, -1]); h /= np.linalg.norm(h); s = np.clip(N @ h, 0, 1)
    grain = noise(n, 9, rng); shade = 0.34 + 0.8 * d + rough * (grain - .5); col = np.array(colour) * shade[..., None]
    if glass: col = col * 0.55 + 0.45 * ramp(d, [(0, (.35, .68, .95)), (1, (.95, 1, 1))]) + (s ** 14)[..., None] * 0.6
    else: col += (s ** 10)[..., None] * 0.12
    mask = hit.astype(float); edge = np.zeros((n, n)); fy, fx = np.gradient(face.astype(float)); edge = gaussian_filter(((np.abs(fx) + np.abs(fy)) > 0) * mask, 0.8)
    col += edge[..., None] * (0.35 if glass else 0.10); a = gaussian_filter(mask, 0.7) * (0.82 if glass else 1)
    return half(np.dstack([np.clip(col, 0, 1), a]))


def rotation(rng):
    q, r = np.linalg.qr(rng.normal(size=(3, 3))); q *= np.sign(np.diag(r)); q[:, 0] *= np.linalg.det(q)
    return q


def shards(name, colour, rough, glass, sizes):
    rng = np.random.default_rng(5); out = []
    for i in range(16):
        k = 13; dirs = rng.normal(size=(k, 3)); dirs /= np.linalg.norm(dirs, axis=1)[:, None]; box = np.vstack([np.eye(3), -np.eye(3)]); dist = rng.uniform(.45, .8, k)
        far = np.array(sizes * 2) * rng.uniform(.8, 1.05, 6); planes = np.hstack([np.vstack([dirs, box]), np.concatenate([dist, far])[:, None]])
        out.append(solid(planes, 256, rotation(rng), colour, rough, rng, glass))
    save(name, sheet(out, 4))


def leaves():
    """Лист крутится в воздухе: 16 поворотов изогнутой пластины с прожилками."""
    n = 256; m = 420; s, t = np.meshgrid(np.linspace(0, 1, m), np.linspace(-1, 1, m)); w = 0.40 * np.sin(np.pi * s ** 0.72) ** 0.95 * (1 - 0.10 * np.abs(np.sin(s * 42)) ** 3); X = (s - .5) * 1.72; Y = t * w; out = []
    for i in range(16):
        a = i / 16 * 2 * np.pi; Z = 0.30 * (X ** 2) - 0.55 * np.abs(Y) * 0.8; ca, sa = np.cos(a), np.sin(a); y2, z2 = Y * ca - Z * sa, Y * sa + Z * ca; b = .5; x3, z3 = X * np.cos(b) - z2 * np.sin(b) * .6, X * np.sin(b) + z2 * np.cos(b)
        e = [np.gradient(q, axis=1) for q in (x3, y2, z3)]; g = [np.gradient(q, axis=0) for q in (x3, y2, z3)]; N = np.cross(np.stack(e, -1), np.stack(g, -1)); N /= np.linalg.norm(N, axis=-1)[..., None] + 1e-9
        l = np.array([-.4, -.7, .6]); l /= np.linalg.norm(l); d = np.abs(N @ l); vein = np.exp(-(t / .06) ** 2) + .55 * np.exp(-((np.sin((s * 7 - np.abs(t) * 1.1) * 2 * np.pi)) / .16) ** 2) * (np.abs(t) > .06)
        col = ramp(np.clip(.25 + .75 * d, 0, 1), [(0, (.07, .22, .04)), (.5, (.24, .52, .10)), (1, (.66, .88, .26))]) + vein[..., None] * np.array([.16, .16, .05]); col += (np.clip(N @ l, 0, 1) ** 12)[..., None] * .18
        px, py = ((x3 / 1.02 * .5 + .5) * n).ravel(), ((y2 / 1.02 * .5 + .5) * n).ravel(); order = np.argsort(z3.ravel()); ix, iy = np.clip(px[order].astype(int), 0, n - 1), np.clip(py[order].astype(int), 0, n - 1)
        im, al = np.zeros((n, n, 3)), np.zeros((n, n)); im[iy, ix] = col.reshape(-1, 3)[order]; al[iy, ix] = 1; soft = gaussian_filter(al, .9); im = np.dstack([gaussian_filter(im[..., c], .9) for c in range(3)]) / np.maximum(soft, 1e-3)[..., None]
        out.append(half(np.dstack([np.clip(im, 0, 1), np.clip(soft * 1.5 - .25, 0, 1)])))
    save('leaves', sheet(out, 4))


def lights():
    """Одиночные светящиеся пятна: ореол, искра-штрих, звёздный блик, кольцо удара, гарь, трещины."""
    n = 256; y, x = (np.mgrid[0:n, 0:n] - n / 2 + .5) / (n / 2); r = np.hypot(x, y); a = np.arctan2(y, x); rng = np.random.default_rng(2); white = lambda al: np.dstack([np.ones((n, n, 3)), np.clip(al, 0, 1)]); rim = smooth(1, .86, r)
    save('glow', white((np.exp(-(r / .34) ** 2) * .75 + np.exp(-(r / .12) ** 2) * .35) * rim))
    save('streak', white((np.exp(-(y / (.10 * (1.02 - np.abs(x)) + .004)) ** 2) * smooth(1, .3, np.abs(x)) + .35 * np.exp(-((x / .6) ** 2 + (y / .2) ** 2))) * smooth(1, .8, np.maximum(np.abs(x), np.abs(y)))))
    ray = lambda ang, w, l: np.exp(-((x * np.sin(ang) - y * np.cos(ang)) / (w * np.clip(1 - np.abs(x * np.cos(ang) + y * np.sin(ang)) / l, .02, 1))) ** 2) * smooth(l, 0, np.abs(x * np.cos(ang) + y * np.sin(ang)))
    save('flare', white((ray(0, .035, .98) + ray(np.pi / 2, .035, .98) + .55 * ray(np.pi / 4, .026, .55) + .55 * ray(-np.pi / 4, .026, .55) + .9 * np.exp(-(r / .11) ** 2) + .28 * np.exp(-(r / .36) ** 2)) * rim))
    ripple = noise(n, 5, rng); rr = r + .05 * (ripple - .5); save('ring', white((np.exp(-((rr - .78) / .035) ** 2) + .5 * smooth(.32, .78, rr) ** 3 * (rr < .78) * (.6 + .6 * ripple)) * smooth(1, .92, r)))
    wisps = np.zeros((n, n))
    for i in range(26):
        t = np.linspace(0, 1, 260); ph, tw, rad = rng.uniform(0, 6.3), rng.uniform(1.2, 2.6), rng.uniform(.25, .9); ang = ph + tw * t; q = rad * (.86 + .14 * t); w = np.sin(np.pi * t) * rng.uniform(.4, 1)
        np.add.at(wisps, (np.clip(((q * np.sin(ang)) * .5 + .5) * n, 0, n - 1).astype(int), np.clip(((q * np.cos(ang)) * .5 + .5) * n, 0, n - 1).astype(int)), w)
    save('swirl', white((gaussian_filter(wisps, 1.1) * 1.4 + gaussian_filter(wisps, 4) * 2.2) * rim))
    burn = smooth(.95, .25, r + .55 * (noise(n, 6, rng) - .5)); glow = np.clip(burn * 1.2 - 1.0, 0, 1); save('scorch', np.dstack([.05 + 0 * r, .03 + 0 * r, .02 + 0 * r, burn * .82 * rim]))
    cracks(n)


def cracks(n):
    """Вмятина от молота: ветвящиеся трещины с освещённым краем и пылью."""
    rng = np.random.default_rng(21); m = n * 2; line = np.zeros((m, m))
    def walk(px, py, ang, w, length):
        for _ in range(int(length)):
            ang += rng.normal() * .10; px += np.cos(ang); py += np.sin(ang); w *= .9925; ix, iy, k = int(px), int(py), int(w) + 2
            if not (k < ix < m - k and k < iy < m - k) or w < .5: return
            gy, gx = np.mgrid[-k:k + 1, -k:k + 1]; line[iy - k:iy + k + 1, ix - k:ix + k + 1] = np.maximum(line[iy - k:iy + k + 1, ix - k:ix + k + 1], smooth(w, w - 1.2, np.hypot(gx, gy)))
            if rng.random() < .012: walk(px, py, ang + rng.choice([-1, 1]) * rng.uniform(.5, 1), w * .7, length * .5)
    for i in range(11): walk(m / 2, m / 2, i / 11 * 6.283 + rng.uniform(-.2, .2), rng.uniform(6, 10), rng.uniform(130, 235))
    y, x = (np.mgrid[0:m, 0:m] - m / 2) / (m / 2); r = np.hypot(x, y); dent = np.exp(-(r / .2) ** 2) * .75; light = np.clip(np.roll(line, (3, 3), (0, 1)) - line, 0, 1); fade = smooth(1, .75, r)
    a = np.clip(line * .95 + light * .5 + dent * (1 - line), 0, 1) * fade; col = np.where((light > .3)[..., None], np.array([1, .86, .62]), np.array([.05, .03, .02])); save('cracks', half(np.dstack([col, a])))


JOBS = {'fire': fire, 'blast': blast, 'smoke': smoke, 'splash': splash, 'drops': drops, 'impact': impact, 'leaves': leaves, 'lights': lights,
        'rocks': lambda: shards('rocks', (.62, .60, .58), .5, False, [.7, .6, .5]), 'ice': lambda: shards('ice', (.62, .86, 1), .12, True, [.85, .34, .22])}


def run(name): JOBS[name](); return name


if __name__ == '__main__':
    with ProcessPoolExecutor() as pool:
        for done in pool.map(run, sys.argv[1:] or JOBS): print(done)
