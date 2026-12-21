/* Таблицы баланса. В Unity каждая таблица станет набором ScriptableObject. */
(function (root) {
  const DATA = {
    colors: [
      {id: 'leaf', name: 'Лист', color: '#4f9a46', glyph: 'M5 19C5 10 11 5 19 5c0 8-5 14-14 14zM5 19l9-9'},
      {id: 'stone', name: 'Камень', color: '#7d838d', glyph: 'M3 19l6-11 4 6 3-4 5 9z'},
      {id: 'flame', name: 'Пламя', color: '#d9502e', glyph: 'M12 3c1 4 6 6 6 11a6 6 0 0 1-12 0c0-3 2-4 3-6 1 2 2 3 3 3 0-3-1-5 0-8z'},
      {id: 'water', name: 'Вода', color: '#2f7fc9', glyph: 'M3 10c3-3 6 3 9 0s6-3 9 0M3 15c3-3 6 3 9 0s6-3 9 0'},
      {id: 'star', name: 'Звезда', color: '#d6a52c', glyph: 'M12 3l2.6 6 6.4.6-4.8 4.3 1.4 6.3L12 17l-5.6 3.2 1.4-6.3L3 9.6 9.4 9z'}
    ],

    heroes: [
      {id: 'ranger', art: 'jeff', name: 'Джеф', role: 'йорк-следопыт', color: 0, need: 10, desc: 'три стрелы: 18 урона врагу, и каждая сносит помеху на доске (котёл, лёд, паутину, Тень)', short: '18 + помехи', icon: 'M7 3c7 3 7 15 0 18M7 3v18M3 12h17M17 9l3 3-3 3'},
      {id: 'guard', art: 'nick', name: 'Ник', role: 'овчарка-страж', color: 1, need: 10, desc: 'щит от 2 ударов врага, на каждый удар Ник бьёт в ответ на 20', short: 'щит + ответ', icon: 'M12 3l7 3v6c0 5-3 8-7 9-4-1-7-4-7-9V6z'},
      {id: 'wizard', art: 'sem', name: 'Сем', role: 'кот-волшебник', color: 2, need: 12, desc: 'чары: 3 руны цвета слабости врага становятся спецрунами (2 Стрелы и Печать)', short: '3 спецруны', icon: 'M4 20h16M7 20l5-17 5 17M10 12h4'},
      {id: 'healer', art: 'jessica', name: 'Джессика', role: 'йорк-целительница', color: 3, need: 10, desc: 'лечит 30 и выжигает 4 клетки Тени', short: '+30 жизни', icon: 'M12 20s-7-4.5-7-10a4 4 0 0 1 7-2.5A4 4 0 0 1 19 10c0 5.5-7 10-7 10z'},
      {id: 'thief', art: 'charles', name: 'Чарльз', role: 'кот-плут', color: 4, need: 10, desc: 'крадёт 2 хода у врага и даёт свободный обмен любых двух рун', short: '+2 хода', icon: 'M15 3l4 4-9 9-3 1 1-3zM6 17l-3 3M8 13l3 3'}
    ],

    // Один Поход = 4 боя подряд.
    // ice: вмёрзших рун на старте, iceLayers: слоёв льда у каждой, freeze: сколько рун враг замораживает каждым ударом.
    levels: [
      {name: 'Крысиный атаман', art: 'rat', ice: 3, iceLayers: 1, freeze: 0, weak: 0, resist: 1, hp: 300, moves: 15, every: 3, dmg: 12, shadow: 1, eye: '#d9502e', body: '#24382c', embers: 15},
      {name: 'Стая серых волков', art: 'wolf', ice: 5, iceLayers: 1, freeze: 1, weak: 2, resist: 3, hp: 480, moves: 17, every: 3, dmg: 15, shadow: 2, eye: '#e2b23a', body: '#3a3f46', embers: 20},
      {name: 'Барсук-тролль', art: 'badger', ice: 6, iceLayers: 2, freeze: 1, weak: 3, resist: 1, hp: 525, moves: 19, every: 4, dmg: 24, shadow: 3, eye: '#7fd0ff', body: '#4a4a44', embers: 25},
      {name: 'Крысиный Король', art: 'ratking', ice: 4, iceLayers: 2, freeze: 1, weak: 4, resist: 2, hp: 700, moves: 21, every: 3, dmg: 18, shadow: 5, eye: '#b07ae0', body: '#1e1630', embers: 45, boss: true}
    ],

    // Глава 1 кампании: каждый уровень вводит одну механику (Костер: новый паттерн, потом сочетание, потом поворот).
    // specials: какие спецруны можно создать ('row' = Стрела). preset: спецруны на доске в начале.
    // heroes / relic / boosters: показывать ли эти системы. spread: растёт ли Тень. phase2: поворот босса.
    chapter1: [
      {name: 'Соломенное чучело', target: 98, art: 'scarecrow', hp: 40, moves: 12, every: 99, dmg: 0, shadow: 0, spread: false, eye: '#c9a86a', body: '#6b5a33', embers: 3,
        specials: [], heroes: false, relic: false, boosters: false,
        teach: {title: 'Три в ряд', text: 'Меняйте местами соседние руны, чтобы собрать три одинаковые в ряд или столбец. Каждая собранная руна бьёт врага.'}},
      {name: 'Лесной кабан', target: 97, art: 'boar', hp: 90, moves: 14, every: 4, dmg: 8, shadow: 0, spread: false, eye: '#d9502e', body: '#4a3526', embers: 3,
        specials: ['row'], preset: ['row'], heroes: false, relic: false, boosters: false,
        teach: {sp: 'row', title: 'Стрела', text: 'Четыре в ряд дают Стрелу. Соберите её в ряд с рунами того же цвета, и она очистит линию по своим стрелкам: ↔ весь ряд, ↕ весь столбец. Одна Стрела уже ждёт на доске.'}},
      {name: 'Ворон-разведчик', target: 96, art: 'crow', hp: 135, moves: 14, every: 4, dmg: 11, shadow: 0, spread: false, eye: '#e2b23a', body: '#1c1c24', embers: 4,
        specials: ['row'], heroes: true, relic: false, boosters: false,
        teach: {heroes: true, title: 'Герои', text: 'Каждая руна заряжает своего героя: зелёный Лист — Джефа (йорк-следопыт), серый Камень — Ника (овчарка-страж), красное Пламя — Сема (кот-волшебник), синяя Вода — Джессику (йорк-целительница), жёлтая Звезда — Чарльза (кот-плут). Наведите на героя, и на доске подсветятся его руны. Когда кольцо заполнится, нажмите на героя: умение не тратит ход.'}},
      {name: 'Крыса-разбойник', target: 95, art: 'rat', hp: 190, moves: 15, every: 3, dmg: 14, shadow: 0, spread: false, eye: '#d9502e', body: '#2c3a2a', embers: 4,
        specials: ['row', 'falcon'], preset: ['falcon'], heroes: true, relic: false, boosters: false,
        teach: {sp: 'falcon', title: 'Сокол', text: 'Квадрат 2×2 даёт Сокола. Соберите его в ряд: он ударит крестом вокруг себя и улетит к самой важной цели — льду, Тени или руне слабого цвета врага. Две спецруны рядом можно просто поменять местами: выйдет комбо.'}},
      {name: 'Крысиный атаман', target: 94, art: 'rat', hp: 225, moves: 15, every: 3, dmg: 14, shadow: 0, spread: false, weak: 0, resist: 1, eye: '#d9502e', body: '#24382c', embers: 5,
        map: ['#.....#', '.......', '.......', '.......', '.......', '.......', '.......', '#.....#'],
        specials: ['row', 'falcon'], heroes: true, relic: false, boosters: false,
        teach: {title: 'Слабость врага', text: 'У каждого врага есть слабость. Руны этого цвета бьют вдвое сильнее, а герой того же цвета бьёт по слабости. Смотрите строку под именем врага.'}},
      {name: 'Болотная крыса-шаманка', target: 93, art: 'shaman', hp: 240, moves: 16, every: 3, dmg: 20, shadow: 0, spread: false, weak: 3, resist: 2, eye: '#8fd16a', body: '#2f3b26', embers: 5,
        specials: ['row', 'falcon', 'bomb'], preset: ['bomb'], heroes: true, relic: false, boosters: false,
        teach: {sp: 'bomb', title: 'Печать', text: 'Руны буквой L или T дают Печать. Соберите её в ряд, и она взорвётся 3×3.'}},
      {name: 'Нетопырь у старого колодца', target: 90, art: 'bat', hp: 9999, moves: 15, every: 3, dmg: 20, shadow: 1, spread: true, weak: 4, resist: 0, shadowOnStrike: 1, goal: 'shadow', eye: '#b07ae0', body: '#1e1630', embers: 5,
        map: ['.......', 'ss...ss', '.......', '...#...', '..###..', '...#...', 'ss...ss', '.......'],
        specials: ['row', 'falcon', 'bomb'], heroes: true, relic: false, boosters: false,
        teach: {title: 'Выжечь Тень', text: 'Новая цель: врага бить не нужно. Уберите с доски всю Тень, пока не кончились ходы. Совпадение рядом выжигает её, а если Тень не трогать, она расползается.'}},
      {name: 'Морозный дух', target: 93, art: 'frost', hp: 9999, moves: 16, every: 3, dmg: 22, shadow: 0, spread: false, weak: 2, resist: 3, ice: 0, iceLayers: 1, freeze: 1, goal: 'ice', eye: '#7fd0ff', body: '#2a3a4a', embers: 6,
        map: ['##...##', '#.....#', '.......', '.......', 'i.i.i.i', 'iiiiiii', '#.i.i.#', '##...##'],
        specials: ['row', 'falcon', 'bomb'], heroes: true, relic: false, boosters: false,
        teach: {ice: true, title: 'Разбить лёд', text: 'Новая цель: расколите весь лёд, пока не кончились ходы. Вмёрзшую руну нельзя двигать. Совпадение рядом или с её участием откалывает слой.'}},
      {name: 'Каменный барсук-тролль', target: 90, art: 'badger', hp: 225, moves: 18, every: 4, dmg: 34, shadow: 0, spread: false, weak: 3, resist: 1, ice: 3, iceLayers: 1, eye: '#e2b23a', body: '#4a4a44', embers: 6,
        map: ['.......', '.......', '#.....#', '##...##', '##...##', '#.....#', '.......', '.......'],
        specials: ['row', 'falcon', 'bomb', 'star'], preset: ['star'], heroes: true, relic: false, boosters: false,
        teach: {sp: 'star', title: 'Звёздный Свет', text: 'Пять в ряд дают Звёздный Свет. Поменяйте его с любой руной, и он уберёт все руны её цвета. Один уже на доске.'}},
      {name: 'Крысиный некромант', target: 88, art: 'necro', hp: 365, moves: 18, every: 3, dmg: 29, shadow: 3, spread: true, weak: 4, resist: 2, eye: '#b07ae0', body: '#1e1630', embers: 7,
        heroes: true, relic: true, relicStart: 100, boosters: false,
        teach: {relic: true, title: 'Реликвия', text: 'Реликвия заряжена. Нажмите «Пробудить»: 45 урона и вся Тень выжжена. Пробудить её можно один раз за бой, так что выберите момент. Цена: +1 Шёпот Тени, и следующие бои станут мрачнее.'}},
      {name: 'Стая серых волков', target: 75, art: 'wolf', hp: 240, moves: 19, every: 3, dmg: 32, shadow: 2, spread: true, weak: 2, resist: 3, ice: 4, iceLayers: 1, freeze: 1, eye: '#e2b23a', body: '#3a3f46', embers: 8,
        map: ['..#.#..', '.......', '.......', '.......', '#.....#', '.......', '.......', '..#.#..'],
        heroes: true, relic: true, boosters: true,
        teach: {title: 'Всё вместе', text: 'Волки замораживают руну каждым ударом. Появились бустеры: Молот, Факел и другие. Ими можно помочь себе, но пройти бой можно и без них.'}},
      {name: 'Вожак стаи', target: 62, art: 'wolfboss', hp: 635, moves: 22, every: 3, dmg: 34, shadow: 2, spread: true, weak: 2, resist: 3, ice: 4, iceLayers: 2, freeze: 1, big: {kind: 'ice'}, eye: '#ff6a3a', body: '#2a2e35', embers: 15, boss: true,
        heroes: true, relic: true, boosters: true,
        phase2: {at: 0.66, weak: 4, resist: 2, freeze: 2, msg: 'Вожак в ярости! <em>Слабость сменилась: теперь бейте Звездой.</em> Удары замораживают 2 руны.'},
        teach: {title: 'Босс главы', text: 'Когда Вожак замахнётся, он отметит ряд или столбец: заденьте его спецруной, и босс будет оглушён, урон ×2. На двух третях жизней Вожак меняет слабость. Следите за строкой под его именем и вовремя переключайтесь на другой цвет.'}}
    ],

    // Глава 2 «Крысиные топи»: новые предметы на доске. rocks — валуны (rockHp слоёв), mines — мины (mineT ходов до взрыва,
    // mineDmg урона, mineOnStrike — новая мина при ударе врага), pots — котлы (potHp слоёв, potHeal лечения врага за ход),
    // armor — после удара враг N ходов в броне (урон только от слабости), goal: 'flies' — спасти flies светлячков (fliesAt на доске), 'ice' — расколоть весь лёд, 'shadow' — выжечь всю Тень,
    // bones — враг поднимает кости при ударе (bonesStart в начале).
    chapter2: [
      {name: 'Болотная крыса', target: 80, art: 'rat', hp: 335, moves: 18, every: 3, dmg: 25, shadow: 0, spread: false, weak: 3, resist: 2, rocks: 0, rockHp: 2, eye: '#8fd16a', body: '#2f3b26', embers: 6,
        map: ['.......', '.......', '.......', 'r.r.r.r', '.......', '.......', '##...##', '##...##'],
        heroes: true, relic: true, boosters: true,
        teach: {obj: {rock: 2}, title: 'Валун', text: 'Валун нельзя сдвинуть, и руны не падают сквозь него. Каждое совпадение рядом или удар спецруны откалывает кусок. Разбейте его, чтобы открыть столбец.'}},
      {name: 'Крыса-разбойник', target: 74, art: 'rat', hp: 9999, moves: 26, every: 3, dmg: 20, shadow: 0, spread: false, weak: 0, resist: 1, rocks: 0, rockHp: 2, ice: 0, iceLayers: 1, freeze: 1, goal: 'ice', eye: '#d9502e', body: '#2c3a2a', embers: 6,
        map: ['...#...', '...#...', '...#...', '.......', '.......', 'III.III', 'i.i#i.i', 'III#III'],
        heroes: true, relic: false, boosters: true,
        teach: {title: 'Две половины', text: 'Доска разделена, а внизу двойной лёд. Разбейте его весь: руны проходят между половинами только в середине.'}},
      {name: 'Крыса-сапёр', target: 80, art: 'rat', hp: 395, moves: 18, every: 3, dmg: 21, shadow: 0, spread: false, weak: 4, resist: 0, mines: 2, mineT: 5, mineDmg: 12, mineOnStrike: 1, eye: '#ffb347', body: '#3b3326', embers: 7,
        heroes: true, relic: true, boosters: true,
        teach: {obj: {mine: 3}, title: 'Крысиная мина', text: 'Руна с миной тикает: число — сколько ходов до взрыва. Взрыв бьёт отряд. Соберите руну с миной в ряд, и мина обезврежена. Сапёр подкладывает новую каждым ударом.'}},
      {name: 'Старший сапёр', target: 70, art: 'rat', hp: 445, moves: 19, every: 3, dmg: 21, shadow: 2, spread: true, weak: 1, resist: 3, mines: 2, mineT: 4, mineDmg: 12, mineOnStrike: 1, eye: '#ffb347', body: '#3b3326', embers: 7,
        map: ['##...##', '.......', '.......', '.......', '.......', '.......', '.......', '##...##'],
        heroes: true, relic: true, boosters: true,
        teach: {title: 'Мина под Тенью', text: 'Тень может накрыть руну с миной, и её уже не сдвинуть. Выжигайте Тень рядом с минами в первую очередь.'}},
      {name: 'Болотная крыса-шаманка', target: 60, art: 'shaman', hp: 505, moves: 19, every: 3, dmg: 25, shadow: 0, spread: false, weak: 3, resist: 2, pots: 1, potHp: 3, potHeal: 8, eye: '#8fd16a', body: '#2f3b26', embers: 7,
        heroes: true, relic: true, boosters: true,
        teach: {obj: {pot: 3}, title: 'Котёл шаманки', text: 'Пока котёл цел, он каждый ход лечит врага. Три удара рядом или спецруна разобьют его. Решите, что важнее: котёл или удар по врагу.'}},
      {name: 'Нетопыри у старой мельницы', target: 82, art: 'bat', hp: 9999, moves: 11, every: 3, dmg: 25, shadow: 0, spread: true, weak: 4, resist: 0, preset: ['row', 'bomb'], shadowOnStrike: 1, goal: 'shadow', eye: '#b07ae0', body: '#1e1630', embers: 7,
        map: ['s.s.s.s', '.......', '#..s..#', '.......', 's.s#s.s', '.......', '#..s..#', 's.s.s.s'],
        heroes: true, relic: false, boosters: true,
        teach: {title: 'Передышка', text: 'Ничего нового: две спецруны уже на доске. Хороший бой, чтобы набрать три звезды.'}},
      {name: 'Болотные огоньки', target: 72, art: 'bat', hp: 9999, moves: 26, every: 4, dmg: 21, shadow: 0, spread: false, goal: 'flies', flies: 3, fliesAt: 2, eye: '#fff27a', body: '#1e2a1e', embers: 8,
        heroes: true, relic: false, boosters: true,
        teach: {obj: {fly: true}, title: 'Светлячки', text: 'Новая цель: врага бить не нужно. Опустите светлячков в нижний ряд, собирая руны под ними. Светлячок садится и на валун. Нетопыри мешают и бьют отряд.'}},
      {name: 'Каменный барсук-тролль', target: 66, art: 'badger', hp: 235, moves: 20, every: 4, dmg: 34, shadow: 0, spread: false, weak: 3, resist: 1, armor: 2, eye: '#e2b23a', body: '#4a4a44', embers: 8,
        map: ['.......', '.......', '..#.#..', '.......', '.......', '..#.#..', '.......', '.......'],
        heroes: true, relic: true, boosters: true,
        teach: {title: 'Броня', text: 'После каждого удара тролль на 2 хода закрывается бронёй: урон проходит только от рун его слабости и героя этого цвета. Копите нужный цвет к этому моменту.'}},
      {name: 'Шаманка с охраной', target: 58, art: 'shaman', hp: 550, moves: 20, every: 3, dmg: 25, shadow: 0, spread: false, weak: 0, resist: 4, pots: 2, potHp: 3, potHeal: 6, armor: 1, eye: '#8fd16a', body: '#2f3b26', embers: 8,
        heroes: true, relic: true, boosters: true},
      {name: 'Огоньки в топи', target: 80, art: 'bat', hp: 9999, moves: 26, every: 4, dmg: 25, shadow: 0, spread: false, goal: 'flies', flies: 4, fliesAt: 3, rocks: 4, rockHp: 2, eye: '#fff27a', body: '#1e2a1e', embers: 9,
        heroes: true, relic: false, boosters: true},
      {name: 'Крысиный вожак-сапёр', target: 68, art: 'ratking', hp: 240, moves: 21, every: 3, dmg: 27, shadow: 2, spread: true, weak: 2, resist: 3, rocks: 2, rockHp: 2, ice: 2, iceLayers: 1, mines: 1, mineT: 6, mineDmg: 12, mineOnStrike: 1, eye: '#ff6a3a', body: '#3a2c26', embers: 10,
        map: ['#.....#', '.......', '.......', '...#...', '...#...', '.......', '.......', '#.....#'],
        heroes: true, relic: true, boosters: true,
        teach: {title: 'Экзамен', text: 'Всё, что вы видели в топях, в одном бою. Мины, валуны, лёд и Тень.'}},
      {name: 'Крысиный некромант', target: 58, art: 'necro', hp: 850, moves: 23, every: 3, dmg: 29, shadow: 2, spread: true, weak: 4, resist: 2, bonesStart: 4, bones: 2, big: {kind: 'bone'}, eye: '#b07ae0', body: '#1e1630', embers: 20, boss: true,
        heroes: true, relic: true, boosters: true,
        phase2: {at: 0.66, weak: 1, resist: 4, armor: 2, mineOnStrike: 1, mineT: 5, mineDmg: 12, msg: 'Некромант призывает сапёров! <em>Слабость сменилась на Камень</em>, после ударов он в броне, на доске мины.'},
        teach: {obj: {bone: 1}, title: 'Некромант', text: 'Некромант превращает руны в кости. Кости не собираются, но падают вместе с рунами и рассыпаются от совпадения рядом. На двух третях жизней он меняет слабость и зовёт сапёров. Отмеченную линию заденьте спецруной: удар сорвётся, а он будет оглушён.'}}
    ],
    // Глава 3 «Чаща Паучихи»: webs — паутина на клетках (webOnStrike — новая при ударе), hearts — Сердце древня
    // (heartHp слоёв), rootsStart — корней в начале, rootEvery — раз в сколько ходов корни растут.
    chapter3: [
      {name: 'Паучонок', target: 78, art: 'spider', hp: 520, moves: 19, every: 3, dmg: 25, shadow: 0, spread: false, weak: 2, resist: 3, webs: 6, eye: '#e03a3a', body: '#2a1a34', embers: 7,
        heroes: true, relic: true, boosters: true,
        teach: {web: true, title: 'Паутина', text: 'Паутина лежит на клетке. Руна в ней не бьёт врага, а луч Стрелы застревает в первой же паутине. Соберите руну в паутине или ударьте спецруной, и паутина порвётся.'}},
      {name: 'Паучиха-ткачиха', target: 70, art: 'spider', hp: 390, moves: 19, every: 3, dmg: 25, shadow: 0, spread: false, weak: 2, resist: 0, webs: 4, webOnStrike: 2, eye: '#e03a3a', body: '#2a1a34', embers: 7,
        map: ['#.....#', '.......', '.......', '.#...#.', '.......', '.......', '.......', '#.....#'],
        heroes: true, relic: true, boosters: true,
        teach: {title: 'Ткачиха', text: 'Каждым ударом ткачиха плетёт две новые паутины. Рвите их, пока они не закрыли линии для Стрел.'}},
      {name: 'Древень-корень', target: 60, art: 'oak', hp: 590, moves: 20, every: 4, dmg: 29, shadow: 0, spread: false, weak: 2, resist: 0, hearts: 1, heartHp: 3, rootsStart: 3, rootEvery: 2, eye: '#ffb347', body: '#4a3018', embers: 8,
        heroes: true, relic: true, boosters: true,
        teach: {obj: {heart: 3}, title: 'Корни и Сердце', text: 'От Сердца древня ползут корни: руна в корнях стоит на месте. Совпадение рядом перерубает корень. Разбейте само Сердце (три удара рядом), и все корни отомрут разом.'}},
      {name: 'Нетопыри в паутине', target: 80, art: 'bat', hp: 9999, moves: 11, every: 3, dmg: 25, shadow: 0, spread: true, weak: 4, resist: 1, webs: 0, preset: ['row'], shadowOnStrike: 1, goal: 'shadow', eye: '#b07ae0', body: '#1e1630', embers: 8,
        map: ['###.###', '##...##', '#.w.w.#', 'sss.sss', 'sss.sss', '#.w.w.#', '##.s.##', '###s###'],
        heroes: true, relic: false, boosters: true,
        teach: {title: 'Передышка', text: 'Тень и паутина вместе, но враг попроще. Стрела уже на доске: проверьте, где её остановит паутина.'}},
      {name: 'Старый древень', target: 66, art: 'oak', hp: 425, moves: 21, every: 4, dmg: 29, shadow: 0, spread: false, weak: 2, resist: 3, hearts: 1, heartHp: 3, rootsStart: 4, rootEvery: 2, rocks: 3, rockHp: 2, eye: '#ffb347', body: '#4a3018', embers: 8,
        map: ['.......', '.......', '.......', '##...##', '##...##', '.......', '.......', '.......'],
        heroes: true, relic: true, boosters: true},
      {name: 'Светлячки в паутине', target: 56, art: 'spider', hp: 9999, moves: 19, every: 4, dmg: 21, shadow: 0, spread: false, goal: 'flies', flies: 4, fliesAt: 3, webs: 6, webOnStrike: 1, eye: '#fff27a', body: '#2a1a34', embers: 9,
        heroes: true, relic: false, boosters: true},
      {name: 'Ткачиха и древень', target: 78, art: 'spider', hp: 225, moves: 21, every: 3, dmg: 27, shadow: 0, spread: false, weak: 2, resist: 3, webs: 4, webOnStrike: 1, hearts: 1, heartHp: 3, rootsStart: 3, rootEvery: 3, eye: '#e03a3a', body: '#2a1a34', embers: 10,
        map: ['.......', '.......', '.......', '...#...', '..###..', '...#...', '.......', '.......'],
        heroes: true, relic: true, boosters: true,
        teach: {title: 'Экзамен', text: 'Паутина и корни в одном бою. Что важнее: Сердце древня или чистые линии для Стрел?'}},
      {name: 'Королева пауков', target: 54, art: 'spider', hp: 680, moves: 23, every: 3, dmg: 29, shadow: 2, spread: true, weak: 2, resist: 3, webs: 4, webOnStrike: 2, hearts: 1, heartHp: 4, rootsStart: 2, rootEvery: 3, big: {kind: 'web'}, eye: '#ff3a3a', body: '#1a0e24', embers: 20, boss: true,
        heroes: true, relic: true, boosters: true,
        phase2: {at: 0.66, weak: 3, resist: 2, armor: 2, msg: 'Королева сбрасывает панцирь! <em>Слабость сменилась на Воду</em>, после ударов она в броне.'},
        teach: {title: 'Королева пауков', text: 'Королева плетёт по две паутины за удар и держит при себе Сердце древня. На двух третях жизней она меняет слабость и прячется в броню.'}}
    ],
    chapters: [
      {id: 'chapter1', title: 'Глава 1: Лес волков', bossStars: 27, allStarsEmbers: 40},
      {id: 'chapter2', title: 'Глава 2: Крысиные топи', bossStars: 24, allStarsEmbers: 50},
      {id: 'chapter3', title: 'Глава 3: Чаща Паучихи', bossStars: 15, allStarsEmbers: 50}
    ],

    // Достижения. kind: embers — медь, unlock — открывает режим или контент, trophy — знак на профиле (не продаётся).
    // stat: счётчик в META.stats, need: сколько нужно. Или check: особое условие (см. ui.js).
    // Навыки героев: покупаются за Медные монеты (мягкая валюта), по порядку, действуют во всех режимах.
    skillCost: [60, 120, 200],
    heroSkills: [
      [{name: 'Колчан', desc: '+1 стрела (4 стрелы)'}, {name: 'Острые наконечники', desc: 'каждая стрела бьёт на 8 вместо 6'}, {name: 'Залп', desc: 'ещё +1 стрела (5 стрел)'}],
      [{name: 'Тяжёлый ответ', desc: 'контрудар 30 вместо 20'}, {name: 'Крепкий щит', desc: 'щит держит 3 удара вместо 2'}, {name: 'Стена', desc: '+20 к здоровью отряда'}],
      [{name: 'Сильные чары', desc: '4 спецруны вместо 3'}, {name: 'Великие чары', desc: '5 спецрун'}, {name: 'Предвидение', desc: 'Сем начинает бой с половиной заряда'}],
      [{name: 'Тёплые лапы', desc: 'лечит 40 вместо 30'}, {name: 'Привал у костра', desc: 'на привале между уровнями +10 к лечению'}, {name: 'Очищение', desc: 'выжигает всю Тень на доске'}],
      [{name: 'Ловкие лапы', desc: 'крадёт 3 хода вместо 2'}, {name: 'Карманник', desc: 'Медь за финал боя ×1,5'}, {name: 'Щедрость', desc: 'и дарит вам +1 ход'}],
    ],

    // Экономика. Медные монеты — мягкая валюта (зарабатываются игрой). Золото — жёсткая (достижения и деньги).
    economy: {
      startGems: 20,
      // Золото: только жизни и продолжение боя. boosterCu — цена бустера в меди.
      price: {lives: 12, life: 3, moves: 9, breath: 9, boosterCu: 15},
      // Пакеты за реальные деньги (в прототипе выдаются бесплатно).
      packs: [{gems: 50, usd: '1,99 $'}, {gems: 120, usd: '3,99 $', tag: '+20%'}, {gems: 300, usd: '8,99 $', tag: '+35%'}, {gems: 700, usd: '17,99 $', tag: 'выгоднее всего'}],
      // Обмен золота на медь (в одну сторону).
      exchange: [{gems: 10, embers: 100}, {gems: 50, embers: 600}],
    },

    achievements: [
      {id: 'first', name: 'Первые шаги', desc: 'Пройти первый уровень главы', stat: 'ch1won', need: 1, gems: 5, reward: {kind: 'embers', n: 5, text: '+5 меди'}},
      {id: 'arrows', name: 'Меткий глаз', desc: 'Запустить 15 Стрел', stat: 'row', need: 15, gems: 5, reward: {kind: 'embers', n: 10, text: '+10 меди'}},
      {id: 'falcons', name: 'Сокольничий', desc: 'Запустить 10 Соколов', stat: 'falcon', need: 10, gems: 5, reward: {kind: 'embers', n: 10, text: '+10 меди'}},
      {id: 'ice', name: 'Ледокол', desc: 'Разбить 30 льдин до конца', stat: 'ice', need: 30, gems: 10, reward: {kind: 'embers', n: 15, text: '+15 меди'}},
      {id: 'weak', name: 'Слабое место', desc: 'Нанести 500 урона по слабостям врагов', stat: 'weak', need: 500, gems: 10, reward: {kind: 'embers', n: 20, text: '+20 меди'}},
      {id: 'team', name: 'Весь отряд', desc: 'Применить умения всех пяти героев в одном бою', stat: 'team', need: 1, gems: 10, reward: {kind: 'embers', n: 15, text: '+15 меди'}},
      {id: 'ch1', name: 'Глава 1 пройдена', desc: 'Победить Вожака стаи', stat: 'ch1boss', need: 1, gems: 15, reward: {kind: 'unlock', id: 'run', text: 'Открывает режим «Поход»'}},
      {id: 'ch2', name: 'Глава 2 пройдена', desc: 'Победить Крысиного некроманта', stat: 'ch2boss', need: 1, gems: 20, reward: {kind: 'embers', n: 30, text: '30 медных монет'}},
      {id: 'ch3', name: 'Глава 3 пройдена', desc: 'Победить Королеву пауков', stat: 'ch3boss', need: 1, gems: 20, reward: {kind: 'embers', n: 30, text: '30 медных монет'}},
      {id: 'stars', name: 'Знаток тропы', desc: 'Собрать все 36 звёзд Главы 1', stat: 'ch1stars', need: 36, gems: 25, reward: {kind: 'trophy', text: 'Трофей «Знаток тропы» + 40 меди'}},
      {id: 'pure', name: 'Чистые руки', desc: 'Победить Вожака стаи, ни разу не пробудив Реликвию', stat: 'pureBoss', need: 1, gems: 15, reward: {kind: 'trophy', text: 'Трофей «Чистые руки»'}},
      {id: 'run', name: 'Первый Поход', desc: 'Пройти Поход из четырёх боёв', stat: 'runsWon', need: 1, gems: 15, reward: {kind: 'trophy', text: 'Трофей «Первый Поход»'}},
      {id: 'shadow', name: 'Тронутый Тенью', desc: 'Пройти Поход с Шёпотом Тени 8 и выше', stat: 'darkRun', need: 1, gems: 60, reward: {kind: 'trophy', text: 'Трофей «Тронутые Тенью»'}}
    ],

    boons: [
      {id: 'forge', name: 'Пламя Кузни', desc: 'руны Пламени бьют в полтора раза сильнее'},
      {id: 'eye', name: 'Острый глаз', desc: 'каскад из 3+ шагов создаёт Стрелу на доске'},
      {id: 'shoulder', name: 'Плечом к плечу', desc: 'щит Ника заряжает Чарльза наполовину'},
      {id: 'blood', name: 'Кровь земли', desc: 'каждая выжженная клетка Тени лечит отряд на 3'},
      {id: 'hands', name: 'Лёгкая рука', desc: '+3 хода на каждом уровне'},
      {id: 'songs', name: 'Песни у костра', desc: 'герои начинают каждый бой с 40% заряда'},
      {id: 'bond', name: 'Узы Реликвии', desc: 'Реликвия копит силу в полтора раза быстрее'},
      {id: 'aim', name: 'Меткость', desc: 'Джеф выпускает 5 стрел вместо 3'},
      {id: 'skin', name: 'Каменная кожа', desc: 'удары врагов слабее на четверть'},
      {id: 'dust', name: 'Звёздная пыль', desc: 'каждый бой начинается со Звёздным Светом на доске'}
    ],

    upgrades: [
      {id: 'hp', name: 'Закалка', desc: '+10 к здоровью отряда', max: 3},
      {id: 'train', name: 'Выучка', desc: 'герои заряжаются на 10% быстрее', max: 3},
      {id: 'moves', name: 'Знание тропы', desc: '+1 ход на каждом уровне', max: 3},
      {id: 'pack', name: 'Запасливость', desc: '+1 Факел в начале Похода', max: 2},
      {id: 'lib', name: 'Библиотека', desc: 'выбор Дара из 4 вариантов, а не из 3', max: 1}
    ],
    upgradeCost: [20, 45, 80],

    boosters: [
      {id: 'torch', name: 'Факел', pre: true, desc: '2 спецруны на доске'},
      {id: 'banner', name: 'Знамя', pre: true, desc: 'самый слабый герой полностью заряжен'},
      {id: 'elixir', name: 'Эликсир', pre: true, desc: '+5 ходов'},
      {id: 'hammer', name: 'Молот', pre: false, desc: 'разбить одну руну или клетку Тени'},
      {id: 'staff', name: 'Посох ветра', pre: false, desc: 'перемешать доску без траты хода'},
      {id: 'breath', name: 'Второе дыхание', pre: false, desc: 'при поражении: +5 ходов и лечение'}
    ],
    startBoosters: {torch: 1, banner: 1, elixir: 1, hammer: 2, staff: 1, breath: 0},

    // Реплики в бою (сюжет через игру): враг по ключу портрета art — start (начало), half (половина жизней), hit (удар), die;
    // герои — по событиям. Пузырь висит пару секунд, текст дублируется в журнал.
    barks: {
      foe: {
        scarecrow: {start: ['…'], die: ['*шурх*']},
        boar: {start: ['Хрю! Моя поляна!'], half: ['Хр-р… больно!'], die: ['Хрю-у…']},
        crow: {start: ['Кар! Хозяин узнает о вас!'], half: ['Перья! Мои перья!'], hit: ['Кар-р!'], die: ['Ка-а…']},
        rat: {start: ['Кошельки на землю, хвостатые!', 'Пи! Это наша тропа!', 'Окружай их, братва!'], half: ['Пи-и! Отходим… нет, стоим!'], hit: ['Получи!', 'Пи-пи-пи!'], die: ['Пи-и-и…']},
        ratking: {start: ['Король крыс не отступает!'], half: ['Стража! Ко мне!'], hit: ['На колени!'], die: ['Корона… моя корона…']},
        shaman: {start: ['Котёл кипит, кости шепчут…'], half: ['Духи болот, ко мне!'], hit: ['Хи-хи-хи!'], die: ['Котёл… остывает…']},
        necro: {start: ['Мёртвые помнят ваши имена.'], half: ['Встаньте, кости! Сапёры, вперёд!'], hit: ['Тлен и прах!'], die: ['Я… вернусь…']},
        badger: {start: ['Р-р-р. Мой мост.'], half: ['Броня крепка!'], hit: ['Р-РАХ!'], die: ['Уф…']},
        bat: {start: ['Тс-с-с… свет гасите!'], half: ['Шш-ш!'], hit: ['Тс-с!'], die: ['Пш-ш…']},
        wolf: {start: ['У-у-у! Стая, вперёд!'], half: ['Р-р… сильные псы.'], hit: ['Р-р-раф!'], die: ['Ау-у…']},
        wolfboss: {start: ['Я вожак этого леса.'], half: ['ХВАТИТ! Теперь всерьёз!'], hit: ['Р-Р-РАХ!'], die: ['Лес… ваш…']},
        spider: {start: ['Тс-с… в мою сеть, пёсики.', 'Ещё немного шёлка…'], half: ['Порвали мою сеть?!'], hit: ['Кусь!'], die: ['Нити… рвутся…']},
        oak: {start: ['Кто топчет мои корни?'], half: ['Корни глубже, чем вы думаете.'], hit: ['Скр-р-рип!'], die: ['Лес… уснёт…']},
        frost: {start: ['Холодно? Будет холоднее.'], half: ['Тает… нет!'], hit: ['Замри!'], die: ['Весна…']}
      },
      heroes: {
        combo: [[4, 'Мур-р, вот это да!'], [1, 'Неплохо. Для йорков.'], [2, 'Ах, какие искры!'], [0, 'Тяв! Держим строй!']],
        hurt: [[3, 'Держитесь, я рядом!'], [4, 'Ой. Шерсть дыбом.'], [1, 'Царапина.']],
        low: [[3, 'Отряд слабеет! Дайте мне воды!'], [1, 'Держать строй! Ещё немного!']],
        half: [[0, 'Он шатается! Добивай!'], [2, 'Ещё пара искр, и готово.']],
        win: [[0, 'Тяв! Победа!'], [4, 'Я же говорил, что справимся.'], [3, 'Все целы? Отлично.']]
      }
    },

    // Звуки: событие → файл(ы) в sfx/, громкость v (0..1), rate — высота тона, jit — случайный разброс тона.
    // Источник: Kenney RPG Audio и Interface Sounds, лицензия CC0 (см. sfx/LICENSE-kenney.txt).
    // Голос врага при ударе (по art портрета); боссы рычат громче.
    foeVoice: {wolf: 'growl', wolfboss: 'roar', boar: 'growl', badger: 'growl', rat: 'squeak', ratking: 'roar', shaman: 'squeak', necro: 'squeak', spider: 'hiss', bat: 'squeak', crow: 'squeak', oak: 'roar', frost: 'growl'},
    sfx: {
      swap: {f: 'swap', v: .35}, bad: {f: 'bad', v: .4},
      pop: {f: ['pop1', 'pop2', 'pop3', 'pop4'], v: .45, jit: .1},
      ice: {f: 'icebreak', v: .6}, icehit: {f: 'icecrack', v: .45, jit: .12},
      made: {f: 'made', v: .5},
      arrow: {f: 'arrow', v: .6, rate: 1.15}, bomb: {f: 'bomb', v: .8, rate: .7}, falcon: {f: 'falcon', v: .8, rate: 1.2}, star: {f: 'star', v: .6, rate: 1.1},
      hit: {f: 'hit', v: .5}, hitbig: {f: 'hitbig', v: .7},
      claw: {f: 'claw', v: .8, rate: .9}, block: {f: 'block', v: .45, rate: 1.3},
      hero: {f: 'hero', v: .55}, ready: {f: 'ready', v: .4}, relic: {f: 'relic2', v: .75},
      rockhit: {f: 'hit', v: .5, rate: .6}, rockbreak: {f: 'bomb', v: .7, rate: 1.1}, fly: {f: 'chime', v: .5},
      win: {f: 'win', v: .6, jit: 0}, lose: {f: 'lose', v: .5, jit: 0}, click: {f: 'click', v: .25},
      // Sonniss GDC 2026 (royalty-free): голоса врагов, магия, помехи глав 2–3, монеты.
      magic: {f: 'magic', v: .55}, freeze: {f: 'freeze', v: .45},
      growl: {f: 'growl', v: .5, jit: .08}, squeak: {f: 'squeak', v: .45, jit: .12}, hiss: {f: 'hiss', v: .45, jit: .08}, roar: {f: 'roar', v: .6, jit: .05},
      mine: {f: 'mine', v: .7}, bubble: {f: 'bubble', v: .4, jit: .1}, web: {f: 'web', v: .5, jit: .12}, root: {f: 'root', v: .55, jit: .1}, heart: {f: 'heart', v: .6},
      coin: {f: 'coin', v: .5}, coinflip: {f: 'coinflip', v: .5}, confetti: {f: 'confetti', v: .5}
    },
    rules: {
      // Жизни: проигрыш или выход из начатого боя стоит 1 жизнь; 1 жизнь восстанавливается за 30 минут.
      livesMax: 5, lifeRefillMin: 30,
      partyHp: 100,
      cascadeBonus: 0.5,        // +50% урона за каждый следующий шаг каскада
      relicPerCascade: 9,
      relicPerSpecialMade: 8,
      relicPerSpecialFired: 5,
      weakMul: 2,              // руны цвета слабости врага бьют вдвое сильнее
      resistMul: 0.5,          // руны цвета устойчивости — вдвое слабее
      weakHeroHit: 15,         // герой без атаки бьёт по слабости врага
      noviceRandom: 0.35,        // «бот-новичок»: доля ходов, где он берёт любое совпадение
      // Стихийный след спецрун (наш поворот, чтобы не быть клоном Candy Crush). null — выключить.
      spElem: {leafCharge: 2, fireMul: 1.25, waterHeal: 8, starTimer: 1},
      // Финал как Sugar Crush: каждый оставшийся ход — выстрел питомца и медь.
      finalePerMove: 0.5, finaleMax: 10, finaleShots: 12,
      // Честные «+5 ходов»: предлагаем один раз, если врагу осталось ≤10% жизней (или не хватило 1 светлячка).
      nearWinPct: 0.10, nearWinMoves: 5,
      // Скрытая помощь после N поражений подряд на уровне: Стрела на доске и герой слабости заряжен наполовину.
      helpAfter: 2, helpCharge: 0.5,
      logMax: 400,               // журнал боёв в браузере (для поиска скучных уровней)
      nickCounter: 20,           // контрудар Ника за каждый удар, который держит щит
      semSpecials: 3,            // сколько рун Сем зачаровывает в спецруны
      // Раны: каждые 20% потерянного здоровья выводят героя из строя, в этом порядке (индексы heroes). Джессика (3) лечит всегда.
      woundOrder: [2, 0, 4, 1],
      // Большой удар босса: урон ×bigDmg; оглушённый босс получает ×vulnMul: vulnBreak ходов, если замах сбит, vulnHit, если удар прошёл.
      bigDmg: 1.5, vulnMul: 2, vulnBreak: 2, vulnHit: 1, bigAt: 0.66, rageAt: 0.33,
      // Для бота «сила игрока»: средняя медь за финал боя и здоровье отряда на старте уровня.
      avgFinale: 3, avgStartHp: 90,
      campHeal: 30,              // привал между уровнями главы: +здоровье отряду
      minStartHp: 70,            // меньше этого отряд не начинает бой (корги подлатают)
      relicPerFight: 1,          // сколько раз за бой можно пробудить Реликвию (0 = без ограничения)
      falconTarget: 'single',    // Сокол (CC): крест вокруг себя + удар по цели одной клеткой; 'cross' = крест и у цели (был сильнее кривой цены: +17 п.п. у новичка)
      relicDamage: 45,           // фиксированный удар, иначе жизни врагов не влияют на баланс
      relicHealthCost: 25,      // вариант «Реликвия платит здоровьем»
      runConsolationEmbers: 10,
      starMoves: [0.12, 0.3],   // доля оставшихся ходов для ★★ и ★★★
      ch1BossStars: 27,         // звёзд на уровнях 1–11, чтобы открыть босса главы (из 33)
      ch1AllStarsEmbers: 40     // награда за все 36 звёзд главы
    },

    // Варианты механик для панели «Лаборатория». Первый вариант каждого — базовый.
    variants: [
      {id: 'size', name: 'Размер доски', options: [{v: '7x8', label: '7×8'}, {v: '8x9', label: '8×9'}, {v: '6x7', label: '6×7'}]},
      {id: 'spread', name: 'Тень растёт', options: [{v: 2, label: 'раз в 2 хода'}, {v: 1, label: 'каждый ход'}, {v: 3, label: 'раз в 3 хода'}]},
      {id: 'burn', name: 'Тень выжигается', options: [{v: 'adjacent', label: 'совпадением рядом'}, {v: 'inside', label: 'только совпадением на ней'}]},
      {id: 'relic', name: 'Цена Реликвии', options: [{v: 'whisper', label: 'Шёпот Тени'}, {v: 'health', label: '25 здоровья отряда'}]},
      {id: 'hpMul', name: 'Жизни врагов', options: [{v: 1, label: '×1'}, {v: 0.8, label: '×0,8'}, {v: 1.25, label: '×1,25'}]}
    ]
  };
  root.DATA = DATA;
  if (typeof module !== 'undefined') module.exports = DATA;
})(typeof window !== 'undefined' ? window : globalThis);
