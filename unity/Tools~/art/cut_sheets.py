"""Режет листы из Nano Banana на картинки игры. Запуск: python3 cut_sheets.py <папка с листами>
Лист ищем по началу имени файла; каких листов нет, те пропускаем. Стороны PNG кратны 4: иначе Unity их не сжимает."""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageOps
from scipy import ndimage

ART = Path(__file__).resolve().parents[2] / 'Assets/Resources/Art'
ICON = ART.parents[1] / 'AppIcon/icon.png'
FACE = 360
MOODS = ['', '_rage', '_hurt']

# Лист лиц: имена по столбцам, строки — спокоен, в ярости, ранен. '!' — отразить: герой смотрит в одну сторону во всех трёх видах.
FACES = {
    'wolves': (['wolf', 'wolfboss', 'frost', 'bat', 'badger'], MOODS),
    'moth-stag': (['moth', 'fox', 'stag', 'salamander'], MOODS),
    'mole-king': (['mole', 'golem', 'deepking'], MOODS),
    'wisp-barrow': (['wisp', 'ghost', 'boneguard', 'barrow'], MOODS),
    'necro-oak': (['necro', 'ratking', 'spider', 'oak'], MOODS),
    'ash-holder': (['ashhound', 'ashdrake', 'shade', 'holder'], MOODS),
    'extra': (['spiderling', 'weaver', 'sapper', 'chieftain'], MOODS),
    'hurt-old': (['scarecrow', 'boar', 'crow', 'rat', 'shaman'], ['_hurt']),
    'squirrel': (['squirrel'], ['']),
    'companions': (['ghostdog', 'dachshund'], ['']),
}
MIRROR = {'stag_rage', 'boneguard_hurt'}

# Лист предметов: строки имён (None — не нужен), размер картинки.
ITEMS = {
    'obstacles': ([['Kit/Obj/fog', 'Kit/Obj/dark', 'Kit/Obj/ghost', 'Kit/Obj/rubble', 'Kit/Obj/cinder'],
                   ['Kit/Obj/ash', None, 'Trophies/fang', 'Trophies/staff', 'Trophies/silk'],
                   ['Trophies/lantern', 'Trophies/pick', 'Trophies/moonleaf', 'Trophies/ember', 'Trophies/star']], 200),
    'icons-color': ([['Icons/map', 'Icons/paw', 'Icons/shop', 'Icons/trophy'], ['Icons/campfire', 'Map/lock', 'Icons/boon', None]], 160),
    'icons-gold': ([['Icons/back', 'Icons/close', 'Icons/plus', 'Icons/gear'], ['Icons/sound', 'Icons/hourglass', 'Icons/sun', 'Icons/sword'],
                    ['Icons/arrow', 'Icons/shield', 'Icons/heart', 'Icons/spark']], 160),
    'five': ([['Kit/Specials/star', None, None, None]], 280),
    'falcon': ([[None, 'Kit/Specials/falcon', None]], 280),
    'house': ([['Map/village']], 512),
}
PHOTOS = {**{f'map{i}': (f'Bg/map_chapter{i}', (1400, 2488)) for i in range(1, 9)}, **{f'battle{i}': (f'Bg/chapter{i}_art', (1080, 1920)) for i in range(4, 9)}}


def spans(lines, n):
    """Делит сторону листа на n клеток: разрыв ищем возле ровного деления, где картинка однотоннее всего."""
    size = len(lines); cuts = [0]
    for k in range(1, n):
        mid, reach = size * k // n, size // n // 8
        cuts.append(mid - reach + int(np.argmin(ndimage.uniform_filter1d(lines, 5)[mid - reach:mid + reach])))
    return list(zip(cuts, cuts[1:] + [size]))


def trim(cell):
    """Убирает поля клетки: крайние строки и столбцы почти одного цвета. Потом середина квадратом."""
    grey = np.asarray(cell.convert('L'), np.float32)
    rows, cols = (np.flatnonzero(ndimage.uniform_filter1d(grey.std(axis=a), 5) > 12) for a in (1, 0))
    box = [cols[0], rows[0], cols[-1] + 1, rows[-1] + 1]
    side = int(min(box[2] - box[0], box[3] - box[1]) * 0.975)
    x, y = (box[0] + box[2] - side) // 2, (box[1] + box[3] - side) // 2
    return cell.crop((x, y, x + side, y + side))


