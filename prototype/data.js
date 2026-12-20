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
      {id: 'ranger', name: 'Следопыт', color: 0, need: 10, desc: 'три стрелы по врагу, 18 урона'},
      {id: 'guard', name: 'Страж', color: 1, need: 10, desc: 'щит от 2 ударов врага'},
      {id: 'wizard', name: 'Волшебник', color: 2, need: 12, desc: 'огненный шар 3×3 по доске и 8 урона'},
      {id: 'healer', name: 'Целительница', color: 3, need: 10, desc: 'лечит 30 и выжигает 4 клетки Тени'},
      {id: 'thief', name: 'Ловкач', color: 4, need: 10, desc: 'крадёт 2 хода у врага и даёт свободный обмен любых двух рун'}
    ],

    // Один Поход = 4 боя подряд.
    // ice: вмёрзших рун на старте, iceLayers: слоёв льда у каждой, freeze: сколько рун враг замораживает каждым ударом.
    levels: [
      {name: 'Разбойник с большой дороги', ice: 3, iceLayers: 1, freeze: 0, weak: 0, resist: 1, hp: 300, moves: 15, every: 3, dmg: 12, shadow: 1, eye: '#d9502e', body: '#24382c', embers: 15},
      {name: 'Стая серых волков', ice: 5, iceLayers: 1, freeze: 1, weak: 2, resist: 3, hp: 465, moves: 17, every: 3, dmg: 15, shadow: 2, eye: '#e2b23a', body: '#3a3f46', embers: 20},
      {name: 'Каменный великан', ice: 6, iceLayers: 2, freeze: 1, weak: 3, resist: 1, hp: 575, moves: 19, every: 4, dmg: 24, shadow: 3, eye: '#7fd0ff', body: '#4a4a44', embers: 25},
      {name: 'Призрак Кургана', ice: 4, iceLayers: 2, freeze: 1, weak: 4, resist: 2, hp: 690, moves: 21, every: 3, dmg: 18, shadow: 5, eye: '#b07ae0', body: '#1e1630', embers: 45, boss: true}
    ],

    boons: [
      {id: 'forge', name: 'Пламя Кузни', desc: 'руны Пламени бьют в полтора раза сильнее'},
      {id: 'eye', name: 'Острый глаз', desc: 'каскад из 3+ шагов создаёт Стрелу на доске'},
      {id: 'shoulder', name: 'Плечом к плечу', desc: 'щит Стража заряжает Ловкача наполовину'},
      {id: 'blood', name: 'Кровь земли', desc: 'каждая выжженная клетка Тени лечит отряд на 3'},
      {id: 'hands', name: 'Лёгкая рука', desc: '+3 хода на каждом уровне'},
      {id: 'songs', name: 'Песни у костра', desc: 'герои начинают каждый бой с 40% заряда'},
      {id: 'bond', name: 'Узы Реликвии', desc: 'Реликвия копит силу в полтора раза быстрее'},
      {id: 'aim', name: 'Меткость', desc: 'Следопыт выпускает 5 стрел вместо 3'},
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

    rules: {
      partyHp: 100,
      cascadeBonus: 0.5,        // +50% урона за каждый следующий шаг каскада
      relicPerCascade: 9,
      relicPerSpecialMade: 8,
      relicPerSpecialFired: 5,
      weakMul: 2,              // руны цвета слабости врага бьют вдвое сильнее
      resistMul: 0.5,          // руны цвета устойчивости — вдвое слабее
      weakHeroHit: 15,         // герой без атаки бьёт по слабости врага
      relicDamage: 45,           // фиксированный удар, иначе жизни врагов не влияют на баланс
      relicHealthCost: 25,      // вариант «Реликвия платит здоровьем»
      runConsolationEmbers: 10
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
