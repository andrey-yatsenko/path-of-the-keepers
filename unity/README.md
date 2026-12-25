# Тропа Хранителей — Unity

Unity **6000.7.1f1**. Логика боя — чистый C# (`Assets/Scripts/Core`, без UnityEngine). Правила и баланс ведём здесь; браузерный прототип остановлен на правилах v32.

## Открыть и поиграть
1. Unity Hub → **Add → Add project from disk** → эта папка `unity/`.
2. Game view: выбери портретное разрешение (например 1080×1920).
3. Нажми **Play** в любой сцене — игра соберёт экран сама (`GameBoot`). Прогресс по главам хранится в PlayerPrefs.

Управление: свайп руны или тап по двум соседним; герои, Реликвия и бустеры — кнопки внизу.

## Правила кода
[CODE_STYLE.md](CODE_STYLE.md): стиль, DRY, KISS, быстродействие и проверки перед коммитом.

## Проверки
- **Window → General → Test Runner → EditMode → ParityTests** — бои с теми же сидами сверяются с сохранёнными эталонами.
- Без Unity (нужен .NET 8): `cd Tools~/CoreSim && dotnet run -- parity` · `dotnet run -- campaign chapter2 300` (бот-новичок проходит главу подряд: победы с первой попытки против цели `target`, здоровье между уровнями) · `dotnet run -- sim chapter2 100 novice` (каждый уровень отдельно).
- Те же тесты, что в Test Runner, и проверка текстов, без Unity: `bash scripts/check.sh` из корня репозитория.
- Новые эталоны после осознанной правки правил или уровней: `cd Tools~/CoreSim && dotnet run -- golden`.
- Данные: `Assets/Resources/Data/game-data.json` — уровни, правила и цены, правится прямо здесь.

## MCP for Unity
Пакет `com.coplaydev.unity-mcp` уже в `Packages/manifest.json`. Нужен `uv` (`brew install uv`), затем **Window → MCP for Unity → Configure All Detected Clients**.

## Экран боя
- `BattleView` — порядок анимаций, `BattleView.Layout` — раскладка, `BoardView` — живые руны по `Tile.id`, `Vfx` — частицы, лучи, цифры, `Ui` — фигуры, нарисованные кодом.
- Картинки: `Assets/Resources/Art` (руны, спецруны, помехи, портреты, иконки, фоны). Замени PNG с тем же именем, и игра возьмёт новый арт; импорт настроит `Assets/Editor/ArtImport.cs`.

## Тексты и языки
Все тексты лежат в `Assets/Resources/Localization/strings.csv`: столбец `key`, дальше по столбцу на язык, последний `note`. Английский основной, пустая ячейка берётся из него. Файл открывается в Excel, сохранять как «CSV UTF-8».
- Новый язык = новый столбец с кодом (например `de`) и его название в строке `lang.name`: он сам появится в настройках.
- `{0}`, `{1}` и теги `<em>` не удалять. После правок запусти тест `LocTests`: он найдёт пропуски и сломанные `{0}`.

## Сборка для браузера
Меню Keepers → Build Web, результат в `unity/Builds/Web`; скопируй его в `play/` в корне репозитория. Для публикации собирай из копии проекта с `Tools~/web-manifest.json` вместо `Packages/manifest.json`: без редакторского пакета MCP игра на несколько мегабайт легче. GitHub Pages раздаёт эту папку: https://andrey-yatsenko.github.io/path-of-the-keepers/play/
- Шрифт лежит в `Resources/Fonts`: в браузере нет системных шрифтов, без него пропадёт кириллица.
- `WebGLTemplates/Keepers` прячет JSPI, иначе в Chrome касания дают ошибку, и включает звук в Safari по касанию.

## Что вокруг боя
- `Scripts/Core/Meta.cs` — прогресс и правила: звёзды, жизни, медь и золото, навыки, достижения, журнал боёв. Без Unity, проверяется тестом `MetaTests`. Сохраняется строкой JSON в PlayerPrefs `keepers.meta`.
- `BattleView.Map.cs` — титул и карта пути, `BattleView.Flow.cs` — переходы, магазин, итог боя, Поход, `BattleView.Window.cs` — общее окно, сообщения и реплики.
- Магазин пробный: золото выдаётся бесплатно, оплаты нет.
- Настройки → Журнал боёв → «Скопировать отчёт»: итоги боёв тестера одним текстом.
