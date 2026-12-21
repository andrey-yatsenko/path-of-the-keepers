# Тропа Хранителей — Unity

Unity **6000.7.1f1**. Логика боя — чистый C# (`Assets/Scripts/Core`, без UnityEngine), перенос `prototype/core.js` один в один.

## Открыть и поиграть
1. Unity Hub → **Add → Add project from disk** → эта папка `unity/`.
2. Game view: выбери портретное разрешение (например 1080×1920).
3. Нажми **Play** в любой сцене — игра соберёт экран сама (`GameBoot`). Прогресс по главам хранится в PlayerPrefs.

Управление: свайп руны или тап по двум соседним; герои, Реликвия и бустеры — кнопки внизу.

## Проверки
- **Window → General → Test Runner → EditMode → ParityTests** — бои на C# сверяются с эталонами браузерной версии.
- Без Unity (нужен .NET 8): `cd Tools~/CoreSim && dotnet run -- parity` · `dotnet run -- sim chapter2 100 novice` (процент побед бота по уровням).
- Новые эталоны после правок прототипа: `node Tools~/parity/make-goldens.js 6 > Tools~/parity/goldens.json`.
- Данные: `Assets/Resources/Data/game-data.json` — тот же `DATA`, что в `prototype/data.js`.

## MCP for Unity
Пакет `com.coplaydev.unity-mcp` уже в `Packages/manifest.json`. Нужен `uv` (`brew install uv`), затем **Window → MCP for Unity → Configure All Detected Clients**.

## Экран боя
- `BattleView` — порядок анимаций, `BattleView.Layout` — раскладка, `BoardView` — живые руны по `Tile.id`, `Vfx` — частицы, лучи, цифры, `Ui` — фигуры, нарисованные кодом.
- Картинки: `Assets/Resources/Art` (руны, спецруны, помехи, портреты, иконки, фоны). Замени PNG с тем же именем, и игра возьмёт новый арт; импорт настроит `Assets/Editor/ArtImport.cs`.

## Сборка для браузера
Меню Keepers → Build Web, результат в `unity/Builds/Web`; скопируй его в `play/` в корне репозитория. GitHub Pages раздаёт эту папку: https://andrey-yatsenko.github.io/path-of-the-keepers/play/
- Шрифт лежит в `Resources/Fonts`: в браузере нет системных шрифтов, без него пропадёт кириллица.
- `WebGLTemplates/Keepers` прячет JSPI, иначе в Chrome касания дают ошибку.

## Что дальше
Финальный арт вместо векторного, карта пути, экономика и навыки героев.
