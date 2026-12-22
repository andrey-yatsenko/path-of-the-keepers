"""Шрифт игры из Alegreya (OFL, без зарезервированного имени) → Assets/Resources/Fonts/Keepers-*.ttf.

Книжный, «вырезанный пером» рисунок с полной кириллицей. Что меняем: берём две толщины из вариативного файла,
цифры делаем одного роста с буквами (у Alegreya по умолчанию старинные, пляшущие), выравниваем высоту строки
под вёрстку игры и чуть увеличиваем буквы.
Запуск: python3 make_fonts.py Alegreya[wght].ttf   (файл — из github.com/google/fonts, ofl/alegreya)
"""
import os, sys
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources/Fonts')
WEIGHTS = {'Regular': 620, 'Bold': 860}
EM = 970                          # меньше кегельная площадка — крупнее буквы; при 970 строки не шире, чем были у Philosopher
ASCENT, DESCENT = 0.90, 0.22      # доли кегля
CHARS = [*range(0x20, 0x17F), *range(0x400, 0x460), 0x490, 0x491, 0x2BC, *range(0x2010, 0x203B), 0x20AC, 0x2116, *range(0x2190, 0x219A), 0x2212, 0x2248, 0x2264, 0x2265]


def lining_digits(font):
    """Цифры ростом с заглавную сразу в таблице символов: Unity Text не включает возможности OpenType."""
    gsub, swap = font['GSUB'].table, {}
    for record in gsub.FeatureList.FeatureRecord:
        if record.FeatureTag == 'lnum':
            for i in record.Feature.LookupListIndex:
                for sub in gsub.LookupList.Lookup[i].SubTable: swap.update(getattr(sub, 'ExtSubTable', sub).mapping)
    for table in font['cmap'].tables:
        for code in range(ord('0'), ord('9') + 1):
            if code in table.cmap: table.cmap[code] = swap.get(table.cmap[code], table.cmap[code])  # таблицы бывают общими


def build(source, style, weight):
    font = instancer.instantiateVariableFont(TTFont(source), {'wght': weight}); lining_digits(font)
    options = subset.Options(layout_features=['kern', 'ccmp', 'locl', 'mark'], hinting=False, name_IDs=['*'])
    cut = subset.Subsetter(options); cut.populate(unicodes=CHARS); cut.subset(font)
    font['head'].unitsPerEm = EM; up, down = round(ASCENT * EM), round(DESCENT * EM); hhea, os2 = font['hhea'], font['OS/2']
    hhea.ascent, hhea.descent, hhea.lineGap = up, -down, 0
    os2.sTypoAscender, os2.sTypoDescender, os2.sTypoLineGap, os2.usWinAscent, os2.usWinDescent = up, -down, 0, up, down
    for record in font['name'].names:
        if record.nameID in (1, 16): record.string = 'Keepers'
        elif record.nameID in (2, 17): record.string = style
        elif record.nameID == 4: record.string = 'Keepers ' + style
        elif record.nameID == 6: record.string = 'Keepers-' + style
    font.save(os.path.join(OUT, f'Keepers-{style}.ttf'))


if __name__ == '__main__':
    for style, weight in WEIGHTS.items(): build(sys.argv[1], style, weight)
