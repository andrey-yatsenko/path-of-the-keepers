"""Огранка рун: у каждого цвета свой силуэт, рисунок в середине берём с прежних круглых рун.
Запуск: python3 shape_runes.py <папка с прежними рунами rune_*.png>"""
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

KIT = Path(__file__).resolve().parents[2] / 'Assets/Resources/Art/Kit/Runes'
SIZE, OUT, RADIUS = 1024, 168, 1024 * 0.455
LIGHT = np.array([-0.514, -0.857])  # свет сверху слева


def points(*flat): return list(zip(flat[::2], flat[1::2]))


STAR = [(math.sin(k * math.pi / 5) * (1 if k % 2 == 0 else 0.6), -math.cos(k * math.pi / 5) * (1 if k % 2 == 0 else 0.6) + 0.06) for k in range(10)]

# Имя: контур от −1 до 1, доля площадки внутри огранки, середина площадки по высоте, цвет, размер рисунка.
RUNES = {
    'leaf': (points(0, -1, .42, -.70, .70, -.26, .74, .16, .54, .58, .24, .86, 0, 1, -.24, .86, -.54, .58, -.74, .16, -.70, -.26, -.42, -.70),
             0.60, 0.02, (74, 176, 66), 0.5),
    'stone': (points(-.50, -.78, .42, -.82, .86, -.34, .98, .42, .72, .80, -.70, .82, -.98, .38, -.88, -.30), 0.68, 0.02, (142, 146, 152), 0.6),
    'flame': (points(.06, -1, .30, -.62, .44, -.36, .66, -.62, .80, -.12, .80, .34, .56, .78, .20, .97, -.22, .97, -.58, .76, -.82, .30, -.72, -.20,
                     -.52, -.52, -.30, -.30, -.16, -.70), 0.60, 0.24, (214, 48, 36), 0.5),
    'water': (points(0, -1, .22, -.62, .52, -.22, .80, .20, .80, .54, .50, .84, .20, .98, -.20, .98, -.50, .84, -.80, .54, -.80, .20, -.52, -.22,
                     -.22, -.62), 0.62, 0.26, (44, 124, 214), 0.5),
    'star': (STAR, 0.60, 0.04, (236, 178, 44), 0.5),
}


def tone(color, k):
    """k от −1 (почти чёрный) до 1 (почти белый)."""
    color = np.array(color, float); to = np.array([255, 255, 235]) if k > 0 else color * 0.22
    return tuple(int(v) for v in color + (to - color) * abs(k))


def polygon(outline, blur=0):
    mask = Image.new('L', (SIZE, SIZE), 0); ImageDraw.Draw(mask).polygon(outline, fill=255)
    return mask.filter(ImageFilter.GaussianBlur(blur)) if blur else mask


def shaded(image, top, fall):
    """Книзу темнее."""
    down = (np.arange(SIZE) / SIZE)[:, None, None]
    return Image.fromarray(np.clip(np.asarray(image, np.float32) * (top - fall * down), 0, 255).astype(np.uint8))


def facing(a, b):
    """Насколько грань повёрнута к свету."""
    normal = np.array([b[1] - a[1], a[0] - b[0]]); return float(normal @ LIGHT / np.linalg.norm(normal))


def cut(outer, inner, color):
    """Грани, площадка и светлые рёбра."""
    count = len(outer); edges = [(i, (i + 1) % count) for i in range(count)]
    image = Image.new('RGB', (SIZE, SIZE), tone(color, -0.4)); draw = ImageDraw.Draw(image)
    for i, j in edges:
        light = 0.5 * facing(outer[i], outer[j]) + (0.11 if i % 2 else -0.01)  # соседние грани разные даже на прямой стороне
        draw.polygon([outer[i], outer[j], inner[j], inner[i]], fill=tone(color, light))
    image = shaded(image, 1.06, 0.22)
    image.paste(shaded(Image.new('RGB', (SIZE, SIZE), tone(color, 0.1)), 1.16, 0.34), (0, 0), polygon(inner))
    draw = ImageDraw.Draw(image, 'RGBA')
    for i, j in edges:
        draw.line([inner[i], inner[j]], fill=(*tone(color, 0.75 if facing(outer[i], outer[j]) > -0.1 else -0.35), 220), width=9, joint='curve')
        draw.line([outer[i], inner[i]], fill=(*tone(color, 0.55), 150), width=6)
    return image


def rune(source, outline, share, middle, color, picture):
    outer = [(SIZE / 2 + x * RADIUS, SIZE / 2 + y * RADIUS) for x, y in outline]
    inner = [(SIZE / 2 + x * share * RADIUS, SIZE / 2 + (middle + (y - middle) * share) * RADIUS) for x, y in outline]
    image = cut(outer, inner, color)

    w, h = source.size; side = int(SIZE * picture)
    symbol = source.convert('RGB').crop((w // 5, h // 5, w * 4 // 5, h * 4 // 5)).resize((side, side), Image.LANCZOS)
    soft = Image.new('L', (side, side), 0); ImageDraw.Draw(soft).ellipse([side * 0.05] * 2 + [side * 0.95] * 2, fill=255)
    drawn = image.copy()
    drawn.paste(symbol, ((SIZE - side) // 2, int(SIZE / 2 + middle * RADIUS - side / 2)), soft.filter(ImageFilter.GaussianBlur(side * 0.05)))
    image = Image.composite(drawn, image, polygon(inner, 5))

    shine = Image.new('L', (SIZE, SIZE), 0); ImageDraw.Draw(shine).ellipse((SIZE * 0.18, SIZE * 0.06, SIZE * 0.62, SIZE * 0.36), fill=66)
    image = Image.composite(Image.new('RGB', image.size, (255, 255, 250)), image, shine.filter(ImageFilter.GaussianBlur(40)))
    shape = polygon(outer, 9).point(lambda v: max(0, min(255, (v - 108) * 9)))  # скруглённые углы
    rim = Image.new('RGBA', image.size, (*tone(color, -0.86), 0)); rim.putalpha(shape.filter(ImageFilter.MaxFilter(23)).filter(ImageFilter.GaussianBlur(2)))
    image = image.convert('RGBA'); image.putalpha(shape)
    return Image.alpha_composite(rim, image).resize((OUT, OUT), Image.LANCZOS)


if __name__ == '__main__':
    for name, look in RUNES.items(): rune(Image.open(Path(sys.argv[1]) / f'rune_{name}.png'), *look).save(KIT / f'rune_{name}.png')