def faces(sheet, names, moods):
    """Спокойные лица как в листе: злые и раненые нужны только на сцене боя, их вырезает cut_figures.py. После вырезания запусти center_faces.py: он ставит нос в середину круга."""
    grey = np.asarray(sheet.convert('L'), np.float32)
    for (y0, y1), mood in zip(spans(grey.std(axis=1), len(moods)), moods):
        if mood: continue
        for (x0, x1), name in zip(spans(grey.std(axis=0), len(names)), names):
            face = trim(sheet.crop((x0, y0, x1, y1))).resize((FACE, FACE), Image.LANCZOS)
            save(ImageOps.mirror(face) if name + mood in MIRROR else face, f'Portraits/{name}{mood}')


def items(sheet, rows, size):
    """Предмет — связное пятно; пятно относим к клетке, где его середина: лучи и дым могут заходить к соседям."""
    alpha = np.asarray(sheet.getchannel('A')); marks, count = ndimage.label(ndimage.binary_dilation(alpha > 24, iterations=3))
    centers = ndimage.center_of_mass(alpha > 24, marks, range(1, count + 1)); h, w = alpha.shape
    for r, row in enumerate(rows):
        for c, name in enumerate(row):
            if name is None: continue
            mine = [k + 1 for k, (y, x) in enumerate(centers) if int(y * len(rows) / h) == r and int(x * len(row) / w) == c]
            own = sheet.copy(); own.putalpha(Image.fromarray(np.where(np.isin(marks, mine), alpha, 0).astype(np.uint8)))
            save(fit(own.crop(own.getbbox()), size), name)


def wounds(sheet):
    """Сверху три следа когтей, снизу трещина. Игра тянет их во всю линию доски, поэтому поля срезаем полностью."""
    half = sheet.height * 6 // 10
    gash, crack = (part.crop(part.getchannel('A').point(lambda v: 255 * (v > 24)).getbbox()) for part in (sheet.crop((0, 0, sheet.width, half)), sheet.crop((0, half, *sheet.size))))
    gash = gash.resize((1192, 172), Image.LANCZOS); save(gash, 'Kit/Obj/gash_row'); save(gash.transpose(Image.ROTATE_270), 'Kit/Obj/gash_col')
    save(crack.resize((1360, 172), Image.LANCZOS).transpose(Image.ROTATE_270), 'Kit/Obj/fissure')


def fit(im, size):
    """Вписывает предмет в квадрат с полем в 2 точки."""
    k = (size - 4) / max(im.size); im = im.resize([max(1, round(s * k)) for s in im.size], Image.LANCZOS)
    out = Image.new('RGBA', (size, size)); out.paste(im, ((size - im.width) // 2, (size - im.height) // 2)); return out


def save(im, name):
    photo = name.startswith('Bg/'); path = ART / (name + ('.jpg' if photo else '.png')); path.parent.mkdir(exist_ok=True)
    im.save(path, **({'quality': 92} if photo else {})); print(path.relative_to(ART), im.size)


def main(folder):
    def find(key): return next((Image.open(f) for f in sorted(Path(folder).glob(key + '.*'))), None)
    for key, (names, moods) in FACES.items():
        if (sheet := find(key)): faces(sheet.convert('RGB'), names, moods)
    for key, (rows, size) in ITEMS.items():
        if (sheet := find(key)): items(sheet.convert('RGBA'), rows, size)
    for key, (name, size) in PHOTOS.items():
        if (sheet := find(key)): save(ImageOps.fit(sheet.convert('RGB'), size, Image.LANCZOS), name)
    if (clouds := find('clouds')): save(ImageOps.contain(clouds.convert('RGBA'), (1024, 1024)).crop((0, 0, 1024, 576)), 'Map/fog')
    if (sheet := find('wounds')): wounds(sheet.convert('RGBA'))
    if (icon := find('app')): icon.convert('RGB').resize((1024, 1024), Image.LANCZOS).save(ICON)  # без прозрачности: так требует App Store
    if (trophy := ART / 'Icons/trophy.png').exists():  # ещё не полученная награда — та же, но серая
        im = Image.open(trophy); off = ImageOps.grayscale(im).point(lambda v: v * 55 // 100).convert('RGBA'); off.putalpha(im.getchannel('A')); save(off, 'Icons/trophy_off')


if __name__ == '__main__':
    main(sys.argv[1])
