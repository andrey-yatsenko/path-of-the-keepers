"""Свои звуки игры: синтез и банк FluidR3 (лицензия MIT). Запуск: python3 sounds.py → Assets/Resources/sfx/*.mp3"""
import os, subprocess, tempfile
import mido, numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt
from compose import CELESTA, FONT, HARP, HERE, MUSICBOX, RATE, midi

OUT = os.path.join(HERE, '../../Assets/Resources/sfx')
MARIMBA, BRASS = 12, 61
rng = np.random.default_rng(4)


def t(sec): return np.arange(int(sec * RATE)) / RATE
def noise(sec): return rng.normal(size=int(sec * RATE))
def band(x, lo, hi): return sosfilt(butter(2, (lo, hi), 'band', fs=RATE, output='sos'), x)
def fall(sec, k, attack=0.003): return np.minimum(1, t(sec) / attack) * np.exp(-t(sec) * k)


def sweep(sec, f0, f1, power=1.0):
    """Синус, который плавно едет от f0 к f1."""
    k = (t(sec) / sec) ** power
    return np.sin(2 * np.pi * np.cumsum(f0 * (f1 / f0) ** k) / RATE)


def at(sec, *parts):
    """Складывает звуки: (когда, громкость, волна)."""
    out = np.zeros(int(sec * RATE))
    for start, gain, x in parts:
        i = int(start * RATE); n = min(len(x), len(out) - i); out[i:i + n] += gain * x[:n]
    return out


def notes(sec, *items):
    """Ноты банка: (когда, инструмент, высота, сила)."""
    mid = mido.MidiFile(ticks_per_beat=1000); tr = mido.MidiTrack(); mid.tracks.append(tr); tr.append(mido.MetaMessage('set_tempo', tempo=1000000)); events = []
    for start, program, pitch, vel in items:
        ch = {CELESTA: 0, HARP: 1, MUSICBOX: 2, MARIMBA: 3, BRASS: 4}[program]
        events += [(int(start * 1000), 1, mido.Message('note_on', channel=ch, note=midi(pitch), velocity=vel)), (int(start * 1000) + 900, 0, mido.Message('note_off', channel=ch, note=midi(pitch)))]
        events.append((0, -1, mido.Message('program_change', channel=ch, program=program)))
    now = 0
    for when, _, m in sorted(events, key=lambda e: e[:2]): tr.append(m.copy(time=when - now)); now = when
    with tempfile.TemporaryDirectory() as d:
        mid.save(d + '/a.mid'); subprocess.run(['fluidsynth', '-ni', '-g', '0.6', '-r', str(RATE), '-R', '1', '-F', d + '/a.wav', FONT, d + '/a.mid'], check=True, stdout=-3, stderr=-3)
        x = wavfile.read(d + '/a.wav')[1].astype(float).mean(1)
    x = np.pad(x, (0, max(0, int(sec * RATE) - len(x))))[:int(sec * RATE)]
    return x / np.abs(x).max()


def grains(sec, count, lo, hi, length, k):
    """Россыпь коротких щелчков: камешки, осколки, листья."""
    return at(sec, *((rng.beta(1, 2.6) * (sec - length), rng.uniform(.3, 1), band(noise(length), f, f * 1.7) * fall(length, k, .001)) for f in rng.uniform(lo, hi, count)))


def norm(x): return x / np.abs(x).max()


def save(name, x):
    end = int(.02 * RATE); x = norm(x); x[-end:] *= np.linspace(1, 0, end)
    with tempfile.TemporaryDirectory() as d:
        wavfile.write(d + '/a.wav', RATE, (x * 0.89 * 32767).astype(np.int16))
        subprocess.run(['ffmpeg', '-y', '-v', 'error', '-i', d + '/a.wav', '-c:a', 'libmp3lame', '-b:a', '80k', '-map_metadata', '-1', f'{OUT}/{name}.mp3'], check=True)


