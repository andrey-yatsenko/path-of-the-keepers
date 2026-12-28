"""Клетка доски и кнопки из деталей UI-кита: рисунок тот же, цвет другой. Запуск: python3 recolor.py"""
from pathlib import Path

import numpy as np
from PIL import Image

KIT = Path(__file__).resolve().parents[2] / 'Assets/Resources/Art/Kit'


def load(name):
    pixels = np.asarray(Image.open(KIT / f'{name}.png').convert('RGBA'), np.float32) / 255
    return pixels[..., :3].copy(), pixels[..., 3:]


def save(rgb, alpha, name):
    Image.fromarray((np.clip(np.concatenate([rgb, alpha], -1), 0, 1) * 255).round().astype(np.uint8)).save(KIT / f'{name}.png')


def slate():
    """Клетка: резьба остаётся, но дерево становится светлым холодным камнем. Тёплые руны на нём горят, а рама не спорит с полем."""
    rgb, alpha = load('tile_dark')
    light = rgb @ np.array([0.3, 0.59, 0.11], np.float32); inside = alpha[..., 0] > 0.9
    relief = (light - light[inside].mean()) / light[inside].std()
    save((0.36 + 0.045 * relief)[..., None] * np.array([0.76, 1.0, 1.14], np.float32), alpha, 'tile_slate')


def blue():
    """Кнопка: зелёная эмаль становится синей, золотая рамка не меняется."""
    rgb, alpha = load('btn_green')
    enamel = np.clip((rgb[..., 1] - np.maximum(rgb[..., 0], rgb[..., 2])) * 6, 0, 1)[..., None]
    green = rgb[..., 1:2]
    save(rgb * (1 - enamel) + green * np.array([0.32, 0.78, 1.25], np.float32) * enamel, alpha, 'btn_blue')


if __name__ == '__main__':
    slate(); blue()
