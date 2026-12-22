"""Музыка игры: ноты записаны здесь, звучат через свободный банк FluidR3 (лицензия MIT).

Запуск: python3 compose.py [имя ...]   Нужны: fluidsynth, fluid-soundfont-gm, ffmpeg, pip install mido numpy scipy
Результат: Assets/StreamingAssets/music/<имя>.mp3 и длина круга в секундах (её вписываем в game-data.json → music).

Все темы в ре миноре и растут из одного мотива Хранителей: на титуле он целиком, в дороге приплясывает,
в бою его ведут валторны, у боссов он в низкой меди, в прощании остаётся одно пианино.
Ноты комбо (sfx/note.mp3) берут ту же гамму, поэтому каскады звучат в тон музыке.
"""
import os, random, subprocess, sys, tempfile
import mido, numpy as np
from scipy.io import wavfile
from scipy.signal import butter, fftconvolve, sosfilt

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '../../Assets/StreamingAssets/music')
FONT = '/usr/share/sounds/sf2/FluidR3_GM.sf2'
RATE, TPB, TAIL = 44100, 480, 4.0

NAMES = {'C': 0, 'D': 2, 'E': 4, 'F': 5, 'G': 7, 'A': 9, 'B': 11}


def midi(name):
    """'Bb4' → 70"""
    shift = name.count('#') - name.count('b')
    return NAMES[name[0]] + shift + 12 * (int(name[-1]) + 1)


CHORDS = {
    'Dm': (2, 5, 9), 'Bb': (10, 2, 5), 'F': (5, 9, 0), 'C': (0, 4, 7), 'Gm': (7, 10, 2), 'Am': (9, 0, 4),
    'A': (9, 1, 4), 'Eb': (3, 7, 10), 'Dsus': (2, 7, 9),
}

# Инструменты General MIDI
PIANO, CELESTA, MUSICBOX, GUITAR, FIDDLE, CELLO, BASS, TREMOLO, PIZZ, HARP, TIMPANI, STRINGS, SLOW, CHOIR, TRUMPET, TROMBONE, TUBA, HORN, BRASS, OBOE, FLUTE, RECORDER, OCARINA, WHISTLE, PAD, BELLS, TAIKO = \
    0, 8, 10, 24, 40, 42, 43, 44, 45, 46, 47, 48, 49, 52, 56, 57, 58, 60, 61, 68, 73, 74, 79, 78, 89, 14, 116


