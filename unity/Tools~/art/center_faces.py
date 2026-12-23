"""Ставит нос героя или врага точно в середину круглого портрета. Запуск: python3 center_faces.py <папка с исходными лицами>
Точка носа (в сотых долях ширины и высоты) записана для каждой картинки. Картинку сдвигаем, а открывшийся край
достраиваем мягким фоном. У кого носа нет (череп, маска, огонёк) — середина морды."""
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

PORTRAITS = Path(__file__).resolve().parents[2] / 'Assets/Resources/Art/Portraits'
SIDE = 360
MOODS = ('', '_hurt', '_rage')
CORNER = 0.03
BLUR, FADE, SEAM = 9, 46, 7
MAX_ZOOM = 1.12         # сильнее не приближаем: морда перестанет помещаться

NOSES = {               # спокоен, ранен, в ярости
    'ashdrake': ((86, 58), (84, 46), (84, 35)), 'ashhound': ((78, 65), (84, 53), (80, 62)), 'badger': ((28, 67), (25, 63), (28, 63)),
    'barrow': ((31, 56), (26, 29), (28, 56)), 'bat': ((33, 63), (28, 54), (29, 61)), 'boar': ((26, 76), (24, 71), (25, 71)),
    'boneguard': ((21, 50), (26, 33), (19, 47)), 'chieftain': ((27, 59), (21, 53), (23, 57)), 'crow': ((34, 34), (30, 34), (28, 36)),
    'deepking': ((42, 51), (56, 51), (43, 52)), 'fox': ((69, 67), (76, 62), (73, 66)), 'frost': ((42, 73), (25, 63), (41, 67)),
    'ghost': ((29, 62), (25, 55), (27, 59)), 'golem': ((60, 49), (63, 48), (62, 47)), 'holder': ((50, 40), (42, 35), (50, 42)),
    'mole': ((76, 60), (76, 58), (76, 60)), 'moth': ((60, 60), (64, 57), (60, 60)), 'necro': ((82, 56), (84, 56), (81, 55)),
    'oak': ((38, 57), (39, 52), (43, 52)), 'rat': ((30, 65), (27, 63), (26, 62)), 'ratking': ((81, 49), (83, 51), (78, 54)),
    'salamander': ((22, 51), (22, 41), (29, 53)), 'sapper': ((23, 68), (20, 59), (20, 69)), 'scarecrow': ((54, 53), (56, 54), (54, 55)),
    'shade': ((42, 55), (37, 53), (42, 55)), 'shaman': ((32, 64), (31, 63), (31, 63)), 'spider': ((41, 58), (39, 57), (42, 57)),
    'spiderling': ((62, 57), (64, 58), (62, 58)), 'stag': ((27, 72), (13, 56), (29, 75)), 'weaver': ((38, 44), (41, 40), (41, 42)),
    'wisp': ((50, 70), (44, 68), (46, 71)), 'wolf': ((74, 71), (79, 67), (76, 67)), 'wolfboss': ((25, 70), (10, 55), (27, 65)),
    'squirrel': ((63, 53),), 'ghostdog': ((65, 48),), 'dachshund': ((68, 55),),
}
HEROES = {'jeff': (63, 50), 'jessica': (42, 45), 'nick': (33, 46), 'sem': (68, 56), 'charles': (60, 49)}


def widen(picture, pad):
    """Поля вокруг картинки: цвет края, размытый и по бокам уходящий в цвет фона, чтобы морда не тянулась полосой."""
    pixels = np.asarray(picture, np.float32)
    side = len(pixels)
    wide = np.pad(pixels, ((pad, pad), (pad, pad), (0, 0)), mode='edge')
    soft = np.stack([ndimage.gaussian_filter(wide[..., c], BLUR) for c in range(3)], axis=-1)
    along = np.arange(side + 2 * pad) - pad
    for outside, column in ((-along, 0), (along - side + 1, -1)):
        backdrop = np.median(pixels[:side // 2, column], axis=0)
        k = np.clip(outside / FADE, 0, 1)[None, :, None]
        soft += (backdrop - soft) * k * k * (3 - 2 * k)
    inside = np.minimum(along, side - 1 - along)
    keep = np.clip(np.minimum(inside[:, None], inside[None, :]) / SEAM, 0, 1)[..., None]
    return Image.fromarray((wide * keep + soft * (1 - keep)).clip(0, 255).astype(np.uint8))


def centred(picture, nose):
    """Квадрат с носом в середине. Если картинки хватает, чуть приближаем, чтобы достраивать меньше."""
    picture = picture.resize((SIDE, SIDE), Image.LANCZOS)
    x, y = (v / 100 * SIDE for v in nose)
    room = max(1, min(x, y, SIDE - x, SIDE - y))
    half = SIDE / 2 / np.clip(SIDE / 2 / room * (1 - CORNER), 1, MAX_ZOOM)
    pad = SIDE // 2
    box = (x + pad - half, y + pad - half, x + pad + half, y + pad + half)
    return widen(picture, pad).resize((SIDE, SIDE), Image.LANCZOS, box=box)


def main(source):
    pictures = {name + mood: nose for name, noses in NOSES.items() for mood, nose in zip(MOODS, noses)}
    for name, nose in {**pictures, **HEROES}.items():
        file = next(source.glob(name + '.*'))
        centred(Image.open(file).convert('RGB'), nose).save(PORTRAITS / f'{name}.png')


if __name__ == '__main__':
    main(Path(sys.argv[1]))
