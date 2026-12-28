"""Вырезает врагов и героев из тех же картинок, что и портреты, для сцены боя: фон убирают нейросети isnet.
Запуск: python3 cut_figures.py <папка с листами, в ней heroes с лицами героев> <папка с моделями> [картинка ...]
Модели: isnet-anime.onnx и isnet-general-use.onnx с https://github.com/danielgatis/rembg/releases/tag/v0.0.0 (нужны onnxruntime и pngquant)."""
import subprocess
import sys
from pathlib import Path

import numpy as np
import onnxruntime
from PIL import Image, ImageOps
from scipy import ndimage

from cut_sheets import ART, FACES, MIRROR, spans, trim

# Лист первых пяти врагов подписан, поэтому клетки заданы числами: x0, y0, сторона (в долях ширины листа).
OLD = (['scarecrow', 'boar', 'crow', 'rat', 'shaman'], ['', '_rage'])
OLD_X, OLD_Y, OLD_SIDE = [0.0200, 0.2148, 0.4096, 0.6052, 0.7998], [0.0630, 0.3345], 0.1790
GUESTS = {'squirrel', 'companions'}  # листы попутчиков, а не врагов
HEROES = ['jeff', 'jessica', 'sem', 'nick', 'charles']
SIZE, NET = 512, 1024
# Враг на сцене справа и смотрит влево, герой выходит слева и смотрит вправо. Эти нарисованы наоборот.
TURN = {'wolf', 'necro', 'ashdrake', 'ashhound', 'fox', 'mole', 'ratking', 'jessica', 'nick'}
# Где сеть для рисунков ошиблась: 'both' — берём лучшее от двух сетей, 'faint' — контур верный, но бледный, 'left' — слева остался фон.
FIX = {'frost_rage': 'both', 'badger_rage': 'both', 'shade': 'faint', 'shade_rage': 'faint', 'shade_hurt': 'faint', 'spider_hurt': 'faint',
       'rat_rage': 'left', 'rat_hurt': 'left', 'chieftain': 'left', 'chieftain_rage': 'left', 'chieftain_hurt': 'left'}
EDGE = 22  # на столько точек тает край там, где рисунок упёрся в рамку клетки


def cells(folder):
    """Папка в Art, имя, настроение и сама картинка."""
    for sheet, (names, moods) in FACES.items():
        path = next(iter(sorted(folder.glob(sheet + '*'))), None)
        if path is None: continue
        image = Image.open(path).convert('RGB'); grey = np.asarray(image.convert('L'), np.float32)
        for (y0, y1), mood in zip(spans(grey.std(axis=1), len(moods)), moods):
            for (x0, x1), name in zip(spans(grey.std(axis=0), len(names)), names):
                face = trim(image.crop((x0, y0, x1, y1)))
                yield 'Heroes' if sheet in GUESTS else 'Foes', name, mood, ImageOps.mirror(face) if name + mood in MIRROR else face
    for name in HEROES:
        if (folder / 'heroes' / f'{name}.jpg').exists(): yield 'Heroes', name, '', Image.open(folder / 'heroes' / f'{name}.jpg').convert('RGB')
    path = next(iter(folder.glob('sheet-original*')), None)
    if path is None: return
    image = Image.open(path).convert('RGB'); w = image.width; side = OLD_SIDE * w
    for y, mood in zip(OLD_Y, OLD[1]):
        for x, name in zip(OLD_X, OLD[0]):
            yield 'Foes', name, mood, image.crop(tuple(int(v) for v in (x * w, y * w, x * w + side, y * w + side)))


def guess(net, face, mean):
    """Где на картинке персонаж, по мнению сети: от 0 до 1."""
    rgb = np.asarray(face.resize((NET, NET), Image.BICUBIC), np.float32) / 255 - np.array(mean, np.float32)
    mask = net.run(None, {net.get_inputs()[0].name: rgb.transpose(2, 0, 1)[None]})[0][0, 0]
    mask = np.clip((mask - mask.min()) / max(1e-6, mask.max() - mask.min()), 0, 1)
    return np.asarray(Image.fromarray((mask * 255).astype(np.uint8)).resize((SIZE, SIZE), Image.LANCZOS), np.float32) / 255


def mask_of(nets, face, fix):
    mask = guess(nets[0], face, [0.485, 0.456, 0.406])
    if fix is None: return mask
    other = guess(nets[1], face, [0.5, 0.5, 0.5])
    if fix == 'left':
        marks, count = ndimage.label(other < 0.2)
        return np.where(np.isin(marks, np.setdiff1d(np.unique(marks[SIZE // 2:SIZE - 40, :6]), [0])), 0, mask)
    return np.maximum(mask if fix == 'both' else np.clip(mask * 6, 0, 1), other)


def cutout(nets, face, fix):
    """К рамке клетки рисунок плавно тает, иначе плечо обрывалось бы по прямой. Низ закрывает плашка врага."""
    face = face.resize((SIZE, SIZE), Image.LANCZOS)
    alpha = np.clip((mask_of(nets, face, fix) - 0.15) / 0.7, 0, 1)
    marks, count = ndimage.label(alpha > 0.1)
    if count > 1:
        areas = ndimage.sum(alpha > 0.1, marks, range(1, count + 1))
        alpha = np.where(np.isin(marks, 1 + np.flatnonzero(areas < areas.max() * 0.004)), 0, alpha)  # соринки фона
    side = np.minimum(np.arange(SIZE), np.arange(SIZE)[::-1]) / EDGE
    alpha = alpha * np.clip(side, 0, 1)[None, :] * np.clip(np.arange(SIZE) / EDGE, 0, 1)[:, None]
    face = face.convert('RGBA'); face.putalpha(Image.fromarray((alpha * 255).astype(np.uint8)))
    return face


def save(image, path):
    """256 цветов на картинку: глазу незаметно, а репозиторий легче в четыре раза."""
    image.save(path); subprocess.run(['pngquant', '--force', '--strip', '--ext', '.png', '256', str(path)], check=True)


if __name__ == '__main__':
    models = Path(sys.argv[2]); only = set(sys.argv[3:])
    nets = [onnxruntime.InferenceSession(models / name) for name in ('isnet-anime.onnx', 'isnet-general-use.onnx')]
    for kind, name, mood, face in cells(Path(sys.argv[1])):
        if only and name + mood not in only: continue
        (ART / kind).mkdir(exist_ok=True); cut = cutout(nets, face, FIX.get(name + mood))
        save(ImageOps.mirror(cut) if name in TURN else cut, ART / kind / f'{name}{mood}.png')
