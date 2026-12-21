# UI kit (Andrey's art, cut automatically)

Source sheets: project files art/kit-v1, art/kit-v2. Cut by transparency; low resolution (sheets are 1344x756), will be replaced by 2K versions later with the same names.

- Runes/: rune_leaf, rune_stone, rune_flame, rune_water, rune_star (gem order = colors 0..4), rune_dim, rune_select_ring
- Specials/: arrow_row, arrow_col, seal (Печать, bomb), falcon, star (Звёздный Свет) — overlays drawn over a rune; star is a standalone gem
- Obj/: ice1, ice2, shadow, shadow_fading, web, web_torn, rock1, rock2, pot, pot_cracked, pot_broken, heart, heart_crack1..3 (root heart by remaining HP), roots (frame over a cell), mine (barrel), bone, fly, fly_alt
- Currency/: copper, copper_pile, gold, gold_stack, gold_bag_small, gold_bag, chest_small, chest_mid, chest_big (gold packs 50/120/300/700 and bigger), life, life_empty, life_cracked, ribbon_red
- Icons/: boosters torch, banner, elixir, hammer, wind_staff, breath, moves5; white silhouettes w_* (arrow, shield, staff, heart, dagger, sword, bolt, spark, sun, hourglass, ice, plus, sound_on, sound_off, map, trophy, gear, bulb, home, scroll, lock, check)
- Skills/: <hero>_<1..3> and <hero>_<n>_own (bought, glowing); heroes jeff, nick, sem, jessica, charles. nick_2/3 have no _own version: use the plain one with a glow. locked_green, locked_grey for locked.
- Badges/badge_NNN: boons, shelter upgrades, achievements, reward badges (std / locked / own triplets). See project file art/kit-v2/badges-index.png (numbers = file numbers).
- ../Heroes/: jeff, nick, sem, jessica, charles (square paintings with background, crop into a circle)
- ../Portraits2/: scarecrow, boar, crow, rat, shaman and *_rage (phase 2 / boss enraged). Other enemies keep old portraits.
- ../Bg/: title_village, title_night, map_forest (+ map_forest_nodes.json), chapter1_art, chapter2_art, chapter3_art
- Top level files (node_*, btn_*, panel_*, bar_*, ...) from kit-v1.

Pieces the game does not show yet live in unity/Art-unused (same paths), outside Assets, to keep the download small. After adding or replacing PNGs run: python3 unity/Tools~/pad4.py <folder>
Names are mapped in Scripts/Game/Art.cs (KitName, Badges).