# Нота каскада: код поднимает её по гамме ре минор, той же, что у музыки.
save('note', notes(1.1, (0, CELESTA, 'D5', 110), (0, HARP, 'D4', 90), (0, MUSICBOX, 'D5', 60)))
# Стихии: каждый цвет рассыпается по-своему.
save('el_leaf', at(.42, (0, 1, norm(grains(.4, 34, 2600, 6500, .03, 120))), (0, .35, norm(band(noise(.3), 1800, 5200)) * fall(.3, 14, .03))))
save('el_stone', at(.5, (0, 1, sweep(.18, 210, 95) * fall(.18, 26)), (.01, .6, norm(grains(.45, 22, 500, 2200, .035, 90)))))
save('el_flame', at(.55, (0, 1, norm(band(noise(.5), 260, 1500)) * fall(.5, 8, .05)), (0, .4, norm(grains(.5, 16, 1500, 4200, .012, 220)))))
save('el_water', at(.45, (0, 1, sweep(.11, 330, 900, .7) * fall(.11, 18)), (.09, .6, sweep(.09, 520, 1300) * fall(.09, 24)), (.17, .35, sweep(.07, 700, 1700) * fall(.07, 30)), (0, .25, norm(band(noise(.3), 1200, 4000)) * fall(.3, 18, .01))))
save('el_star', notes(.8, (0, CELESTA, 'A6', 80), (.04, CELESTA, 'D7', 90), (.09, MUSICBOX, 'F7', 70)))
# Руны встали на место: мягкий деревянный стук.
save('land', at(.22, (0, 1, notes(.2, (0, MARIMBA, 'D3', 90))), (0, .3, norm(band(noise(.05), 300, 1400)) * fall(.05, 80))))
# Появилась спецруна: перелив вверх.
save('forge', at(1.1, (0, 1, notes(1.1, *((i * .055, HARP if i % 2 else CELESTA, n, 80 + i * 6) for i, n in enumerate(('D5', 'F5', 'A5', 'C6', 'D6', 'A6')))))))
# Луч спецруны и тяжёлый удар: низ с обертонами, иначе динамик телефона его не сыграет.
wind = sum(norm(band(noise(.6), f, f * 1.8)) * np.exp(-((t(.6) - c) / .09) ** 2) for f, c in ((500, .08), (1100, .15), (2300, .22), (4200, .3)))
save('whoosh', wind)
save('boom', at(1.1, (0, 1, np.tanh(3 * sweep(1.0, 170, 42, .5) * fall(1.0, 5))), (0, .5, norm(band(noise(.25), 200, 2600)) * fall(.25, 22, .001)), (.05, .35, norm(grains(.9, 40, 400, 2600, .04, 80)))))
# Рвутся когти босса: три быстрых росчерка.
save('rip', at(.6, *((i * .07, 1, norm(band(noise(.3), 900 + 500 * i, 5200)) * fall(.3, 13, .02)) for i in range(3)), (0, .5, np.tanh(2 * sweep(.4, 140, 60)) * fall(.4, 9))))
# Стрела Джефа. Полёт: щелчок тетивы и чистый звонкий свист, который проносится мимо. Попадание: «дзынь».
flight = t(.34) / .34
whistle = sum(g * np.sin(2 * np.pi * np.cumsum(k * (2350 + 900 * np.sin(np.pi * flight ** .8) - 350 * flight)) / RATE) for k, g in ((1, 1), (2, .28), (3, .1)))
save('arrowfly', at(.42, (0, .7, np.tanh(2 * sweep(.09, 620, 300)) * fall(.09, 45, .001)), (.01, 1, whistle * np.sin(np.pi * flight ** .7) ** 1.4), (.01, .3, norm(band(noise(.34), 3500, 8500)) * np.sin(np.pi * flight) ** 2)))
ting = sum(g * np.sin(2 * np.pi * f * t(.55)) * np.exp(-t(.55) * k) for f, g, k in ((1174.7, .5, 11), (2349.3, 1, 9), (3520, .45, 13), (5920, .3, 20), (7900, .18, 30)))
save('arrowhit', at(.6, (0, 1, norm(ting)), (0, .5, norm(band(noise(.03), 1800, 7000)) * fall(.03, 130, .0005))))

# Молот: свист замаха, тяжёлый удар с железным звоном и каменная крошка.
save('smash', at(1.0, (0, .3, norm(band(noise(.09), 700, 3000)) * np.linspace(0, 1, int(.09 * RATE)) ** 2), (.09, 1, np.tanh(4 * sweep(.5, 190, 48, .4) * fall(.5, 9, .001))),
                 (.09, .7, norm(band(noise(.16), 300, 4500)) * fall(.16, 32, .0005)), (.09, .4, norm(sum(np.sin(2 * np.pi * f * t(.7)) * np.exp(-t(.7) * k) for f, k in ((523, 9), (1244, 12), (2093, 15), (3310, 22))))), (.13, .5, norm(grains(.8, 46, 500, 3800, .035, 90)))))
# Факел: вспышка «пых», потом пламя гудит и трещит.
save('ignite', at(.6, (0, 1, norm(band(noise(.6), 120, 1100)) * fall(.6, 8, .06)), (0, .5, sweep(.3, 80, 260) * fall(.3, 12, .03))))
roar = norm(band(noise(1.1), 180, 1300)) * (1 + .5 * norm(band(noise(1.1), 6, 14))) * np.sin(np.pi * np.linspace(0, 1, int(1.1 * RATE)) ** .6)
save('fire', at(1.15, (0, .8, norm(roar)), (0, .7, norm(grains(1.1, 60, 1400, 6500, .012, 260))), (.05, .5, norm(grains(1.0, 14, 500, 1800, .03, 110)))))
# Знамя: короткий рог, ре и ля.
save('horn', notes(1.0, (0, BRASS, 'D4', 100), (0, BRASS, 'A3', 80), (.16, BRASS, 'A4', 115), (.16, BRASS, 'D4', 90)))
# Эликсир: бульканье вверх и звёздочки.
save('potion', at(1.0, *((i * .075, .8, sweep(.09, 240 + 55 * i, 520 + 120 * i, .8) * fall(.09, 22)) for i in range(6)), (.42, .7, notes(.55, (0, CELESTA, 'A5', 90), (.06, CELESTA, 'D6', 95), (.12, CELESTA, 'F6', 100)))))
# Посох: порыв ветра по кругу.
save('gust', sum(norm(band(noise(.9), f, f * 1.6)) * np.sin(np.pi * np.linspace(0, 1, int(.9 * RATE))) ** 1.5 * (.6 + .4 * np.sin(2 * np.pi * 2.4 * t(.9) + i)) for i, f in enumerate((380, 800, 1700))))
