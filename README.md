# Path of the Keepers (Тропа Хранителей)

A fantasy match-3 with roguelite runs: lead a party of five heroes along the path, charge their skills with runes, and push back the spreading Shadow.

- **Production:** Unity.
- **Prototype:** [`prototype/`](prototype/) is a browser build of the battle board, used as the lab for trying out mechanics and balance before they are ported to Unity. Open `prototype/index.html` in a browser.

## Prototype status (v13)

- **Chapter 1:** 12 tutorial levels, one new mechanic each, with a star gate for the boss. **Поход:** a run of 4 fights with Дары, Убежище and Угли памяти.
- **Specials follow Candy Crush rules:** a special fires only inside a match. Стрела clears a row or a column; its axis is set when it is created. Печать blasts 3×3, Сокол (from a 2×2) flies a 3-wide strip, Звёздный Свет clears one colour. Two specials swapped together make a combo. The "Спецруны (тест)" toggle above the board switches back to the older swipe modes for comparison.
- **Enemies:** weak and resistant rune colours, ice, and a spreading Shadow.
- **Hit feedback:** projectiles fly to the enemy portrait, which shows a slash, a damage number and an HP bar with a lagging chunk.
- **Balance:** `core.js` exports a greedy bot (`simulateLevel`, `simulateRuns`, `simulateChapter`) that runs in Node.

Screenshots are in [`docs/screens/`](docs/screens/).
