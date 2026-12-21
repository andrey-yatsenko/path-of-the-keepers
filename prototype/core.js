/* Логика боя и Похода без отрисовки и без DOM.
   Каждый метод синхронный и возвращает шаги для анимации.
   Структура повторяет будущие C#-классы: Rng, Battle, Run, Bot. */
(function (root) {
  const DATA = root.DATA || require('./data.js');
  const R = DATA.rules;
  const MOVABLE = sp => sp === 'row' || sp === 'col' || sp === 'bomb';
  const DIRS = [[1, 0], [-1, 0], [0, 1], [0, -1]];

  /* ---------- Rng: детерминированный генератор (mulberry32) ---------- */
  function Rng(seed) {
    let a = (seed >>> 0) || 1;
    const f = () => { a = (a + 0x6D2B79F5) | 0; let t = Math.imul(a ^ (a >>> 15), 1 | a); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };
    f.int = n => Math.floor(f() * n);
    f.pick = arr => arr[f.int(arr.length)];
    f.shuffle = arr => { const b = arr.slice(); for (let i = b.length - 1; i > 0; i--) { const j = f.int(i + 1); [b[i], b[j]] = [b[j], b[i]]; } return b; };
    return f;
  }

  const DEFAULT_CFG = {size: '7x8', spread: 2, burn: 'adjacent', relic: 'whisper', hpMul: 1, spMode: 'cc'};

  /* ---------- Run: состояние одного Похода ---------- */
  function newRun(up) {
    const boost = {...DATA.startBoosters};
    boost.torch += (up && up.pack) || 0;
    return {level: 0, whisper: 0, boons: [], boost, runEmbers: 0};
  }

  function boonChoices(run, up, rand) {
    const pool = DATA.boons.filter(b => !run.boons.includes(b.id));
    return rand.shuffle(pool).slice(0, 3 + ((up && up.lib) || 0));
  }

  /* ---------- Battle: один бой ---------- */
  class Battle {
    constructor({cfg, run, up, rand, spMode}) {
      this.cfg = {...DEFAULT_CFG, ...cfg};
      // Режим спецрун: 'swipe' (сдвиг бьёт всю линию по оси свайпа), 'dir' (только в сторону свайпа),
      // 'cc' (как в Candy Crush: направление задано при создании, срабатывает только в совпадении).
      this.spMode = spMode || this.cfg.spMode || 'cc';
      [this.W, this.H] = this.cfg.size.split('x').map(Number);
      this.run = run; this.up = up || {}; this.rand = rand || Rng(Date.now());
      this.L = (run.track ? DATA[run.track] : DATA.levels)[run.level];
      this.nextId = 1;
      const upL = id => this.up[id] || 0;
      this.maxP = R.partyHp + 10 * upL('hp') + (this.sk(1) >= 3 ? 20 : 0);
      // Здоровье отряда переходит с уровня на уровень главы (run.partyHp), иначе полное.
      this.party = run.partyHp != null ? Math.max(1, Math.min(this.maxP, run.partyHp)) : this.maxP;
      this.foeMax = Math.round(this.L.hp * this.cfg.hpMul);
      this.foeHp = this.foeMax;
      this.timer = this.L.every;
      this.moves = this.L.moves + upL('moves') + (this.has('hands') ? 3 : 0);
      this.shield = 0; this.relic = this.L.relicStart || 0; this.phase = 1;
      // Счётчики боя для достижений.
      this.cnt = {row: 0, bomb: 0, falcon: 0, star: 0, ice: 0, weak: 0, heroes: [], relic: 0}; this.free = false; this.fresh = true;
      this.spreadT = 0; this.touched = false; this.status = 'play'; this.reason = '';
      // Глава 2: броня врага (ходов осталось), светлячки (сколько спасено и сколько уже вышло на доску).
      this.armorT = 0; this.tele = null; this.vulnT = 0; this.strikes = 0; this.fliesGot = 0; this.fliesOut = 0; this.heal = 0; this.booms = [];
      this.charge = DATA.heroes.map((h, i) => this.has('songs') ? Math.ceil(this.need(i) * 0.4) : i === 2 && this.sk(2) >= 3 ? Math.ceil(this.need(i) * 0.5) : 0);
      this.fill();
    }

    has(id) { return this.run.boons.includes(id); }
    // Навыки героев, купленные за медь (уровень 0–3 по индексу героя).
    sk(i) { return ((this.up && this.up.sk) || [])[i] || 0; }
    // Числа умений с учётом Даров и навыков: одно место для боя, карточек и подсказок.
    jeffN() { return (this.has('aim') ? 5 : 3) + (this.sk(0) >= 1 ? 1 : 0) + (this.sk(0) >= 3 ? 1 : 0); }
    jeffA() { return this.sk(0) >= 2 ? 8 : 6; }
    nickShield() { return this.sk(1) >= 2 ? 3 : 2; }
    semN() { return R.semSpecials + (this.sk(2) >= 1 ? 1 : 0) + (this.sk(2) >= 2 ? 1 : 0); }
    // На уровне «выжечь Тень» навык «Очищение» не решает уровень одним нажатием.
    burnN() { return this.sk(3) >= 3 ? (this.L.goal === 'shadow' ? 6 : 99) : 4; }
    healAmt() { return this.sk(3) >= 1 ? 40 : 30; }
    stealN() { return this.sk(4) >= 1 ? 3 : 2; }
    need(i) { return Math.round(DATA.heroes[i].need * (1 - 0.1 * (this.up.train || 0))); }
    tile(c, sp) { return {id: this.nextId++, c, sp: sp || null}; }
    inGrid(x, y) { return x >= 0 && y >= 0 && x < this.W && y < this.H; }
    // Дыра в доске (L.map, символ '#'): клетки там нет, руны проваливаются сквозь неё, луч Стрелы пролетает над ней.
    isHole(x, y) { return !!this.L.map && this.L.map[y][x] === '#'; }
    inside(x, y) { return this.inGrid(x, y) && !this.isHole(x, y); }

    fill() {
      const {W, H} = this;
      this.board = []; this.shadow = []; this.web = [];
      for (let y = 0; y < H; y++) { this.board.push(Array(W).fill(null)); this.shadow.push(Array(W).fill(false)); this.web.push(Array(W).fill(0)); }
      for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
        if (this.isHole(x, y)) continue;
        let c;
        do { c = this.rand.int(5); } while ((x > 1 && this.board[y][x - 1]?.c === c && this.board[y][x - 2]?.c === c) || (y > 1 && this.board[y - 1][x]?.c === c && this.board[y - 2][x]?.c === c) || (x > 0 && y > 0 && this.board[y][x - 1]?.c === c && this.board[y - 1][x]?.c === c && this.board[y - 1][x - 1]?.c === c));
        this.board[y][x] = this.tile(c);
      }
      this.placeMap();
      for (let i = 0; i < this.L.shadow + this.run.whisper; i++) this.addShadow();
      for (let i = 0; i < (this.L.ice || 0); i++) this.freeze(this.L.iceLayers || 1);
      const L = this.L;
      for (let i = 0; i < (L.rocks || 0); i++) this.placeObj({rock: L.rockHp || 2});
      for (let i = 0; i < (L.pots || 0); i++) this.placeObj({pot: L.potHp || 3});
      for (let i = 0; i < (L.mines || 0); i++) this.placeMine();
      for (let i = 0; i < (L.bonesStart || 0); i++) this.placeObj({bone: 1});
      for (let i = 0; i < (L.webs || 0); i++) this.addWeb();
      for (let i = 0; i < (L.hearts || 0); i++) this.placeObj({heart: L.heartHp || 3}, [...Array(this.H - 2).keys()].map(k => k + 1));
      for (let i = 0; i < (L.rootsStart || 0); i++) this.growRoot();
      if (L.goal === 'flies') this.spawnFlies(true);
      (this.L.preset || []).forEach(sp => this.placeSpecial(sp));
      if (this.has('dust')) this.placeSpecial('star');
      if (!this.hasMove()) this.shuffle();
      this.goalMax = this.goalLeft();
    }

    // Помехи, расставленные на карте уровня руками: i и I — лёд в 1 и 2 слоя, s — Тень, r — валун, w — паутина.
    placeMap() {
      if (!this.L.map) return;
      this.eachTile((t, x, y) => {
        const m = this.L.map[y][x];
        if (m === 'i') t.ice = 1;
        if (m === 'I') t.ice = 2;
        if (m === 's') this.shadow[y][x] = true;
        if (m === 'w') this.web[y][x] = 1;
        if (m === 'r') this.board[y][x] = {id: this.nextId++, c: -1, sp: null, rock: this.L.rockHp || 2};
      });
    }

    /* ----- Цели уровня: flies — светлячки, ice — разбить весь лёд, shadow — выжечь всю Тень. Без goal — победить врага. ----- */
    goalLeft() {
      const g = this.L.goal;
      return g === 'flies' ? this.L.flies - this.fliesGot : g === 'ice' ? this.iceCount() : g === 'shadow' ? this.shadowCount() : Math.max(0, this.foeHp);
    }

    snapshot(spawn) {
      return {board: this.board.map(r => r.map(t => t && {...t})), shadow: this.shadow.map(r => r.slice()), web: this.web.map(r => r.slice()), spawn: spawn || {}};
    }

    /* ----- Тень ----- */
    addShadow() {
      const free = [];
      for (let y = 0; y < this.H; y++) for (let x = 0; x < this.W; x++) if (this.board[y][x] && !this.shadow[y][x] && this.board[y][x].sp !== 'star') free.push([x, y]);
      if (!free.length) return;
      const [x, y] = this.rand.pick(free); this.shadow[y][x] = true;
    }
    spreadShadow() {
      const src = [];
      for (let y = 0; y < this.H; y++) for (let x = 0; x < this.W; x++) if (this.shadow[y][x]) src.push([x, y]);
      if (!src.length) { this.addShadow(); return; }
      for (let t = 0; t < 30; t++) {
        const [x, y] = this.rand.pick(src), [dx, dy] = this.rand.pick(DIRS), nx = x + dx, ny = y + dy;
        if (this.inside(nx, ny) && !this.shadow[ny][nx]) { this.shadow[ny][nx] = true; return; }
      }
    }
    /* ----- Лёд: руна вмёрзла, её нельзя двигать, она держит столбец. Слои: 1–2. ----- */
    frozen(x, y) { const t = this.board[y][x]; return !!(t && t.ice); }
    freeze(layers) {
      const free = [];
      for (let y = 0; y < this.H; y++) for (let x = 0; x < this.W; x++) { const t = this.board[y][x]; if (t && t.c >= 0 && !t.sp && !t.ice && !this.shadow[y][x]) free.push([x, y]); }
      if (!free.length) return null;
      const [x, y] = this.rand.pick(free); this.board[y][x].ice = layers; return [x, y];
    }
    iceCount() { return this.board.flat().filter(t => t && t.ice).length; }

    /* ----- Глава 2: предметы на доске ----- */
    // Валун и Котёл стоят на месте и держат столбец, как лёд. Кости и светлячки падают вместе с рунами.
    obj(t) { return !t ? null : t.rock ? 'rock' : t.pot ? 'pot' : t.heart ? 'heart' : t.bone ? 'bone' : t.fly ? 'fly' : null; }
    fixed(x, y) { const t = this.board[y][x]; return !!(t && (t.ice || t.rock || t.pot || t.heart || t.root)); }
    hard(x, y) { const t = this.board[y][x]; return !!(t && (t.ice || t.rock || t.pot || t.heart || t.root || t.bone)); }
    plain(t) { return t && t.c >= 0 && !t.sp && !t.ice && !t.mine && !t.root; }
    /* ----- Глава 3: паутина и корни ----- */
    // Паутина лежит на клетке: руны проходят сквозь неё, но луч Стрелы в ней застревает,
    // а руна в паутине не бьёт врага. Совпадение с этой руной или удар спецруны рвёт паутину.
    addWeb() {
      const free = [];
      for (let y = 0; y < this.H; y++) for (let x = 0; x < this.W; x++) if (!this.web[y][x] && !this.shadow[y][x] && this.board[y][x] && this.board[y][x].c >= 0) free.push([x, y]);
      if (!free.length) return null;
      const [x, y] = this.rand.pick(free); this.web[y][x] = 1; return [x, y];
    }
    webCount() { return this.web.flat().filter(Boolean).length; }
    // Корни растут от Сердца древня к соседним рунам: руна в корнях стоит на месте, как во льду.
    // Разбейте Сердце, и все корни сразу отомрут.
    growRoot() {
      const src = [];
      this.eachTile((t, x, y) => { if (t.heart || t.root) src.push([x, y]); });
      const opts = [];
      src.forEach(([x, y]) => DIRS.forEach(([dx, dy]) => { const nx = x + dx, ny = y + dy; if (this.inside(nx, ny) && this.plain(this.board[ny][nx]) && !this.shadow[ny][nx]) opts.push([nx, ny]); }));
      if (!opts.length) return null;
      const [x, y] = this.rand.pick(opts); this.board[y][x].root = 1; return [x, y];
    }
    freeCells(rows) {
      const out = [];
      for (let y = 0; y < this.H; y++) for (let x = 0; x < this.W; x++) if (this.plain(this.board[y][x]) && !this.shadow[y][x] && (!rows || rows.includes(y))) out.push([x, y]);
      return out;
    }
    placeObj(o, rows) {
      // Валуны и котлы не ставим в нижний ряд: там садятся светлячки.
      const free = this.freeCells(rows || (o.rock || o.pot ? [...Array(this.H - 1).keys()] : null));
      if (!free.length) return null;
      const [x, y] = this.rand.pick(free); this.board[y][x] = {id: this.nextId++, c: -1, sp: null, ...o}; return [x, y];
    }
    placeMine() {
      const free = this.freeCells(); if (!free.length) return null;
      const [x, y] = this.rand.pick(free); this.board[y][x].mine = this.L.mineT || 5; return [x, y];
    }
    count(kind) { return this.board.flat().filter(t => this.obj(t) === kind).length; }
    // Светлячки появляются в верхнем ряду, пока не вышли все. На доске одновременно не больше fliesAt.
    spawnFlies(start) {
      const L = this.L; if (L.goal !== 'flies') return;
      let n = Math.min((L.fliesAt || 2) - this.count('fly'), L.flies - this.fliesOut);
      while (n-- > 0) { if (!this.placeObj({fly: true}, start ? [0, 1] : [0])) break; this.fliesOut++; }
    }
    isBottom(x, y) { for (let k = y + 1; k < this.H; k++) if (this.inside(x, k)) return false; return true; }
    // Светлячок спасён, когда опустился в нижний ряд или сел на валун или котёл.
    collectFlies() {
      let got = 0;
      for (let y = 0; y < this.H; y++) for (let x = 0; x < this.W; x++) {
        const t = this.board[y][x];
        if (t && t.fly && (this.isBottom(x, y) || this.board[y + 1][x]?.rock || this.board[y + 1][x]?.pot)) { this.board[y][x] = null; got++; }
      }
      this.fliesGot += got; return got;
    }
    done() { return this.goalLeft() <= 0; }

    shadowCount() { return this.shadow.flat().filter(Boolean).length; }

    // Спецруна встаёт только на простую руну: не на лёд, валун, котёл, мину, корни, паутину, светлячка или Тень.
    placeSpecial(sp) {
      const free = this.freeCells().filter(([x, y]) => !this.web[y][x]);
      if (!free.length) return null;
      const [x, y] = this.rand.pick(free);
      this.board[y][x] = this.tile(sp === 'star' ? 0 : this.board[y][x].c, sp); return [x, y];
    }

    /* ----- Совпадения ----- */
    colorAt(x, y) { const t = this.board[y][x]; return !t || t.sp === 'star' || t.sp === 'used' ? -1 : t.c; }

    findRuns() {
      const runs = [], {W, H} = this;
      for (let y = 0; y < H; y++) for (let x = 0; x < W;) {
        const c = this.colorAt(x, y); let n = 1;
        while (c >= 0 && x + n < W && this.colorAt(x + n, y) === c) n++;
        if (c >= 0 && n >= 3) runs.push({dir: 'h', c, cells: Array.from({length: n}, (_, i) => [x + i, y])});
        x += n;
      }
      for (let x = 0; x < W; x++) for (let y = 0; y < H;) {
        const c = this.colorAt(x, y); let n = 1;
        while (c >= 0 && y + n < H && this.colorAt(x, y + n) === c) n++;
        if (c >= 0 && n >= 3) runs.push({dir: 'v', c, cells: Array.from({length: n}, (_, i) => [x, y + i])});
        y += n;
      }
      for (let y = 0; y < H - 1; y++) for (let x = 0; x < W - 1; x++) {
        const c = this.colorAt(x, y);
        if (c >= 0 && this.colorAt(x + 1, y) === c && this.colorAt(x, y + 1) === c && this.colorAt(x + 1, y + 1) === c)
          runs.push({dir: 'sq', c, cells: [[x, y], [x + 1, y], [x, y + 1], [x + 1, y + 1]]});
      }
      return runs;
    }

    planSpecials(runs, prefer) {
      const out = [], used = new Set(), k = (x, y) => x + ',' + y, count = new Map();
      runs.filter(r => r.dir !== 'sq').forEach(r => r.cells.forEach(([x, y]) => count.set(k(x, y), (count.get(k(x, y)) || 0) + 1)));
      const spot = r => {
        const ok = ([x, y]) => !this.fixed(x, y) && this.board[y][x].c >= 0;
        const p = prefer && prefer.find(([px, py]) => r.cells.some(([x, y]) => x === px && y === py));
        if (p && ok(p)) return p;
        const mid = r.cells[Math.floor(r.cells.length / 2)];
        return ok(mid) ? mid : (r.cells.find(ok) || mid);
      };
      const mark = r => r.cells.forEach(([a, b]) => used.add(k(a, b)));
      runs.filter(r => r.dir !== 'sq' && r.cells.length >= 5).forEach(r => { const [x, y] = spot(r); out.push({x, y, c: r.c, sp: 'star'}); mark(r); });
      count.forEach((n, key) => {
        if (n > 1 && !used.has(key)) {
          const [x, y] = key.split(',').map(Number);
          out.push({x, y, c: this.board[y][x].c, sp: 'bomb'});
          runs.forEach(r => { if (r.cells.some(([a, b]) => a === x && b === y)) mark(r); });
        }
      });
      runs.filter(r => r.dir === 'sq' && !r.cells.some(([a, b]) => used.has(k(a, b)))).forEach(r => { const [x, y] = spot(r); out.push({x, y, c: r.c, sp: 'falcon'}); mark(r); });
      runs.filter(r => r.dir !== 'sq' && r.cells.length === 4 && !r.cells.some(([a, b]) => used.has(k(a, b)))).forEach(r => {
        const [x, y] = spot(r);
        // Candy Crush: от свайпа игрока полосы идут по оси свайпа; в каскаде — поперёк линии из четырёх.
        let sp = r.dir === 'h' ? 'row' : 'col';
        if (this.spMode === 'cc') sp = prefer && prefer.length === 2 ? (prefer[0][1] === prefer[1][1] ? 'row' : 'col') : (r.dir === 'h' ? 'col' : 'row');
        out.push({x, y, c: r.c, sp});
      });
      // Все спецруны доступны с первого уровня (плейтест: фигура T или квадрат «ничего не давали»).
      // Поле L.specials теперь только для обучения: какие карточки «Новое» показывать.
      return out;
    }

    commonColor() {
      const n = [0, 0, 0, 0, 0];
      this.board.flat().forEach(t => { if (t && !t.sp && t.c >= 0) n[t.c]++; });
      return n.indexOf(Math.max(...n));
    }

    expand(cells) {
      const k = (x, y) => x + ',' + y, set = new Map(), q = cells.slice();
      let fired = 0;
      while (q.length) {
        const [x, y] = q.shift();
        if (!this.inside(x, y) || set.has(k(x, y)) || !this.board[y][x]) continue;
        set.set(k(x, y), [x, y]);
        const t = this.board[y][x];
        if (!t.sp || t.sp === 'used') continue;
        fired++;
        (this.fx = this.fx || []).push({sp: t.sp, x, y, c: t.c});
        if (this.cnt) { const k = t.sp === 'col' ? 'row' : t.sp; if (k in this.cnt) this.cnt[k]++; }
        if (t.sp === 'row' || t.sp === 'col') {
          // Луч летит в обе стороны и застревает в первой паутине (она рвётся).
          const [ux, uy] = t.sp === 'row' ? [1, 0] : [0, 1];
          const ext = [0, 0];
          for (const s of [1, -1]) for (let k = 1; ; k++) { const nx = x + ux * k * s, ny = y + uy * k * s; if (!this.inGrid(nx, ny)) break; q.push([nx, ny]); ext[s > 0 ? 1 : 0] = k; if (this.web[ny][nx]) break; }
          // Для анимации: докуда долетел луч (a — назад, b — вперёд по оси).
          Object.assign(this.fx.at(-1), {a: (t.sp === 'row' ? x : y) - ext[0], b: (t.sp === 'row' ? x : y) + ext[1]});
        }
        if (t.sp === 'bomb') for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) q.push([x + dx, y + dy]);
        if (t.sp === 'falcon' && this.spMode === 'cc') {
          // Как рыбка в Soda: крест вокруг себя, потом Сокол летит к самой важной цели.
          [[0, 0], ...DIRS].forEach(([dx, dy]) => q.push([x + dx, y + dy]));
          const [tx, ty] = this.falconTarget(x, y, set);
          Object.assign(this.fx.at(-1), {tx, ty});
          q.push([tx, ty]);
          if (R.falconTarget === 'cross') DIRS.forEach(([dx, dy]) => q.push([tx + dx, ty + dy]));
        }
        else if (t.sp === 'falcon') { const [dx, dy] = this.rand.pick(DIRS); Object.assign(this.fx.at(-1), {dx, dy}); this.ray(x, y, dx, dy).forEach(c => q.push(c)); }
        if (t.sp === 'star') { const c = this.commonColor(); this.eachTile((u, xx, yy) => { if (u.c === c && !u.sp) q.push([xx, yy]); }); }
      }
      return {cells: [...set.values()], fired};
    }

    // Цель Сокола: лёд, потом Тень, потом руна слабого цвета врага, иначе случайная руна вдали от него.
    falconTarget(x, y, taken) {
      const far = ([a, b]) => Math.abs(a - x) + Math.abs(b - y) > 1 && !(taken && taken.has(a + ',' + b));
      const all = []; this.eachTile((t, a, b) => all.push([a, b]));
      const pick = arr => arr.length ? this.rand.pick(arr) : null;
      return (this.L.goal === 'ice' && pick(all.filter(c => far(c) && this.frozen(c[0], c[1]))))
        || (this.L.goal === 'shadow' && pick(all.filter(c => far(c) && this.shadow[c[1]][c[0]])))
        || pick(all.filter(c => far(c) && (this.board[c[1]][c[0]].pot || this.board[c[1]][c[0]].heart || this.board[c[1]][c[0]].mine)))
        || pick(all.filter(c => far(c) && this.hard(c[0], c[1])))
        || pick(all.filter(c => far(c) && this.shadow[c[1]][c[0]]))
        || pick(all.filter(c => far(c) && this.L.weak != null && this.board[c[1]][c[0]].c === this.L.weak && !this.board[c[1]][c[0]].sp))
        || pick(all.filter(far)) || [x, y];
    }

    // Полёт Сокола: от клетки до края доски, полосой шириной 3.
    ray(x, y, dx, dy) {
      const out = [];
      for (let k = 0; ; k++) {
        const cx = x + dx * k, cy = y + dy * k;
        if (!this.inGrid(cx, cy)) break;
        for (let p = -1; p <= 1; p++) out.push(dy ? [cx + p, cy] : [cx, cy + p]);
      }
      return out.filter(([a, b]) => this.inside(a, b));
    }

    eachTile(fn) { for (let y = 0; y < this.H; y++) for (let x = 0; x < this.W; x++) if (this.board[y][x]) fn(this.board[y][x], x, y); }

    gravity() {
      const spawn = {};
      for (let x = 0; x < this.W; x++) {
        // Столбец режется льдом на отрезки. Вмёрзшая руна стоит на месте,
        // под ней новые руны выходят из льда, над ней ложатся на лёд. Дыры доски в столбец не входят (ys — его клетки сверху вниз).
        const ys = []; for (let y = 0; y < this.H; y++) if (!this.isHole(x, y)) ys.push(y);
        let bottom = ys.length - 1;
        while (bottom >= 0) {
          let top = bottom;
          while (top > 0 && !this.fixed(x, ys[top - 1])) top--;
          let write = bottom;
          for (let i = bottom; i >= top; i--) if (this.board[ys[i]][x]) { const t = this.board[ys[i]][x]; this.board[ys[i]][x] = null; this.board[ys[write]][x] = t; write--; }
          let k = 1;
          for (let i = write; i >= top; i--) { const t = this.tile(this.rand.int(5)); this.board[ys[i]][x] = t; spawn[t.id] = top === 0 ? ys[0] - k : ys[top - 1]; k++; }
          bottom = top - 2;   // перепрыгиваем вмёрзшую руну
        }
      }
      return spawn;
    }

    swapRaw(x1, y1, x2, y2) { const t = this.board[y1][x1]; this.board[y1][x1] = this.board[y2][x2]; this.board[y2][x2] = t; }

    hasMove() {
      for (let y = 0; y < this.H; y++) for (let x = 0; x < this.W; x++) {
        if (!this.board[y][x] || this.shadow[y][x] || this.fixed(x, y)) continue;
        if (this.board[y][x].sp && this.board[y][x].sp !== 'used' && (this.spMode !== 'cc' || this.board[y][x].sp === 'star')) return true;
        for (const [dx, dy] of [[1, 0], [0, 1]]) {
          const nx = x + dx, ny = y + dy;
          if (!this.inside(nx, ny) || this.shadow[ny][nx] || this.fixed(nx, ny)) continue;
          if (this.board[y][x].sp && this.board[ny][nx].sp) return true;
          this.swapRaw(x, y, nx, ny); const ok = this.findRuns().length > 0; this.swapRaw(x, y, nx, ny);
          if (ok) return true;
        }
      }
      return false;
    }

    // Перемешивание: простые руны получают новые цвета так, чтобы не было готовых троек (как при заполнении доски),
    // и пока на доске есть хотя бы один ход. Помехи и спецруны остаются на месте.
    shuffle() {
      for (let i = 0; i < 200; i++) {
        for (let y = 0; y < this.H; y++) for (let x = 0; x < this.W; x++) {
          const t = this.board[y][x]; if (!t || t.sp || t.c < 0) continue;
          const bad = new Set();
          if (x >= 2 && this.colorAt(x - 1, y) >= 0 && this.colorAt(x - 1, y) === this.colorAt(x - 2, y)) bad.add(this.colorAt(x - 1, y));
          if (y >= 2 && this.colorAt(x, y - 1) >= 0 && this.colorAt(x, y - 1) === this.colorAt(x, y - 2)) bad.add(this.colorAt(x, y - 1));
          const ok = [0, 1, 2, 3, 4].filter(c => !bad.has(c));
          t.c = this.rand.pick(ok); t.id = this.nextId++;
        }
        if (!this.findRuns().length && this.hasMove()) return true;
      }
      return false;
    }

    /* ----- Каскад: возвращает шаги для анимации ----- */
    resolve(first, prefer, msgs, extra) {
      const steps = [];
      let cascade = 0;
      for (;;) {
        let base, specials = [], matched = [], combo = false;
        if (first) {
          // Совпадения, собранные тем же свайпом, исчезают вместе со спецруной, как в Candy Crush.
          base = first; first = null;
          // Звёздный Свет и пары спецрун к этому шагу уже помечены 'used': они тоже считаются ударом спецруны.
          combo = base.some(([x, y]) => this.board[y][x]?.sp === 'used');
          if (extra) { specials = extra.specials; matched = extra.matched; }
        }
        else {
          const runs = this.findRuns(); if (!runs.length) break;
          runs.forEach(r => matched.push(...r.cells));
          specials = this.planSpecials(runs, cascade === 0 ? prefer : null);
          base = matched;
        }
        cascade++;
        const {cells, fired} = this.expand(base);
        // «Стихийный след» (наш поворот спецрун): сработавшая спецруна добавляет эффект своей стихии.
        // Лист — заряд всем героям, Камень — двойной удар по льду и предметам, Пламя — урон шага ×1.25,
        // Вода — лечит отряд, Звезда — враг теряет ход.
        const elems = R.spElem ? [...new Set((this.fx || []).filter(f => f.sp !== 'star' && f.sp !== 'jeff' && f.c >= 0).map(f => f.c))] : [];
        const stone = elems.includes(1);
        const pop = cells.map(([x, y]) => this.board[y][x].id);
        // Спецруна задела отмеченный ряд: замах босса сбит, он оглушён.
        const broke = this.tele && (fired || combo) && cells.some(([x, y]) => this.tele.some(([a, b]) => a === x && b === y));
        const keep = new Set(specials.map(s => s.x + ',' + s.y));
        let dmg = 0, wk = 0, burned = 0;
        const cracked = [], inCells = new Set(cells.map(([x, y]) => x + ',' + y));
        const crack = (x, y) => { const t = this.board[y][x]; t.ice--; cracked.push({x, y, left: t.ice, kind: 'ice'}); keep.add(x + ',' + y); };
        // Валун, котёл, кость: удар снимает слой; на нуле предмет исчезает. Светлячка удар не трогает.
        const stay = new Set();
        const hitObj = (x, y, adj) => {
          const t = this.board[y][x], k = this.obj(t);
          if (k === 'fly') { keep.add(x + ',' + y); stay.add(t.id); return; }
          const left = k === 'bone' ? 0 : --t[k];
          cracked.push({x, y, left, kind: k});
          if (left > 0) { keep.add(x + ',' + y); stay.add(t.id); }
          else if (adj) { gone.push(t.id); this.board[y][x] = null; }
          if (!left) this.cnt[k] = (this.cnt[k] || 0) + 1;
          if (!left && k === 'heart') this.eachTile((u, ux, uy) => { if (u.root) { u.root = 0; cracked.push({x: ux, y: uy, left: 0, kind: 'root'}); } });
        };
        const gone = [], webbed = new Set();
        for (const [x, y] of cells) {
          const t = this.board[y][x];
          if (this.web[y][x]) { this.web[y][x] = 0; cracked.push({x, y, left: 0, kind: 'web'}); this.cnt.web = (this.cnt.web || 0) + 1; if (t && t.c >= 0 && !t.ice && !t.root) { webbed.add(x + ',' + y); } }
          if (t && t.root) { t.root = 0; cracked.push({x, y, left: 0, kind: 'root'}); keep.add(x + ',' + y); continue; }
          if (t && t.ice) { crack(x, y); if (stone && t.ice) crack(x, y); continue; }
          if (t && t.c < 0) { hitObj(x, y, false); if (stone && this.board[y][x] && this.obj(this.board[y][x]) !== 'fly' && this.board[y][x][this.obj(this.board[y][x])] > 0 && stay.has(this.board[y][x].id)) { stay.delete(this.board[y][x].id); keep.delete(x + ',' + y); hitObj(x, y, false); } continue; }
          if (this.shadow[y][x]) { this.shadow[y][x] = false; burned++; continue; }
          if (webbed.has(x + ',' + y)) continue;
          if (t.sp !== 'star' && t.sp !== 'used') { this.charge[t.c]++; const d = (t.c === 2 && this.has('forge') ? 1.5 : 1) * this.mult(t.c); dmg += d; if (t.c === this.L.weak) wk += d; }
        }
        if (this.cfg.burn === 'adjacent') for (const [x, y] of matched) for (const [dx, dy] of DIRS) {
          const nx = x + dx, ny = y + dy;
          if (this.inside(nx, ny) && this.shadow[ny][nx]) { this.shadow[ny][nx] = false; burned++; }
        }
        // Совпадение рядом со льдом, валуном, котлом или костью снимает один слой (один раз за шаг).
        for (const [x, y] of matched) for (const [dx, dy] of DIRS) {
          const nx = x + dx, ny = y + dy, key = nx + ',' + ny;
          if (!this.inside(nx, ny) || inCells.has(key) || !this.hard(nx, ny)) continue;
          inCells.add(key);
          if (this.frozen(nx, ny)) crack(nx, ny);
          else if (this.board[ny][nx].root) { this.board[ny][nx].root = 0; cracked.push({x: nx, y: ny, left: 0, kind: 'root'}); }
          else hitObj(nx, ny, true);
        }
        if (cracked.length) this.cnt.ice += cracked.filter(c => c.kind === 'ice' && !c.left).length;
        if (burned) { this.touched = true; if (this.has('blood')) this.party = Math.min(this.maxP, this.party + 3 * burned); }
        const cm = 1 + R.cascadeBonus * (cascade - 1); dmg *= cm; wk *= cm;
        const elemFx = [];
        elems.forEach(c => {
          const E = R.spElem;
          if (c === 0) { this.charge = this.charge.map(v => v + E.leafCharge); elemFx.push({c, t: `+${E.leafCharge} заряда всем`}); }
          if (c === 1) elemFx.push({c, t: 'двойной удар по льду'});
          if (c === 2) { dmg *= E.fireMul; wk *= E.fireMul; elemFx.push({c, t: `урон ×${E.fireMul}`}); }
          if (c === 3) { const h = Math.min(E.waterHeal, this.maxP - this.party); this.party += h; elemFx.push({c, t: `+${E.waterHeal} здоровья`}); }
          if (c === 4 && this.L.dmg) { this.timer += E.starTimer; elemFx.push({c, t: `враг теряет ход`}); }
        });
        if (this.vulnT > 0) { dmg *= R.vulnMul; wk *= R.vulnMul; }
        if (broke) this.breakTele(msgs);
        this.cnt.weak += wk;
        if (!this.relicSpent()) this.relic = Math.min(100, this.relic + ((cascade > 1 ? R.relicPerCascade : 0) + specials.length * R.relicPerSpecialMade + fired * R.relicPerSpecialFired) * (this.has('bond') ? 1.5 : 1));
        cells.forEach(([x, y]) => { if (!keep.has(x + ',' + y)) this.board[y][x] = null; });
        specials.forEach(s => { this.board[s.y][s.x] = this.tile(s.sp === 'star' ? 0 : s.c, s.sp); });
        this.foeHp -= dmg;
        const iceIds = new Set([...cracked.filter(c => (c.kind === 'ice' || c.kind === 'root') && this.board[c.y][c.x]).map(c => this.board[c.y][c.x].id), ...stay]);
        const spawn = this.gravity();
        // Светлячки: спасённые улетают, руны досыпаются, наверху появляются новые.
        let flown = 0;
        for (let g = this.collectFlies(); g; g = this.collectFlies()) { flown += g; Object.assign(spawn, this.gravity()); }
        if (flown) { this.spawnFlies(); if (msgs) msgs.push(flown > 1 ? `Спасено светлячков: ${flown}!` : 'Светлячок спасён!'); }
        if (cascade === 3 && this.has('eye')) this.placeSpecial(this.rand.pick(['row', 'col']));
        const fx = this.fx || []; this.fx = [];
        steps.push({pop: [...pop.filter(id => !iceIds.has(id)), ...gone], dmg, wk, cascade, cracked, fx, flown, elemFx, ...this.snapshot(spawn)});
        if (this.done()) break;
      }
      this.cnt.maxCas = Math.max(this.cnt.maxCas || 0, cascade);
      if (cascade >= 3 && msgs) msgs.push(`Каскад ×${cascade}!`);
      return steps;
    }

    /* ----- Ход игрока ----- */
    canSwap(a, b) {
      if (this.status !== 'play') return 'over';
      const [x1, y1] = a, [x2, y2] = b;
      if (!this.inside(x1, y1) || !this.inside(x2, y2)) return 'outside';
      if (this.shadow[y1][x1] || this.shadow[y2][x2]) return 'shadow';
      if (this.frozen(x1, y1) || this.frozen(x2, y2)) return 'ice';
      if (this.board[y1][x1].root || this.board[y2][x2].root) return 'root';
      if (this.fixed(x1, y1) || this.fixed(x2, y2)) return 'rock';
      if (Math.abs(x1 - x2) + Math.abs(y1 - y2) !== 1 && !this.free) return 'far';
      return null;
    }

    swap(a, b) {
      const why = this.canSwap(a, b);
      if (why) return {ok: false, reason: why};
      const [x1, y1] = a, [x2, y2] = b, msgs = [];
      const adj = Math.abs(x1 - x2) + Math.abs(y1 - y2) === 1;
      const t1 = this.board[y1][x1], t2 = this.board[y2][x2];
      this.swapRaw(x1, y1, x2, y2);
      const swapped = this.snapshot();
      let first = null;
      // Совпадения, которые сдвиг собрал вместе со спецруной: они срабатывают вместе с ней,
      // а спецруны внутри них запускаются по цепочке.
      // Все линии, которые собрал свайп (с обеих сторон), срабатывают в том же шаге, что и спецруна.
      const runsNow = this.findRuns().filter(r => r.dir !== 'sq'), lineCells = runsNow.flatMap(r => r.cells);
      const touch = () => lineCells;
      const extraFor = ([px, py]) => {
        const rs = runsNow.filter(r => !r.cells.some(([x, y]) => x === px && y === py));
        return {specials: this.planSpecials(rs, [a, b]).filter(o => !(o.x === px && o.y === py)), matched: lineCells.slice()};
      };
      let extra = null;
      const cc = this.spMode === 'cc';
      // Фигуры, которые свайп собрал вместе со спецруной (линия из 4–5, T/L, квадрат), дают свою спецруну
      // и тогда, когда срабатывают Сокол, Звёздный Свет или пара спецрун: игрок видит фигуру и ждёт награду.
      const runsAll = this.findRuns(), shapeCells = runsAll.flatMap(r => r.cells);
      const shapes = () => ({specials: this.planSpecials(runsAll, [a, b]), matched: shapeCells.slice()});
      if ((t1.sp === 'falcon' || t2.sp === 'falcon') && t1.sp !== 'star' && t2.sp !== 'star' && (!cc || (t1.sp && t2.sp && t1.sp !== 'used' && t2.sp !== 'used'))) {
        // Сокол летит в сторону свайпа из клетки, куда его передвинули.
        const f1 = t1.sp === 'falcon', sx = Math.sign(x2 - x1), sy = Math.sign(y2 - y1);
        let [dx, dy] = Math.abs(x2 - x1) >= Math.abs(y2 - y1) ? [sx, 0] : [0, sy];
        if (!f1) { dx = -dx; dy = -dy; }
        const [fx, fy] = f1 ? [x2, y2] : [x1, y1];
        const other = f1 ? t2 : t1, joined = shapeCells; extra = shapes();
        this.board[fy][fx].sp = 'used';
        this.fx = [{sp: 'falcon', x: fx, y: fy, dx, dy, c: this.board[fy][fx].c}]; this.cnt.falcon++;
        first = this.ray(fx, fy, dx, dy);
        if (other.sp && other.sp !== 'used') first.push(f1 ? [x1, y1] : [x2, y2]);
        if (other.sp === 'row' || other.sp === 'col') {
          // Сокол + Стрела: три полные линии по направлению сдвига (горизонталь: 3 ряда, вертикаль: 3 столбца).
          other.sp = 'used'; first = [];
          for (let d = -1; d <= 1; d++) {
            if (dx) { for (let i = 0; i < this.W; i++) first.push([i, fy + d]); }
            else { for (let i = 0; i < this.H; i++) first.push([fx + d, i]); }
          }
          first = first.filter(([a, b]) => this.inside(a, b));
          msgs.push(dx ? 'Сокол и Стрела: <em>три ряда сметены.</em>' : 'Сокол и Стрела: <em>три столбца сметены.</em>');
        }
        else if (other.sp === 'falcon') { other.sp = 'used'; first.push(...this.ray(f1 ? x1 : x2, f1 ? y1 : y2, -dx, -dy)); msgs.push('Два Сокола: <em>летят в разные стороны.</em>'); }
        else msgs.push(other.sp ? 'Сокол уносит спецруну в полёт.' : 'Сокол летит, <em>сметая полосу рун.</em>');
        first.push(...joined);
      }
      else if (t1.sp && t2.sp && adj) { extra = shapes(); first = [...this.comboCells(t1, t2, x2, y2, msgs), ...shapeCells]; }
      else if (t1.sp === 'star' || t2.sp === 'star') {
        const other = t1.sp === 'star' ? t2 : t1, star = t1.sp === 'star' ? [x2, y2] : [x1, y1];
        first = [star, ...shapeCells]; extra = shapes();
        this.eachTile((t, xx, yy) => { if (t.sp !== 'star' && t.c === other.c && this.obj(t) === this.obj(other)) first.push([xx, yy]); });
        this.board[star[1]][star[0]].sp = 'used';
      }
      else if (!cc && (MOVABLE(t1.sp) || MOVABLE(t2.sp))) {
        // Стрела и Печать срабатывают от сдвига в любую сторону.
        // Горизонтальный свайп: Стрела бьёт по ряду; вертикальный: по столбцу. Печать взрывается на новом месте.
        const m1 = MOVABLE(t1.sp), m = m1 ? t1 : t2, pos = m1 ? [x2, y2] : [x1, y1];
        if (m.sp !== 'bomb') m.sp = y1 === y2 ? 'row' : 'col';
        first = [pos, ...touch(pos)]; extra = extraFor(pos);
        if (m.sp !== 'bomb' && this.spMode === 'dir') {
          // Стрела летит только туда, куда её толкнули: от новой клетки до края.
          const dx = Math.sign(pos[0] - (m1 ? x1 : x2)), dy = Math.sign(pos[1] - (m1 ? y1 : y2));
          const ray = []; for (let k = 0; ; k++) { const x = pos[0] + dx * k, y = pos[1] + dy * k; if (!this.inside(x, y)) break; ray.push([x, y]); }
          this.fx = [{sp: m.sp, x: pos[0], y: pos[1], c: m.c, dx, dy}]; this.cnt.row++;
          m.sp = 'used';
          first = [...ray, ...touch(pos)];
          msgs.push(`Стрела летит <em>${dx > 0 ? 'вправо' : dx < 0 ? 'влево' : dy > 0 ? 'вниз' : 'вверх'}</em> до края.`);
        }
        msgs.push(m.sp === 'bomb' ? 'Печать сорвана: <em>взрыв 3×3.</em>' : m.sp === 'row' ? 'Стрела летит <em>по ряду.</em>' : 'Стрела летит <em>по столбцу.</em>');
      }
      if (!first && !this.findRuns().length && !this.free) {
        this.swapRaw(x1, y1, x2, y2);
        return {ok: false, reason: 'nomatch', swapped, back: this.snapshot()};
      }
      this.free = false; this.fresh = false; this.moves--; this.touched = false;
      const steps = [{pop: [], ...swapped}];
      if (this.preStep) { steps.push({pop: [], convert: true, ...this.preStep}); this.preStep = null; }
      if (first) steps.push(...this.resolve(first, null, msgs, extra));
      steps.push(...this.resolve(null, [a, b], msgs));
      this.endTurn(msgs);
      return {ok: true, steps, msgs};
    }

    comboCells(t1, t2, x, y, msgs) {
      const s = [t1.sp, t2.sp].sort().join('+'), out = [[x, y]];
      const other = t1.sp === 'star' ? t2 : t1, osp = other.sp;
      t1.sp = t2.sp = 'used';
      const row = yy => { for (let i = 0; i < this.W; i++) out.push([i, yy]); }, col = xx => { for (let i = 0; i < this.H; i++) out.push([xx, i]); };
      if (s === 'star+star') { this.eachTile((t, xx, yy) => out.push([xx, yy])); msgs.push('Звёздный Свет и Звёздный Свет! <em>Доска очищена.</em>'); }
      else if (s.includes('star')) {
        // Звёздный Свет копирует спецруну на все руны её цвета, и все они срабатывают (как в Candy Crush).
        // Стрелы чередуют ряд и столбец, Печати и Соколы копируются как есть.
        let k = 0;
        this.eachTile((t, xx, yy) => {
          if (t.c !== other.c || this.obj(t) || this.shadow[yy][xx]) return;
          if (!t.sp) t.sp = osp === 'row' || osp === 'col' ? (k++ % 2 ? 'col' : 'row') : osp;
          out.push([xx, yy]);
        });
        this.preStep = this.snapshot();
        const nm = {row: 'Стрелами', col: 'Стрелами', bomb: 'Печатями', falcon: 'Соколами'}[osp] || 'спецрунами';
        msgs.push(`Звёздный Свет копирует спецруну: <em>все руны этого цвета стали ${nm} и срабатывают!</em>`);
      }
      else if (s === 'bomb+bomb') { for (let dy = -2; dy <= 2; dy++) for (let dx = -2; dx <= 2; dx++) out.push([x + dx, y + dy]); msgs.push('Две Печати: <em>взрыв 5×5.</em>'); }
      else if (s.includes('bomb')) { for (let d = -1; d <= 1; d++) { if (y + d >= 0 && y + d < this.H) row(y + d); if (x + d >= 0 && x + d < this.W) col(x + d); } msgs.push('Стрела и Печать: <em>огненный крест!</em>'); }
      else { row(y); col(x); msgs.push('Две Стрелы: <em>ряд и столбец крестом.</em>'); }
      return out.filter(([a, b]) => this.inside(a, b));
    }

    endTurn(msgs) {
      const L = this.L;
      this.strike = null; this.heal = 0; this.booms = []; this.turns = (this.turns || 0) + 1;
      if (this.woundedN()) this.woundTurns = (this.woundTurns || 0) + 1;
      if (this.checkEnd()) return;
      // Крысиные мины: каждый ход таймер −1, на нуле взрыв бьёт отряд.
      let boom = 0;
      this.eachTile((t, x, y) => { if (t.mine && --t.mine <= 0) { delete t.mine; boom += L.mineDmg || 12; this.booms.push([x, y]); } });
      if (boom) { this.party -= boom; this.strike = {dmg: boom, blocked: false, mine: true}; msgs.push(`Крысиная мина взорвалась: <em>${boom} урона отряду.</em>`); }
      // Котёл шаманки лечит врага каждый ход, пока цел.
      const pots = this.count('pot');
      if (pots && this.foeHp < this.foeMax) { const h = Math.min(this.foeMax - this.foeHp, pots * (L.potHeal || 6)); this.foeHp += h; this.heal = h; msgs.push(`Котёл булькает: враг <em>лечится на ${h}</em>.`); }
      if (this.armorT > 0) this.armorT--;
      if (this.vulnT > 0) this.vulnT--;
      // Корни растут каждые rootEvery ходов, пока цело Сердце древня.
      if (this.count('heart') && L.rootEvery && (this.rootT = (this.rootT || 0) + 1) >= L.rootEvery) { this.rootT = 0; if (this.growRoot()) msgs.push('Корни ползут дальше.'); }
      if (this.checkEnd()) return;
      this.timer--;
      if (this.timer <= 0) {
        this.timer = L.every; this.strikes++;
        const big = !!this.tele;
        // Для анимации: что сделал враг этим ударом.
        const prev = this.strike;
        this.strike = {dmg: prev ? prev.dmg : 0, blocked: false, big};
        if (this.shield) {
          this.shield--; this.strike.blocked = !prev;
          const c = this.counterDmg(); this.foeHp -= c; this.strike.counter = c;
          msgs.push(`${L.name} бьёт, но <em>щит Ника</em> держит удар, и Ник бьёт в ответ: <em>${c} урона</em>.`);
        }
        else if (L.dmg) { const d = Math.round(L.dmg * (big ? R.bigDmg : 1) * (this.has('skin') ? 0.75 : 1)); this.party -= d; this.strike.dmg += d; msgs.push(`${L.name} наносит ${d} урона.`); }
        if (big) this.landBig(msgs);
        else if (L.armor) { this.armorT = L.armor; msgs.push(`${L.name} <em>закрывается бронёй</em>: ${L.armor} хода её пробивает только слабость.`); }
        for (let i = 0; i < (L.mineOnStrike || 0); i++) if (this.placeMine() && i === 0) msgs.push('Крыса-сапёр <em>подкладывает мину</em>.');
        for (let i = 0; i < (L.webOnStrike || 0); i++) if (this.addWeb() && i === 0) msgs.push(`${L.name} <em>плетёт паутину</em>.`);
        for (let i = 0; i < (L.bones || 0); i++) if (this.placeObj({bone: 1}) && i === 0) msgs.push(`${L.name} <em>поднимает кости</em>: руны мертвеют.`);
        if (L.boss) this.addShadow();
        for (let i = 0; i < (L.shadowOnStrike || 0); i++) { this.addShadow(); if (i === 0) msgs.push(`${L.name} <em>напускает Тень</em>.`); }
        for (let i = 0; i < (L.freeze || 0); i++) { const c = this.freeze(1); if (c && i === 0) msgs.push(`${L.name} <em>сковывает руну льдом.</em>`); }
      }
      this.phaseCheck(msgs);
      this.aimBig(msgs);
      if (this.L.spread === false) { /* Тень на этом уровне не растёт */ }
      else if (this.touched) this.spreadT = 0;
      else if (++this.spreadT >= this.cfg.spread) {
        this.spreadT = 0;
        for (let i = 0; i < 1 + Math.floor(this.run.whisper / 2); i++) this.spreadShadow();
      }
      if (this.checkEnd()) return;
      if (!this.hasMove()) { this.shuffle(); msgs.push('Руны перемешались: ходов не осталось.'); }
    }

    /* ----- Большой удар босса (L.big): за 2 хода отмечает ряд или столбец. Спецруна, задевшая отметку, сбивает замах:
       удара нет, босс оглушён на R.vulnBreak хода и получает урон ×R.vulnMul. Если удар прошёл, окно короче: R.vulnHit. ----- */
    bigNext() { return !!this.L.big && this.foeHp <= this.foeMax * R.bigAt && !this.vulnT && this.strikes % (this.foeHp <= this.foeMax * R.rageAt ? 1 : 2) === 0; }
    aimBig(msgs) {
      if (this.tele || this.timer > 2 || !this.bigNext()) return;
      const lines = [];
      for (let y = 0; y < this.H; y++) lines.push([...Array(this.W).keys()].map(x => [x, y]));
      for (let x = 0; x < this.W; x++) lines.push([...Array(this.H).keys()].map(y => [x, y]));
      const ok = lines.map(l => l.filter(([x, y]) => this.inside(x, y))).filter(l => l.filter(([x, y]) => this.plain(this.board[y][x])).length >= 5);
      if (!ok.length) return;
      this.tele = this.rand.pick(ok);
      if (msgs) msgs.push(`${this.L.name} замахивается: <em>заденьте отмеченную линию спецруной</em>, чтобы сбить удар.`);
    }
    breakTele(msgs) {
      this.tele = null; this.broken = (this.broken || 0) + 1; this.strikes++;
      this.vulnT = R.vulnBreak + 1; this.armorT = 0; this.timer = this.L.every + 1;
      if (msgs) msgs.push(`Замах сбит! ${this.L.name} <em>оглушён: урон ×${R.vulnMul}</em> на ${R.vulnBreak} хода.`);
    }
    landBig(msgs) {
      const kind = this.L.big.kind;
      this.tele.forEach(([x, y]) => {
        const t = this.board[y][x]; if (!this.plain(t) || this.shadow[y][x]) return;
        if (kind === 'ice') t.ice = 1;
        if (kind === 'web') this.web[y][x] = 1;
        if (kind === 'bone' && this.rand() < .6) this.board[y][x] = {id: this.nextId++, c: -1, sp: null, bone: 1};
      });
      this.tele = null; this.vulnT = R.vulnHit;
      msgs.push(`<em>Большой удар!</em> ${this.L.name} открылся: урон ×${R.vulnMul} на ${R.vulnHit} ход.`);
    }

    // Поворот босса: на заданной доле жизней он меняет слабость и правила.
    phaseCheck(msgs) {
      const p = this.L.phase2;
      if (!p || this.phase !== 1 || this.foeHp > this.foeMax * p.at || this.foeHp <= 0) return;
      this.phase = 2;
      this.L = {...this.L, ...p, phase2: null};
      for (let i = 0; i < (p.freeze || 0); i++) this.freeze(1);
      if (msgs) msgs.push(p.msg);
    }

    checkEnd() {
      if (this.done()) { this.status = 'win'; return true; }
      if (this.party <= 0) { this.status = 'lose'; this.reason = 'Отряд выбился из сил.'; return true; }
      if (this.moves <= 0) { this.status = 'lose'; this.reason = {flies: 'Ходы закончились, не все светлячки спасены.', ice: 'Ходы закончились, лёд ещё держится.', shadow: 'Ходы закончились, Тень ещё на доске.'}[this.L.goal] || 'Ходы закончились, враг ещё стоит.'; return true; }
      return false;
    }

    /* ----- Слабость и устойчивость врага к цветам рун ----- */
    mult(c) { if (this.armorT > 0 && c !== this.L.weak) return 0; return c === this.L.weak ? R.weakMul : c === this.L.resist ? R.resistMul : 1; }

    /* ----- Умения героев ----- */
    heroDesc(i) {
      const base = this.heroBase(i), L = this.L;
      if (i === L.weak) return base + (i === 0 ? '. Бьёт по слабости врага: урон ×2' : `. Знает слабость врага: +${R.weakHeroHit} урона`);
      return base;
    }

    heroBase(i) {
      const n = this.jeffN(), sem = this.semN();
      if (i === 0) return `${n} ${n < 5 ? 'стрелы' : 'стрел'}: ${n * this.jeffA()} урона врагу, и каждая сносит помеху на доске (котёл, лёд, паутину, Тень)`;
      if (i === 1) return `щит от ${this.nickShield()} ударов врага, на каждый удар Ник бьёт в ответ на ${this.counterDmg()}`;
      if (i === 2) return `чары: ${sem} ${sem < 5 ? 'руны' : 'рун'} цвета слабости врага становятся спецрунами (${sem - 1} ${sem - 1 < 5 ? 'Стрелы' : 'Стрел'} и Печать)`;
      if (i === 3) return `лечит ${this.healAmt()} и выжигает ${this.sk(3) >= 3 ? 'всю Тень' : '4 клетки Тени'}`;
      if (i === 4 && this.run.whisper < 4) return `крадёт ${this.stealN()} хода у врага${this.sk(4) >= 3 ? ', дарит вам +1 ход' : ''} и даёт свободный обмен любых двух рун`;
      if (i === 4 && this.run.whisper >= 7) return 'крадёт 3 хода и даёт свободный обмен, но приносит клетку Тени';
      if (i === 4 && this.run.whisper >= 4) return 'крадёт ход у врага и 20% заряда у Джессики, даёт свободный обмен';
      return DATA.heroes[i].desc;
    }

    // Раны: каждые 20% потерянного здоровья выводят из строя одного героя, сильных раньше (R.woundOrder).
    // Джессики в списке нет: лечить можно всегда, и лечение возвращает остальных.
    woundedN() { return R.woundOrder ? Math.min(R.woundOrder.length, Math.floor((1 - Math.max(0, this.party) / this.maxP) * 5 + 1e-9)) : 0; }
    wounded(i) { return this.L.heroes !== false && !!R.woundOrder && R.woundOrder.slice(0, this.woundedN()).includes(i); }
    // Здоровье, при котором герой вернётся в строй.
    woundHeal(i) { return Math.floor(this.maxP * (1 - (R.woundOrder.indexOf(i) + 1) * 0.2) + 1e-9) + 1; }

    useHero(i) {
      if (this.wounded(i)) return null;
      if (this.status !== 'play' || this.charge[i] < this.need(i) || this.L.heroes === false) return null;
      this.charge[i] = 0;
      if (!this.cnt.heroes.includes(i)) this.cnt.heroes.push(i);
      const msgs = [], steps = [], hits = [];
      if (i === 0) {
        // Джеф — меткий стрелок: каждая стрела бьёт врага и сносит одну помеху на доске
        // (котёл, сердце, мину, лёд, валун, паутину, корни, Тень).
        const n = this.jeffN(); const a = this.jeffA() * this.mult(0) * (this.vulnT > 0 ? R.vulnMul : 1); for (let k = 0; k < n; k++) { this.foeHp -= a; hits.push(a); }
        const targets = this.jeffTargets(n);
        msgs.push(`Джеф: «${n} стрел — ни одной мимо.» <em>${n * a} урона${this.L.weak === 0 ? ', бьёт по слабости' : ''}${targets.length ? ', стрелы сносят помехи' : ''}.</em>`);
        if (targets.length) { this.fx = targets.map(([x, y]) => ({sp: 'jeff', x, y, c: 0})); steps.push(...this.resolve(targets, null, msgs), ...this.resolve(null, null, msgs)); }
      }
      if (i === 1) { const sh = this.nickShield(); this.shield += sh; if (this.has('shoulder')) this.charge[4] += Math.ceil(this.need(4) / 2); msgs.push(`Ник поднимает щит: <em>${sh} удара врага отражены, и каждый раз Ник бьёт в ответ на ${this.counterDmg()}.</em>`); }
      if (i === 2) {
        // Сем — волшебник: зачаровывает руны цвета слабости врага в спецруны (две Стрелы и Печать).
        const made = this.enchant(this.semN());
        steps.push({pop: [], convert: true, ...this.snapshot()});
        msgs.push(`Сем: «Мяу. То есть — чары!» <em>${made} руны ${this.L.weak != null ? 'цвета слабости ' : ''}стали спецрунами.</em> Соберите их в ряд.`);
      }
      if (i === 3) {
        this.party = Math.min(this.maxP, this.party + this.healAmt());
        let n = 0; const nMax = this.burnN();
        for (let y = 0; y < this.H && n < nMax; y++) for (let x = 0; x < this.W && n < nMax; x++) if (this.shadow[y][x]) { this.shadow[y][x] = false; n++; }
        steps.push({pop: [], ...this.snapshot()});
        msgs.push(`Джессика лечит отряд и выжигает ${n} клетки Тени.`);
      }
      if (i === 4) {
        this.free = true;
        if (this.run.whisper >= 7) { this.timer += 3; this.addShadow(); steps.push({pop: [], ...this.snapshot()}); msgs.push('Чарльз крадёт 3 хода. Его глаза темнеют, и <em>рядом проступает Тень</em>.'); }
        else if (this.run.whisper >= 4) { this.timer += 1; this.charge[3] = Math.max(0, this.charge[3] - Math.ceil(this.need(3) * 0.2)); msgs.push('Чарльз молча крадёт ход у врага <em>и часть силы у Джессики</em>.'); }
        else { const st = this.stealN(); this.timer += st; if (this.sk(4) >= 3) this.moves += 1; msgs.push(`Чарльз украл у врага ${st} хода${this.sk(4) >= 3 ? ' и подарил вам ещё один' : ''}. <em>Следующий обмен: любые две руны</em>, даже не соседние.`); }
      }
      this.phaseCheck(msgs);
      if (i === this.L.weak && i !== 0) { this.foeHp -= R.weakHeroHit; hits.push(R.weakHeroHit); msgs.push(`${DATA.heroes[i].name} знает слабость врага: <em>+${R.weakHeroHit} урона.</em>`); }
      this.checkEnd();
      return {steps, msgs, hits};
    }

    // Цели стрел Джеффа: сначала котлы, сердца и мины, потом лёд, валуны, корни, кости и паутина, потом Тень.
    jeffTargets(n) {
      const out = [], used = new Set(), all = [];
      this.eachTile((t, x, y) => all.push([x, y]));
      const pick = f => { const c = all.filter(([x, y]) => !used.has(x + ',' + y) && f(this.board[y][x], x, y)); return c.length ? this.rand.pick(c) : null; };
      const tiers = [t => t && (t.pot || t.heart || t.mine), (t, x, y) => t && (t.ice || t.rock || t.root || t.bone) || this.web[y][x], (t, x, y) => this.shadow[y][x]];
      for (const f of tiers) while (out.length < n) { const c = pick(f); if (!c) break; used.add(c[0] + ',' + c[1]); out.push(c); }
      return out;
    }
    // Чары Сема: n простых рун цвета слабости (если их мало — любого цвета) становятся спецрунами.
    enchant(n) {
      const free = [];
      this.eachTile((t, x, y) => { if (t && !t.sp && t.c >= 0 && !this.obj(t) && !this.fixed(x, y) && !this.shadow[y][x] && !this.web[y][x] && !t.mine) free.push([x, y]); });
      const weak = free.filter(([x, y]) => this.board[y][x].c === this.L.weak), rest = free.filter(([x, y]) => this.board[y][x].c !== this.L.weak);
      const pool = [...this.rand.shuffle(weak), ...this.rand.shuffle(rest)].slice(0, n);
      pool.forEach(([x, y], k) => { this.board[y][x].sp = k === n - 1 ? 'bomb' : k % 2 ? 'col' : 'row'; });
      return pool.length;
    }
    // Контрудар Ника, когда щит держит удар: ×2 по слабости Камня, ×½ по устойчивости, 0 в броне.
    counterDmg() { return Math.round((this.sk(1) >= 1 ? 30 : R.nickCounter) * this.mult(1)); }

    relicSpent() { return R.relicPerFight > 0 && this.cnt.relic >= R.relicPerFight; }

    useRelic() {
      const msgs0 = [];
      if (this.status !== 'play' || this.relic < 100 || this.L.relic === false || this.relicSpent()) return null;
      this.relic = 0; this.cnt.relic++;
      const d = R.relicDamage, msgs = msgs0;
      if (this.cfg.relic === 'health') { this.party -= R.relicHealthCost; msgs.push(`Реликвия вспыхивает: <em>${d} урона</em>, вся Тень выжжена. Отряд платит ${R.relicHealthCost} здоровья.`); }
      else { this.run.whisper = Math.min(10, this.run.whisper + 1); msgs.push(`Реликвия вспыхивает: <em>${d} урона</em>, вся Тень выжжена. Шёпот Тени растёт до ${this.run.whisper}.`); }
      if (this.relicSpent()) msgs.push('Реликвия угасает до следующего боя.');
      this.shadow.forEach(r => r.fill(false));
      this.foeHp -= d;
      this.phaseCheck(msgs);
      this.checkEnd();
      return {steps: [{pop: [], ...this.snapshot()}], msgs, hits: [d]};
    }

    /* ----- Бустеры ----- */
    canBoost(id) {
      const b = DATA.boosters.find(x => x.id === id);
      return this.status === 'play' && this.L.boosters !== false && (this.run.boost[id] || 0) > 0 && id !== 'breath' && (!b.pre || this.fresh);
    }

    useBooster(id) {
      if (!this.canBoost(id) || id === 'hammer') return null;
      this.run.boost[id]--;
      const msgs = [];
      if (id === 'torch') { this.placeSpecial(this.rand.pick(['row', 'col', 'bomb'])); this.placeSpecial(this.rand.pick(['row', 'col', 'bomb'])); msgs.push('Факел освещает доску: <em>две спецруны.</em>'); }
      if (id === 'banner') { let i = 0; this.charge.forEach((c, k) => { if (c / this.need(k) < this.charge[i] / this.need(i)) i = k; }); this.charge[i] = this.need(i); msgs.push(`Знамя поднято: <em>${DATA.heroes[i].name} готов к бою.</em>`); }
      if (id === 'elixir') { this.moves += 5; msgs.push('Эликсир: <em>+5 ходов.</em>'); }
      if (id === 'staff') { this.shuffle(); msgs.push('Посох ветра перемешал руны.'); }
      return {steps: [{pop: [], ...this.snapshot()}], msgs};
    }

    hammer(c) {
      if (!this.canBoost('hammer')) return null;
      const [x, y] = c;
      this.run.boost.hammer--;
      const msgs = [];
      if (this.shadow[y][x]) { this.shadow[y][x] = false; msgs.push('Молот гнома раскалывает Тень.'); this.checkEnd(); return {steps: [{pop: [], ...this.snapshot()}], msgs}; }
      const steps = [...this.resolve([c], null, msgs), ...this.resolve(null, null, msgs)];
      this.checkEnd();
      return {steps, msgs};
    }

    // Честные «+5 ходов»: только когда ходы кончились, отряд жив и до победы рукой подать. Один раз за бой.
    nearWin() {
      if (this.status !== 'lose' || this.moves > 0 || this.party <= 0 || this.extraUsed) return false;
      return this.L.goal === 'flies' ? this.goalLeft() <= 1 : this.L.goal ? this.goalLeft() <= 2 : this.foeHp <= this.foeMax * R.nearWinPct;
    }
    extraMoves() {
      if (!this.nearWin()) return false;
      this.extraUsed = true; this.moves += R.nearWinMoves; this.status = 'play'; this.reason = '';
      return true;
    }
    // Скрытая помощь после поражений подряд: готовая Стрела на доске и герой цвета слабости заряжен наполовину.
    giveHelp() {
      this.placeSpecial(this.rand.pick(['row', 'col']));
      if (this.L.heroes !== false) { const i = this.L.weak != null ? this.L.weak : 3; this.charge[i] = Math.max(this.charge[i], Math.ceil(this.need(i) * R.helpCharge)); }
      this.helped = true;
    }
    // Финал: Медь за оставшиеся ходы.
    finaleEmbers() { return this.status === 'win' ? Math.round(Math.min(R.finaleMax, Math.ceil(Math.max(0, this.moves) * R.finalePerMove)) * (this.sk(4) >= 2 ? 1.5 : 1)) : 0; }

    secondWind() {
      if (this.status !== 'lose') return false;
      this.moves = Math.max(0, this.moves) + 5;
      this.party = Math.min(this.maxP, Math.max(0, this.party) + 30);
      this.status = 'play'; this.reason = '';
      return true;
    }
  }

  /* ---------- Bot: жадный бот для автотеста баланса ---------- */
  const Bot = {
    scoreSwap(b, a, c) {
      const [x1, y1] = a, [x2, y2] = c;
      const t1 = b.board[y1][x1], t2 = b.board[y2][x2];
      if ((t1.sp === 'falcon' || t2.sp === 'falcon') && (b.spMode !== 'cc' || (t1.sp && t2.sp))) return 26 + (t1.sp && t2.sp ? 14 : 0);
      if (t1.sp && t2.sp) return 40;
      if (MOVABLE(t1.sp) || MOVABLE(t2.sp)) { if (b.spMode !== 'cc') return b.spMode === 'dir' && t1.sp !== 'bomb' && t2.sp !== 'bomb' ? 12 : 18; }
      if (t1.sp && t2.sp) return 40;
      if (t1.sp === 'star' || t2.sp === 'star') return 30;
      b.swapRaw(x1, y1, x2, y2);
      const runs = b.findRuns();
      let s = 0;
      if (runs.length) {
        const cells = new Set();
        runs.forEach(r => { r.cells.forEach(([x, y]) => cells.add(x + ',' + y)); s += r.cells.length >= 5 ? 14 : r.cells.length === 4 ? 6 : 0; });
        s += cells.size;
        if (runs.length > 1) s += 6;
        cells.forEach(k => {
          const [x, y] = k.split(',').map(Number);
          const t = b.board[y][x];
          if (t.sp) s += 8;
          if (b.L.goal === 'ice' && t.ice) s += 4;
          if (t.mine) s += 6 + Math.max(0, 4 - t.mine) * 4;
          if (b.web[y][x]) s += 1;
          s += b.mult(t.c) - 1;
          for (const [dx, dy] of DIRS) if (b.inside(x + dx, y + dy)) {
            const u = b.board[y + dy][x + dx];
            if (b.shadow[y + dy][x + dx] || b.hard(x + dx, y + dy)) s += u && (u.pot || u.heart) ? 5 : 2;
            if ((b.L.goal === 'shadow' && b.shadow[y + dy][x + dx]) || (b.L.goal === 'ice' && u && u.ice)) s += 4;
          }
          // Светлячки: выгодно расчищать под ними столбец.
          if (b.L.goal === 'flies') for (let yy = 0; yy < y; yy++) if (b.board[yy][x] && b.board[yy][x].fly) s += 5;
          s += y / b.H;
        });
      }
      b.swapRaw(x1, y1, x2, y2);
      // Светлячок, которого опустили на клетку ниже, ближе к спасению.
      if (runs.length && b.L.goal === 'flies' && ((t1.fly && y2 > y1) || (t2.fly && y1 > y2))) s += 8;
      return runs.length ? s : 0;
    },

    bestMove(b) {
      let best = null, bestS = 0;
      for (let y = 0; y < b.H; y++) for (let x = 0; x < b.W; x++) for (const [dx, dy] of [[1, 0], [0, 1]]) {
        const a = [x, y], c = [x + dx, y + dy];
        if (b.canSwap(a, c)) continue;
        const s = Bot.scoreSwap(b, a, c);
        if (s > bestS) { bestS = s; best = [a, c]; }
      }
      return best;
    },

    // «Бот-новичок»: так играет обычный человек. Видит совпадения, но не считает выгоду:
    // в трети ходов берёт любое совпадение, иначе одно из трёх лучших. Героев жмёт сразу, Реликвию тоже.
    noviceMove(b, rand) {
      const all = [];
      for (let y = 0; y < b.H; y++) for (let x = 0; x < b.W; x++) for (const [dx, dy] of [[1, 0], [0, 1]]) {
        const a = [x, y], c = [x + dx, y + dy];
        if (b.canSwap(a, c)) continue;
        const s = Bot.scoreSwap(b, a, c);
        if (s > 0) all.push([s, a, c]);
      }
      if (!all.length) return null;
      const r = rand || b.rand;
      if (r() < R.noviceRandom) { const m = all[r.int(all.length)]; return [m[1], m[2]]; }
      all.sort((p, q) => q[0] - p[0]);
      const m = all[r.int(Math.min(3, all.length))]; return [m[1], m[2]];
    },

    // Один бой до конца. useRelic: тратить ли Реликвию.
    playBattle(b, {useRelic = true, novice = false} = {}) {
      let guard = 0;
      while (b.status === 'play' && guard++ < 200) {
        for (let i = 0; i < 5; i++) {
          if (b.charge[i] < b.need(i)) continue;
          // Лечение приберегают, пока отряд цел (кроме уровней, где Джессика нужна против Тени).
          if (i === 3 && b.party > b.maxP * (novice ? 0.8 : 0.7) && b.shadowCount() < (b.L.goal === 'shadow' ? 1 : 4)) continue;
          b.useHero(i);
        }
        if (b.status !== 'play') break;
        if (useRelic && b.relic >= 100) {
          const ok = novice || (b.cfg.relic === 'health' ? b.party > 45 : (b.run.whisper < 3 || b.foeHp > b.foeMax * 0.5));
          if (ok) { b.useRelic(); if (b.status !== 'play') break; }
        }
        const m = novice ? Bot.noviceMove(b) : Bot.bestMove(b);
        if (!m) { b.shuffle(); continue; }
        b.swap(m[0], m[1]);
      }
      return b.status === 'win';
    }
  };

  /* ---------- Симуляции для «Лаборатории» ---------- */
  // Каждый бой отдельно, базовый набор: без Даров, улучшений и бустеров.
  function simulateLevel(cfg, level, n, seed) {
    let wins = 0, movesLeft = 0;
    const rand = Rng(seed);
    for (let i = 0; i < n; i++) {
      const run = {...newRun({}), level};
      const b = new Battle({cfg, run, up: {}, rand});
      if (Bot.playBattle(b)) { wins++; movesLeft += b.moves; }
    }
    return {wins, n, rate: wins / n, avgMovesLeft: wins ? movesLeft / wins : 0};
  }

  // Целые Походы: бот берёт случайный Дар после каждой победы, Шёпот копится.
  function simulateRuns(cfg, n, seed) {
    const rand = Rng(seed), reached = [0, 0, 0, 0, 0];
    let whisper = 0;
    for (let i = 0; i < n; i++) {
      const run = newRun({});
      for (;;) {
        const b = new Battle({cfg, run, up: {}, rand});
        if (!Bot.playBattle(b)) break;
        run.level++;
        if (run.level >= DATA.levels.length) break;
        run.boons.push(rand.pick(boonChoices(run, {}, rand)).id);
      }
      reached[run.level]++; whisper += run.whisper;
    }
    return {n, reached, full: reached[DATA.levels.length] / n, avgWhisper: whisper / n};
  }

  // Ожидаемая сила игрока к уровню: сколько меди он заработал раньше (награды + в среднем R.avgFinale за финал)
  // и какие навыки на неё купил. Покупает самый дешёвый навык, герои по кругу.
  function expectedPower(track, level) {
    let copper = 0;
    for (const c of DATA.chapters) {
      const end = c.id === track ? level : DATA[c.id].length;
      for (let i = 0; i < end; i++) copper += DATA[c.id][i].embers + R.avgFinale;
      if (c.id === track) break;
    }
    const sk = [0, 0, 0, 0, 0], earned = copper;
    for (;;) {
      const i = sk.indexOf(Math.min(...sk)), cost = DATA.skillCost[sk[i]];
      if (cost == null || cost > copper) break;
      copper -= cost; sk[i]++;
    }
    return {earned, sk};
  }

  // Глава: каждый уровень отдельно, без Даров и улучшений.
  // opt.novice — играет «бот-новичок»; opt.only — список уровней (индексы), остальные пропускаем;
  // opt.power — с навыками, которые игрок скорее всего уже купил, и со здоровьем, с которым он приходит с прошлого уровня;
  // opt.sk — навыки задать прямо.
  function simulateChapter(track, n, seed, opt = {}) {
    return DATA[track].map((L, level) => {
      if (opt.only && !opt.only.includes(level)) return null;
      let wins = 0, left = 0, dead = 0, hp = 0, wounds = 0;
      const sk = opt.sk || (opt.power ? expectedPower(track, level).sk : null);
      for (let k = 0; k < n; k++) {
        const run = newRun({}); run.track = track; run.level = level;
        if (opt.power && level > 0) run.partyHp = R.avgStartHp;
        const b = new Battle({cfg: {}, run, up: sk ? {sk} : {}, rand: Rng(seed + level * 1000 + k)});
        if (opt.help) b.giveHelp();
        if (Bot.playBattle(b, {novice: opt.novice})) { wins++; left += b.moves; hp += b.party; }
        else if (b.party <= 0) dead++;
        wounds += (b.woundTurns || 0) / Math.max(1, b.turns);
      }
      return {level: level + 1, name: L.name, rate: wins / n, left: wins ? left / wins : 0, dead: dead / n, hp: wins ? hp / wins : 0, wounds: wounds / n, sk};
    });
  }

  const Core = {Rng, Battle, Bot, newRun, boonChoices, simulateLevel, simulateRuns, simulateChapter, expectedPower, DEFAULT_CFG};
  root.Core = Core;
  if (typeof module !== 'undefined') module.exports = Core;
})(typeof window !== 'undefined' ? window : globalThis);