class Song:
    def __init__(self, bpm, bars, seed=1):
        self.bpm, self.bars, self.rnd = bpm, bars, random.Random(seed)
        self.parts, self.drums = {}, []

    @property
    def seconds(self): return self.bars * 4 * 60 / self.bpm

    def note(self, part, beat, pitch, dur, vel, loose=0.012):
        jitter = self.rnd.gauss(0, loose) if beat > 0.02 else 0
        self.parts.setdefault(part, []).append((max(0, beat + jitter), pitch, dur, max(1, min(127, int(vel + self.rnd.gauss(0, 3))))))

    def line(self, part, bar, text, vel, up=0, legato=0.98):
        """Мелодия: 'D5:1.5 E5:.5 -:1' — нота и длина в долях, «-» — пауза."""
        beat = bar * 4
        for token in text.split():
            name, length = token.split(':'); length = float(length)
            if name != '-':
                accent = 6 if beat % 4 == 0 else 2 if beat % 2 == 0 else 0
                self.note(part, beat, midi(name) + up, length * legato, vel + accent)
            beat += length

    def chords(self, part, bar, names, vel, low=55, dur=4, legato=1.02):
        """Протянутые аккорды в тесном расположении не ниже low."""
        for k, name in enumerate(names.split()):
            for pc in CHORDS[name]:
                self.note(part, bar * 4 + k * dur, low + (pc - low) % 12, dur * legato, vel, 0.02)

    def roots(self, part, bar, names, vel, low=36, dur=4, pattern=((0, 0, 4),)):
        """Бас: pattern — (доля, сдвиг в полутонах, длина) внутри аккорда."""
        for k, name in enumerate(names.split()):
            root = low + (CHORDS[name][0] - low) % 12
            for at, shift, length in pattern: self.note(part, bar * 4 + k * dur + at, root + shift, length, vel)

    def arps(self, part, bar, names, vel, order, step, low=50, dur=4, ring=1.6):
        """Перебор: order — номера ступеней аккорда, каждые три — октава выше."""
        for k, name in enumerate(names.split()):
            tones = sorted(low + (pc - low) % 12 for pc in CHORDS[name])
            for i in range(int(dur / step)):
                n = order[i % len(order)]
                self.note(part, bar * 4 + k * dur + i * step, tones[n % 3] + 12 * (n // 3), step * ring, vel + (5 if i % 4 == 0 else 0))

    def beat(self, bar, bars, hits):
        """Ударные канала 10: hits — {нота: строка из 16 знаков}, громкость 1–9."""
        for b in range(bar, bar + bars):
            for key, row in hits.items():
                for i, ch in enumerate(row):
                    if ch != '.': self.drums.append((b * 4 + i * 4 / len(row), key, int(ch) * 13))

    def taiko(self, bar, bars, row, vel=100, low=38):
        """Большие барабаны: a — низкий, b — выше, заглавная — удар сильнее."""
        for b in range(bar, bar + bars):
            for i, ch in enumerate(row):
                if ch != '.': self.note('taiko', b * 4 + i * 4 / len(row), low + (7 if ch in 'bB' else 0), 1, vel + (18 if ch.isupper() else -8), 0.006)


def write_midi(song, setup, path):
    mid = mido.MidiFile(ticks_per_beat=TPB); track = mido.MidiTrack(); mid.tracks.append(track)
    track.append(mido.MetaMessage('set_tempo', tempo=mido.bpm2tempo(song.bpm)))
    events, channels = [], [c for c in range(16) if c != 9]
    for (part, notes), ch in zip(song.parts.items(), channels):
        program, volume, pan, reverb = setup[part]
        events.append((0, 0, mido.Message('program_change', channel=ch, program=program)))
        for control, value in ((7, volume), (10, pan), (91, reverb), (93, 12)): events.append((0, 0, mido.Message('control_change', channel=ch, control=control, value=value)))
        for beat, pitch, dur, vel in notes:
            t = int(beat * TPB)
            events.append((t, 2, mido.Message('note_on', channel=ch, note=pitch, velocity=vel)))
            events.append((t + max(20, int(dur * TPB)), 1, mido.Message('note_off', channel=ch, note=pitch)))
    events.append((0, 0, mido.Message('control_change', channel=9, control=91, value=60)))
    for beat, key, vel in song.drums:
        t = int(beat * TPB)
        events += [(t, 2, mido.Message('note_on', channel=9, note=key, velocity=min(127, vel))), (t + 200, 1, mido.Message('note_off', channel=9, note=key))]
    now = 0
    for t, _, msg in sorted(events, key=lambda e: e[:2]): track.append(msg.copy(time=t - now)); now = t
    mid.save(path)


def hall(x, wet, seconds=2.6):
    """Зал: шум, затухающий по экспоненте, свой для каждого уха."""
    rng = np.random.default_rng(7); n = int(seconds * RATE); t = np.arange(n) / RATE
    low = butter(2, 5200, fs=RATE, output='sos'); out = np.zeros_like(x)
    for ch in range(2):
        ir = sosfilt(low, rng.normal(size=n)) * np.exp(-t * 6.9 / seconds) * np.minimum(1, t / 0.012)
        out[:, ch] = fftconvolve(x[:, ch], ir / np.sqrt((ir ** 2).sum()))[:len(x)]
    return x * (1 - wet * 0.4) + out * wet


def render(name, song, setup, wet=0.28, loud=-19):
    with tempfile.TemporaryDirectory() as tmp:
        mid, raw, wav = (os.path.join(tmp, f) for f in ('a.mid', 'raw.wav', 'out.wav'))
        write_midi(song, setup, mid)
        subprocess.run(['fluidsynth', '-ni', '-g', '0.45', '-r', str(RATE), '-R', '1', '-C', '1', '-F', raw, FONT, mid], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        _, x = wavfile.read(raw); x = x.astype(np.float64) / 32768
        n = int((song.seconds + TAIL) * RATE); x = np.pad(x, ((0, max(0, n - len(x))), (0, 0)))[:n]
        x = sosfilt(butter(2, 38, 'high', fs=RATE, output='sos'), hall(x, wet), axis=0)
        fade = int(1.5 * RATE); x[-fade:] *= np.linspace(1, 0, fade)[:, None] ** 2
        x /= np.abs(x).max() * 1.05; wavfile.write(wav, RATE, (x * 32767).astype(np.int16))
        os.makedirs(OUT, exist_ok=True); mp3 = os.path.join(OUT, name + '.mp3')
        subprocess.run(['ffmpeg', '-y', '-v', 'error', '-i', wav, '-af', f'acompressor=threshold=-20dB:ratio=2:attack=25:release=250,loudnorm=I={loud}:TP=-2:LRA=11', '-ar', str(RATE), '-c:a', 'libmp3lame', '-b:a', '96k', '-map_metadata', '-1', mp3], check=True)
    print(f'{name}: loop {song.seconds:.3f}, {os.path.getsize(mp3) // 1024} KB')


# Мотив Хранителей: восемь тактов и ответ
THEME = 'D5:1.5 E5:.5 F5:1 A5:1  G5:1.5 F5:.5 D5:2  C5:1 F5:1 A5:1 C6:1  G5:3 E5:1  D5:1.5 E5:.5 F5:1 A5:1  Bb5:1.5 A5:.5 F5:2  G5:1 F5:.5 E5:.5 C5:1 E5:1  D5:4'
THEME_CHORDS = 'Dm Bb F C Dm Bb C Dm'
ANSWER = 'A5:2 C6:1 A5:1  G5:3 E5:1  F5:1.5 G5:.5 A5:1 D5:1  F5:3 D5:1  A5:2 C6:1 D6:1  C6:1.5 G5:.5 E5:2  F5:1 E5:1 D5:1 C5:1  D5:4'
ANSWER_CHORDS = 'F C Dm Bb F C Gm Dm'


def home():
    """Титул и Убежище: вечер в деревне, тепло и немного грусти."""
    s = Song(80, 26, 3)
    ch = 'Dm Bb ' + THEME_CHORDS + ' ' + ANSWER_CHORDS + ' ' + THEME_CHORDS
    s.arps('harp', 0, ch, 58, (0, 2, 3, 4, 5, 4, 3, 2), 0.5, low=43, ring=3)
    s.chords('pad', 0, ch, 44, low=55); s.roots('cello', 2, ' '.join(ch.split()[2:]), 52, low=38, pattern=((0, 0, 2.9), (3, 7, 1)))
    s.line('flute', 2, THEME, 74); s.line('oboe', 10, ANSWER, 66, up=-12)
    s.line('bells', 10, 'F6:4 E6:4 D6:4 D6:4 A6:4 G6:4 G6:4 D6:4', 40)
    s.line('flute', 18, THEME, 78); s.line('fiddle', 18, 'A4:4 F4:4 A4:4 G4:4 A4:4 D5:4 C5:4 A4:4', 54)
    return s, dict(harp=(HARP, 100, 50, 70), pad=(SLOW, 88, 74, 80), cello=(CELLO, 100, 84, 60), flute=(FLUTE, 70, 60, 80), oboe=(OBOE, 68, 72, 80), bells=(CELESTA, 100, 40, 90), fiddle=(SLOW, 88, 44, 80)), 0.34, -20


def road():
    """Карта пути: бодрый шаг отряда, свирель и гитара."""
    s = Song(108, 32, 5)
    a = 'Dm C Bb F Dm C Bb Dm'; b = 'F C Gm Dm F C A Dm'; ch = ' '.join((a, a, b, a))
    s.arps('guitar', 0, ch, 62, (0, 3, 2, 3, 1, 3, 2, 4), 0.5, low=50, ring=1.3)
    s.roots('bass', 0, ch, 70, low=38, pattern=((0, 0, 0.9), (2, 7, 0.9), (3.5, 0, 0.4)))
    tune = 'D5:.75 E5:.25 F5:.5 G5:.5 A5:1 D5:1  G5:.75 F5:.25 E5:.5 C5:.5 E5:2  F5:.75 G5:.25 F5:.5 D5:.5 Bb4:1 D5:1  C5:.5 F5:.5 A5:1 G5:1 F5:1  D5:.75 E5:.25 F5:.5 G5:.5 A5:1 C6:1  G5:.75 A5:.25 G5:.5 E5:.5 C5:2  D5:.5 F5:.5 Bb5:1 A5:.5 F5:.5 E5:1  D5:3 -:1'
    turn = 'A5:1 C6:1 A5:.5 G5:.5 F5:1  G5:1.5 E5:.5 C5:2  Bb5:1 A5:.5 G5:.5 F5:1 G5:1  A5:2 F5:2  A5:1 C6:1 D6:.5 C6:.5 A5:1  G5:1.5 A5:.5 E5:2  C#5:.5 E5:.5 A5:1 G5:.5 F5:.5 E5:1  D5:3 -:1'
    s.line('pipe', 0, tune, 76, legato=0.85); s.line('pipe', 8, tune, 80, legato=0.85); s.line('fiddle', 16, turn, 74, legato=0.9); s.line('pipe', 24, tune, 82, legato=0.85)
    s.line('fiddle', 24, tune, 56, up=-12, legato=0.9); s.chords('pad', 8, ' '.join((a, b, a)), 38, low=55)
    s.beat(4, 28, {54: '....2.......2...'}); s.taiko(8, 24, 'a..b..a.a..b.bab', 62)
    return s, dict(guitar=(GUITAR, 92, 44, 50), bass=(PIZZ, 112, 64, 40), pipe=(RECORDER, 64, 70, 70), fiddle=(FIDDLE, 82, 52, 70), pad=(STRINGS, 84, 80, 70), taiko=(TAIKO, 112, 64, 60)), 0.22, -20


def battle():
    """Обычный бой: струнные подгоняют, валторны ведут мотив."""
    s = Song(124, 32, 7); a = 'Dm Dm Bb C Dm Dm Bb A'; b = 'F C Dm Bb F C Gm A'; ch = ' '.join((a, a, b, a))
    drive = ((0, 0, .4), (.5, 0, .4), (1, 0, .4), (1.5, 7, .4), (2, 0, .4), (2.5, 0, .4), (3, 10, .4), (3.5, 7, .4))
    s.roots('low', 0, ch, 78, low=38, pattern=drive); s.arps('strings', 0, ch, 60, (0, 1, 2, 1, 3, 2, 1, 2), 0.5, low=57, ring=0.8)
    s.taiko(0, 32, 'A..a..b.A.a...bb', 88)
    s.beat(16, 16, {54: '....2.......2...'})
    for bar in (0, 8, 16, 24): s.beat(bar, 1, {49: '5...............'})
    hero = 'D4:3 F4:1 A4:3 G4:1 F4:2 D4:2 E4:2 C4:2 D4:3 F4:1 A4:2 C5:2 Bb4:2 A4:1 F4:1 E4:4'
    s.line('horn', 8, hero, 84); s.chords('brass', 8, a, 46, low=50)
    s.line('violins', 16, 'A5:2 C6:1 A5:1 G5:3 E5:1 F5:1.5 G5:.5 A5:2 F5:2 D5:2 A5:2 C6:1 D6:1 C6:3 G5:1 Bb5:1 A5:1 G5:1 F5:1 E5:2 C#5:2', 78)
    s.line('horn', 16, 'F4:4 E4:4 D4:4 D4:4 F4:4 G4:4 G4:4 E4:4', 66)
    s.line('horn', 24, hero, 90); s.line('violins', 24, hero, 74, up=12); s.chords('brass', 24, a, 56, low=50)
    return s, dict(low=(CELLO, 112, 78, 40), strings=(STRINGS, 104, 46, 50), taiko=(TAIKO, 122, 64, 55), horn=(HORN, 68, 54, 70), brass=(TROMBONE, 70, 84, 60), violins=(STRINGS, 86, 40, 70)), 0.22, -18


def deep():
    """Бой во мраке, тумане и паутине: крадёмся, а не бежим."""
    s = Song(100, 28, 9); a = 'Dm Dm Eb Dm Bb Gm A A'; ch = 'Dm Dm Eb Dm ' + ' '.join((a, a, a))
    s.arps('pizz', 0, ch, 66, (0, 2, 1, 3, 2, 4, 1, 3), 0.5, low=50, ring=0.6); s.roots('drone', 0, ch, 60, low=26, pattern=((0, 0, 4),))
    s.taiko(0, 28, 'A.....a...b.....', 80); s.taiko(12, 16, '....b.....a..bab', 60)
    s.chords('choir', 4, ' '.join((a, a, a)), 50, low=53); s.chords('trem', 12, ' '.join((a, a)), 40, low=62)
    s.line('glass', 4, 'A5:1 F5:1 D6:2 -:2 E5:1 F5:1 Bb5:1 G5:1 Eb6:2 A5:2 F5:2 D6:1.5 F5:.5 Bb5:2 G5:2 D5:2 C#6:1 A5:1 E5:2 A5:3 -:1', 58)
    low = 'D4:3 E4:1 F4:4 G4:3 Eb4:1 D4:4 F4:2 D4:2 G4:2 Bb4:2 A4:3 G4:1 E4:2 C#4:2'
    s.line('cello', 12, low, 82); s.line('cello', 20, low, 86); s.line('flute', 20, low, 62, up=12)
    s.line('glass', 20, 'D6:4 A5:4 G5:4 F5:4 D6:4 Bb5:4 A5:4 E6:4', 48)
    return s, dict(pizz=(PIZZ, 92, 50, 70), drone=(BASS, 108, 64, 50), taiko=(TAIKO, 120, 64, 80), choir=(CHOIR, 96, 64, 90), trem=(TREMOLO, 80, 84, 80), glass=(CELESTA, 92, 36, 95), cello=(CELLO, 78, 76, 70), flute=(FLUTE, 72, 46, 90)), 0.34, -19


def boss():
    """Босс: полный оркестр, хор и медь."""
    s = Song(140, 40, 11); a = 'Dm Dm Bb Bb Gm Gm A A'; b = 'Dm C Bb A Dm F Gm A'; ch = ' '.join((a, a, b, a, b))
    s.roots('low', 0, ch, 88, low=38, pattern=((0, 0, .4), (.5, 0, .2), (.75, 0, .2), (1, 0, .4), (1.5, 12, .4), (2, 0, .4), (2.5, 0, .2), (2.75, 0, .2), (3, 1, .4), (3.5, 0, .4)))
    s.arps('strings', 0, ch, 66, (3, 2, 1, 2, 3, 4, 3, 2), 0.25, low=57, ring=0.9)
    s.taiko(0, 40, 'A.aaA.b.A.aab.bb', 96); s.roots('timp', 8, ' '.join(ch.split()[8:]), 86, low=38, pattern=((0, 0, 1), (2.5, 0, .5), (3, 0, 1)))
    for bar in range(0, 40, 4): s.beat(bar, 1, {49: '6...............'} if bar % 8 == 0 else {55: '4...............'})
    for bar in range(8): s.chords('brass', bar, a.split()[bar], 74, low=50, dur=1, legato=0.5)
    theme = 'D4:1.5 E4:.5 F4:1 A4:1 G4:1.5 F4:.5 D4:2 Bb3:1 D4:1 F4:1 Bb4:1 D5:2 Bb4:1 F4:1 G4:1.5 A4:.5 Bb4:1 D5:1 C5:1 Bb4:1 G4:2 A4:2 C#5:2 E5:2 A4:2'
    s.line('horn', 8, theme, 96); s.line('tromb', 8, theme, 80, up=-12); s.chords('choir', 8, a, 62, low=57)
    high = 'D5:2 F5:2 E5:2 C5:2 D5:2 Bb4:2 C#5:2 E5:2 F5:2 A5:2 A5:2 C6:2 Bb5:2 G5:2 A5:1 G5:1 E5:1 C#5:1'
    s.line('trumpet', 16, high, 84); s.chords('brass', 16, b, 62, low=50); s.chords('choir', 16, b, 66, low=57)
    s.chords('choir', 24, a, 78, low=60); s.line('strings2', 24, 'D6:4 A5:4 Bb5:4 F5:4 G5:4 D6:4 C#6:4 A5:4', 70)
    s.line('trumpet', 32, high, 92); s.line('horn', 32, high, 90, up=-12); s.chords('brass', 32, b, 72, low=50); s.chords('choir', 32, b, 74, low=60)
    return s, dict(low=(CELLO, 120, 80, 40), strings=(STRINGS, 96, 42, 50), taiko=(TAIKO, 122, 64, 60), timp=(TIMPANI, 112, 70, 60), brass=(BRASS, 84, 78, 60), horn=(HORN, 66, 52, 70), tromb=(TROMBONE, 66, 86, 60), choir=(CHOIR, 94, 64, 90), trumpet=(TRUMPET, 76, 58, 70), strings2=(STRINGS, 88, 36, 80)), 0.24, -17


def farewell():
    """Прощание с Чарльзом: мотив остаётся один, потом к нему присоединяется виолончель."""
    s = Song(66, 18, 13); ch = 'Dm Bb ' + THEME_CHORDS + ' ' + ANSWER_CHORDS
    s.arps('piano', 0, ch, 44, (0, 2, 3, 4, 3, 2, 3, 2), 0.5, low=43, ring=2.2); s.line('melody', 2, THEME, 80)
    s.line('box', 10, ANSWER, 50, up=12); s.line('cello', 10, ANSWER, 70, up=-12); s.chords('pad', 6, ' '.join(ch.split()[6:]), 38, low=55)
    return s, dict(piano=(PIANO, 118, 54, 80), melody=(PIANO, 120, 70, 80), box=(MUSICBOX, 92, 40, 100), cello=(CELLO, 58, 78, 80), pad=(SLOW, 88, 64, 90)), 0.38, -20


if __name__ == '__main__':
    songs = dict(home=home, road=road, battle=battle, deep=deep, boss=boss, farewell=farewell)
    for wanted in sys.argv[1:] or songs:
        song, setup, wet, loud = songs[wanted](); render(wanted, song, setup, wet, loud)
