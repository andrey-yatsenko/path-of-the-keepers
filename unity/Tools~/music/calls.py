"""Голоса зверей и стук камня из чужих записей CC0: вырезать, выровнять громкость → Assets/Resources/sfx/*.mp3.

Исходники: github.com/karolpiczak/ESC-50 (audio/*.wav; берём только клипы, помеченные в его LICENSE как CC0)
и набор Kenney «Impact Sounds» (CC0). Положить всё в одну папку.
Запуск: python3 calls.py <папка с исходниками> [имена, если не все]
"""
import os, subprocess, sys
import numpy as np

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources/sfx')
SR, LOUD = 44100, 0.42          # до такой громкости разгоняем самый громкий отрезок в 50 мс, вершины мягко прижимаем

VOICE_LOWEST = 200              # ниже голоса кошек и маленьких собак только гул комнаты

# имя: [(файл, откуда, сколько секунд, скорость, когда вступает, громкость)]
CALLS = {
    'boar': [('2-158746-B-2.wav', 1.96, 0.76, 0.92, 0, 1)],
    'caw': [('4-188287-A-9.wav', 0.05, 0.86, 0.95, 0, 1)],
    'bellow': [('1-202111-A-3.wav', 3.06, 1.28, 0.85, 0, 1)],
    'flutter': [('5-195517-A-7.wav', 0.10, 1.00, 1.0, 0, 1)],
    'creak': [('3-103401-B-33.wav', 0.45, 1.05, 0.8, 0, 1)],
    'stonegroan': [('impactMining_000.ogg', 0, 1, 0.55, 0, 1), ('impactMining_002.ogg', 0, 1, 0.46, 0.17, 0.9), ('impactMining_003.ogg', 0, 1, 0.6, 0.36, 0.8)],
    'rockchip': [('impactMining_003.ogg', 0, 1, 0.8, 0, 1)],
    'bones': [('impactWood_light_000.ogg', 0, 1, 1.25, 0, 1), ('impactWood_light_002.ogg', 0, 1, 1.45, 0.07, 0.8), ('impactWood_light_003.ogg', 0, 1, 1.15, 0.15, 0.95), ('impactWood_light_000.ogg', 0, 1, 1.6, 0.20, 0.6), ('impactWood_light_002.ogg', 0, 1, 1.05, 0.31, 0.75)],
    # Голоса героев: Джеф рвётся вперёд (двойной тявк), Джессика мягче, Сем сердит, Чарльз спокоен. Ник и раненые Ник с Джессикой — из Sonniss.
    'voice_jeff': [('4-192236-A-0.wav', 2.82, 0.52, 1.12, 0, 1)],
    'voice_jeff_hurt': [('4-192236-A-0.wav', 3.24, 0.46, 1.12, 0, 1)],
    'voice_jessica': [('3-170015-A-0.wav', 1.20, 0.36, 1.0, 0, 1)],
    # Сем мяукает чисто: прежний крик злой кошки на телефоне слышался лаем.
    'voice_sem': [('5-214759-B-5.wav', 2.42, 0.72, 1.04, 0, 1)],
    'voice_sem_hurt': [('5-177614-A-5.wav', 0.36, 0.38, 1.06, 0, 1)],
    'voice_charles': [('4-149940-A-5.wav', 3.58, 0.56, 0.9, 0, 1)],
    'voice_charles_hurt': [('4-149940-A-5.wav', 0.36, 0.30, 0.9, 0, 1)],
    # Спутники: Старый Пёс — низкий лай с эхом курганов, Такса — звонкий двойной тявк.
    'voice_ghostdog': [('4-207124-A-0.wav', 2.84, 0.24, 0.8, at, gain) for at, gain in ((0, 1), (0.21, 0.4), (0.42, 0.18), (0.63, 0.08))],
    'voice_dachshund': [('3-163459-A-0.wav', 0.30, 0.68, 0.94, 0, 1)],
}


def read(path, lowest=0):
    """lowest — срез гула записи снизу, Гц."""
    rumble = ['-af', f'highpass=f={lowest},highpass=f={lowest}'] if lowest else []
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', path, *rumble, '-ac', '1', '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32)


def level(x, window):
    return np.sqrt(np.convolve(x ** 2, np.ones(window) / window, 'same') + 1e-12)


def part(folder, name, start, length, speed, lowest):
    x = read(os.path.join(folder, name), lowest)[int(start * SR):int((start + length) * SR)]
    loud = np.nonzero(level(x, 220) > 0.06 * level(x, 220).max())[0]; x = x[loud[0]:loud[-1] + 1]          # без тишины по краям
    return np.interp(np.arange(0, len(x) - 1, speed), np.arange(len(x)), x)


def cut(folder, name):
    lowest = VOICE_LOWEST if name.startswith('voice_') else 0
    parts = [(part(folder, *p[:4], lowest), int(p[4] * SR), p[5]) for p in CALLS[name]]; mix = np.zeros(max(at + len(x) for x, at, _ in parts))
    for x, at, gain in parts: mix[at:at + len(x)] += x / np.abs(x).max() * gain
    mix[:88] *= np.linspace(0, 1, 88); tail = min(int(0.05 * SR), len(mix) // 4); mix[-tail:] *= np.linspace(1, 0, tail)
    mix = np.tanh(mix * LOUD / level(mix, 2205).max()); mix *= 0.89 / np.abs(mix).max()
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', '1', '-i', '-', '-b:a', '80k', '-map_metadata', '-1', '-fflags', '+bitexact', os.path.join(OUT, name + '.mp3')], input=mix.astype(np.float32).tobytes(), check=True)
    print(f'{name}: {len(mix) / SR:.2f} с, пик {np.abs(mix).max():.2f}')


if __name__ == '__main__':
    for call in sys.argv[2:] or CALLS: cut(sys.argv[1], call)
