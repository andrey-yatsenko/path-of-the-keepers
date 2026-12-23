"""Делает лёд прозрачнее, чтобы под ним был виден цвет руны. Запуск: python3 clear_ice.py <папка с исходными ice1.png и ice2.png>
Края остаются ледяными, середина почти чистая; яркие трещины и блики сохраняются, но не перекрывают знак руны."""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

OBJ = Path(__file__).resolve().parents[2] / 'Assets/Resources/Art/Kit/Obj'
RUNE = 0.8              # радиус руны в долях половины картинки
CENTRE = 0.16           # сколько льда остаётся над серединой руны
CRACKS = {'ice1': 0.75, 'ice2': 0.45}


def smooth(lo, hi, v):
    k = np.clip((v - lo) / (hi - lo), 0, 1)
    return k * k * (3 - 2 * k)


for name, crack in CRACKS.items():
    picture = Image.open(Path(sys.argv[1]) / f'{name}.png').convert('RGBA')
    ice = np.asarray(picture, np.float32).copy()
    height, width = ice.shape[:2]
    y, x = np.mgrid[:height, :width]
    radius = np.hypot((x - width / 2) / (width / 2), (y - height / 2) / (height / 2))
    body = CENTRE + (1 - CENTRE) * smooth(RUNE - 0.12, RUNE + 0.18, radius)
    shine = smooth(205, 245, ice[..., :3].mean(-1)) * smooth(120, 200, ice[..., 3])
    ice[..., 3] *= np.maximum(body, shine * crack)
    Image.fromarray(ice.round().astype(np.uint8)).save(OBJ / f'{name}.png')
