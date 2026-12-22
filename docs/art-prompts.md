# Промпты для недостающей графики

Стиль задают новые портреты врагов (`unity/Assets/Resources/Art/Portraits2/boar.png`) и героев (`Art/Heroes/jeff.jpg`). Лучше всего прикладывать к каждому запросу одну из этих картинок как образец стиля.

Общие правила для всех картинок:
- квадрат 1024×1024, PNG;
- без текста, рамок и подписей;
- голова и плечи по центру, морда целиком внутри круга диаметром ~85% кадра: игра обрезает портрет кругом;
- однотонный мягкий фон, разный по цвету у разных врагов.

Готовые картинки положи в библиотеку проекта с именами из таблиц ниже: я разложу их по папкам игры и проверю, как они смотрятся в бою. Код для них менять не нужно.

## 1. Враги: 9 портретов, у каждого обычный и злой вариант

Злой вариант (`_rage`) игра показывает на миг при ударе и во второй фазе босса. Композиция в нём та же, меняется только выражение морды.

**Общее начало каждого промпта (вставлять перед описанием врага):**

> Painterly storybook fantasy illustration, head-and-shoulders portrait of a forest creature, detailed fur and texture, warm earthy colours, soft rim light, centered composition, the whole head fits inside a circle, plain softly painted background, square 1024x1024, no text, no frame, same style as the reference image.

**Добавка для злого варианта:**

> Same character, same pose and framing, now enraged: eyes glowing orange-red, bared teeth, bristling fur, a puff of breath or sparks, slightly darker background.

| Файл | Кто (уровни) | Описание для промпта |
|---|---|---|
| `wolf` | Стая серых волков (1-11) | A grey forest wolf, lean and wary, yellow eyes, scruffy winter fur, a few pine needles caught in it. Background: cold slate blue. |
| `wolfboss` | Вожак стаи, босс главы 1 (1-12) | A huge grey wolf pack leader, battle-scarred muzzle with three claw scars across one eye, a torn ear, a crude leather collar with a bone charm. Proud and menacing. Background: deep dusk red. |
| `bat` | Нетопырь (1-7 и др.) | A small fluffy dark-brown bat with big ears and leathery wings folded around its face, mischievous red eyes, tiny fangs. Background: dark violet. |
| `frost` | Морозный дух (1-8) | A small ice spirit shaped like a living teardrop of frost, pale blue glowing body, frosty wisps instead of hair, calm cold eyes, snowflakes around. Background: icy pale teal. |
| `badger` | Каменный барсук-тролль (1-9, 2-8) | A stocky badger-troll with patches of grey stone and moss growing on its fur, heavy brow, small determined eyes, a pebble necklace. Background: mossy olive green. |
| `necro` | Крысиный некромант, босс главы 2 (1-10, 2-12) | A gaunt rat necromancer in a tattered dark hood, glowing green eyes, a bone amulet and a crooked staff topped with a small skull, faint green magic smoke. Background: murky swamp green. |
| `ratking` | Крысиный вожак-сапёр (2-11) | A burly rat sapper captain with a dented miner's helmet with a candle on it, a soot-smeared face, a coil of fuse rope over the shoulder, a confident grin. Background: smoky orange-brown. |
| `spider` | Паучиха-ткачиха, Королева пауков (3-1, 3-2, 3-6 до 3-8) | A large forest spider weaver with a fuzzy purple-black body, many shiny dark eyes, delicate silver web threads in its legs, slightly sly look. Background: misty night blue with faint web. |
| `oak` | Древень-корень, Старый древень (3-3, 3-5) | An ancient living tree stump creature with a face in the bark, glowing amber eyes deep in knots, roots like a beard, mushrooms and moss on top. Background: deep forest green. |

Не обязательно: у Королевы пауков (3-8) сейчас тот же портрет, что у ткачихи. Если хочется отдельного босса — `spiderqueen`: «A regal spider queen with a crown of thorns and dewdrops, larger and more ornate than the common spider, glowing violet eyes. Background: dark royal purple.» Подключить её в уровень — правка данных уровня, это я сделаю.

## 2. Белка-попутчица (глава 3)

Портрет в стиле героев: с фоном, квадрат, игра обрежет кругом. Файл: `Art/Heroes/squirrel.jpg`.

> Painterly storybook fantasy illustration in the same style as the reference hero portrait (Yorkshire terrier ranger). A red forest squirrel scout, bright green eyes, fluffy tail curling behind her shoulder, a small leaf-green hooded scarf and a leather satchel with acorns, clever and friendly expression, head-and-shoulders, centered, softly painted forest background in warm green and orange, square 1024x1024, no text, no frame.

## 3. Иконка приложения

Сейчас на iPhone стоит стандартная иконка Unity. Нужен один PNG 1024×1024 без прозрачности; положи его в библиотеку проекта, я подключу.

> App icon for a cozy fantasy match-3 game "Path of the Keepers": a glowing leaf-green rune gem in front of a small Yorkshire terrier ranger in a green hood, warm golden light, painterly storybook style, bold simple silhouette readable at small size, rich dark-green background, square 1024x1024, no text, no transparency, no rounded corners.
