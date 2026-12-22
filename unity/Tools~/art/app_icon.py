"""Иконка приложения: портрет героя крупно, в деревянно-золотой раме по форме иконки iOS.
Запуск: python3 app_icon.py → Assets/AppIcon/icon.png (1024×1024, без прозрачности: так требует App Store)."""
from pathlib import Path
from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
SIZE, RADIUS = 1024, 230                      # радиус скругления, которым iOS обрежет иконку
CROP = (165, 50, 865, 750)                    # голова и плечи в портрете 1024×1024
RIM = [(0, (58, 34, 18)), (30, (240, 196, 92)), (42, (150, 98, 34)), (50, (74, 44, 24))]  # отступ от края и цвет слоя


def plate(inset):
    """Маска скруглённого квадрата с отступом от края, со сглаживанием."""
    k = 2
    m = Image.new('L', (SIZE * k, SIZE * k))
    ImageDraw.Draw(m).rounded_rectangle([inset * k, inset * k, (SIZE - inset) * k - 1, (SIZE - inset) * k - 1], (RADIUS - inset) * k, fill=255)
    return m.resize((SIZE, SIZE), Image.LANCZOS)


face = Image.open(ROOT / 'Assets/Resources/Art/Heroes/jeff.jpg').convert('RGB').crop(CROP).resize((SIZE, SIZE), Image.LANCZOS)
face = ImageEnhance.Contrast(ImageEnhance.Color(face).enhance(1.15)).enhance(1.08)
out = Image.new('RGB', (SIZE, SIZE), RIM[0][1])
light = Image.linear_gradient('L').resize((SIZE, SIZE)).point(lambda v: 255 - v * 90 // 255)  # рама светлее сверху
for inset, color in RIM[1:]:
    layer = ImageChops.multiply(Image.new('RGB', (SIZE, SIZE), color), Image.merge('RGB', [light] * 3))
    out.paste(layer, mask=plate(inset))
hole = plate(60)
shade = ImageChops.invert(hole).filter(ImageFilter.GaussianBlur(46)).point(lambda v: min(255, v * 5 // 4))  # тень рамы на портрете
face.paste((20, 26, 12), mask=shade)
out.paste(face, mask=hole)
out.save(ROOT / 'Assets/AppIcon/icon.png')
