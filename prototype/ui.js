/* Отрисовка и ввод. Вся логика в core.js, здесь только показ шагов и кнопки. */
{
const {Battle, Bot, Rng, newRun, boonChoices, simulateLevel, simulateRuns, DEFAULT_CFG} = window.Core;
const D = window.DATA;
const $ = id => document.getElementById(id);
const COL = D.colors.map(c => c.color);
const reduce = matchMedia('(prefers-reduced-motion: reduce)').matches;
const sleep = ms => new Promise(r => setTimeout(r, reduce ? 0 : ms));
const rand = Rng(Date.now());
const QUIPS = {
  combo: ['Ловкач: «Вот это да!»', 'Страж: «Неплохо. Для эльфов.»', 'Волшебник: «Ах, какие искры!»', 'Следопыт: «Держим строй.»'],
  hurt: ['Целительница: «Держитесь, я рядом!»', 'Ловкач: «Ой. Ой-ой.»', 'Страж: «Царапина.»']
};

/* ---------- мета-прогресс: живёт в браузере ---------- */
let META = {embers: 0, up: {}, stats: {runs: 0, levels: 0, best: 0, boosters: 0, bought: 0, relic: 0}, cfg: {}};
try { const m = JSON.parse(localStorage.getItem('tropa-meta') || 'null'); if (m) META = {...META, ...m, stats: {...META.stats, ...m.stats}, cfg: m.cfg || {}}; } catch (e) {}
const saveMeta = () => { try { localStorage.setItem('tropa-meta', JSON.stringify(META)); } catch (e) {} };
const upL = id => META.up[id] || 0;
const cfg = () => ({...DEFAULT_CFG, ...META.cfg});

let run, B, busy = false, sel = null, hammer = false, els = new Map(), runCfg = cfg();
const boardEl = $('board');

/* ---------- отрисовка доски ---------- */
function tileHTML(t) {
  if (t.sp === 'star') return `<div class="st"><svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="5" fill="#fff"/><path d="M12 1v4M12 19v4M1 12h4M19 12h4M4 4l3 3M17 17l3 3M20 4l-3 3M7 17l-3 3" stroke="#fff" stroke-width="2"/></svg></div>`;
  let sp = '';
  // Стрела: направление выбирает свайп, поэтому значок показывает обе оси.
  if (t.sp === 'row' || t.sp === 'col') sp = `<svg class="sp" viewBox="0 0 24 24"><path d="M1.5 12h21M12 1.5v21M4.5 9l-3 3 3 3M19.5 9l3 3-3 3M9 4.5l3-3 3 3M9 19.5l3 3 3-3" stroke="#fff" stroke-width="1.9" fill="none" stroke-linecap="round" stroke-linejoin="round"/></svg>`;
  if (t.sp === 'bomb') sp = `<svg class="sp" viewBox="0 0 24 24"><rect x="2.5" y="2.5" width="19" height="19" rx="5" stroke="#fff" stroke-width="1.8" fill="none" stroke-dasharray="3 2"/><path d="M12 .5v3M12 20.5v3M.5 12h3M20.5 12h3" stroke="#fff" stroke-width="1.8" stroke-linecap="round"/></svg>`;
  if (t.sp === 'falcon') return `<div class="st" style="background:${COL[t.c]}"><svg viewBox="0 0 24 24"><path d="M2 9c3 0 6 1 8 3 1-3 4-6 9-7-1 3-3 5-5 6 3 0 6 1 8 3-4 1-8 1-11 0l-3 5-1-5C5 13 3 11 2 9z" fill="#fff" stroke="#fff" stroke-width="1" stroke-linejoin="round"/></svg><svg class="sp" viewBox="0 0 24 24"><circle cx="12" cy="12" r="10.5" stroke="#fff" stroke-width="1.4" fill="none" stroke-dasharray="2 3"/></svg></div>`;
  const fill = t.c === 2 || t.c === 4 ? '#fff' : 'none';
  const ice = t.ice ? `<div class="ice l${t.ice}"><svg viewBox="0 0 24 24"><path d="M4 6l5 4-2 6M20 5l-6 5 3 7M12 2v6" stroke="#fff" stroke-width=".9" fill="none" opacity="${t.ice > 1 ? .35 : .9}"/></svg></div>` : '';
  return `<div class="st" style="background:${COL[t.c]}"><svg viewBox="0 0 24 24"><path d="${D.colors[t.c].glyph}" stroke="#fff" stroke-width="1.8" stroke-linejoin="round" fill="${fill}" fill-opacity=".85"/></svg>${sp}${ice}</div>`;
}

function render(snap) {
  snap = snap || B.snapshot();
  const {W, H} = B, box = $('tiles'), seen = new Set();
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    const t = snap.board[y][x]; if (!t) continue;
    seen.add(t.id);
    let e = els.get(t.id);
    const key = t.c + ':' + t.sp + ':' + (t.ice || 0);
    if (!e) {
      e = document.createElement('div'); e.className = 'tile';
      e.style.left = (x * 100 / W) + '%';
      e.style.top = ((snap.spawn[t.id] ?? y) * 100 / H) + '%';
      box.appendChild(e); els.set(t.id, e);
      e.offsetHeight;
    }
    if (e.dataset.k !== key) { e.innerHTML = tileHTML(t); e.dataset.k = key; e.classList.toggle('star', t.sp === 'star'); }
    const fromY = e.dataset.y != null ? +e.dataset.y : (snap.spawn[t.id] ?? y);
    // Чем дальше падает руна, тем дольше летит: так каскад читается глазом.
    e.style.setProperty('--fall', (0.16 + 0.055 * Math.max(0, y - fromY)).toFixed(3) + 's');
    e.dataset.y = y; e.dataset.x = x;
    e.style.left = (x * 100 / W) + '%';
    e.style.top = (y * 100 / H) + '%';
    e.classList.toggle('sel', !!sel && sel[0] === x && sel[1] === y);
    e.classList.remove('hintme');
  }
  els.forEach((e, id) => { if (!seen.has(id)) { e.remove(); els.delete(id); } });
  let sh = '';
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) if (snap.shadow[y][x]) sh += `<div style="left:${x * 100 / W}%;top:${y * 100 / H}%"></div>`;
  $('shade').innerHTML = sh;
}

/* ---------- эффекты: осколки, лучи спецрун, трещины льда, тряска ---------- */
// Каждый эффект здесь — заготовка под Unity: см. раздел GDD «Визуальные эффекты и перенос на Unity».
const fxEl = () => $('fx');
function cellPos(x, y) { return {l: (x + 0.5) * 100 / B.W, t: (y + 0.5) * 100 / B.H}; }
function burst(x, y, color, n, kind) {
  if (reduce) return;
  const {l, t} = cellPos(x, y);
  for (let i = 0; i < n; i++) {
    const d = document.createElement('div'); d.className = 'shard' + (kind ? ' ' + kind : '');
    const a = Math.random() * Math.PI * 2, r = 30 + Math.random() * 40;
    d.style.cssText = `left:${l}%;top:${t}%;background:${color};--dx:${Math.cos(a) * r}px;--dy:${Math.sin(a) * r}px;--rot:${Math.random() * 360}deg`;
    fxEl().appendChild(d); setTimeout(() => d.remove(), 650);
  }
}
function beam(f) {
  const d = document.createElement('div'), W = B.W, H = B.H;
  if (f.sp === 'row') { d.className = 'beam h'; d.style.cssText = `top:${f.y * 100 / H}%;height:${100 / H}%`; }
  else if (f.sp === 'col') { d.className = 'beam v'; d.style.cssText = `left:${f.x * 100 / W}%;width:${100 / W}%`; }
  else if (f.sp === 'bomb') { const {l, t} = cellPos(f.x, f.y); d.className = 'ring'; d.style.cssText = `left:${l}%;top:${t}%;width:${300 / W}%`; }
  else if (f.sp === 'falcon') {
    d.className = 'streak';
    const x0 = f.dx > 0 ? f.x : f.dx < 0 ? 0 : f.x - 1, x1 = f.dx > 0 ? W : f.dx < 0 ? f.x + 1 : f.x + 2;
    const y0 = f.dy > 0 ? f.y : f.dy < 0 ? 0 : f.y - 1, y1 = f.dy > 0 ? H : f.dy < 0 ? f.y + 1 : f.y + 2;
    d.style.cssText = `left:${Math.max(0, x0) * 100 / W}%;top:${Math.max(0, y0) * 100 / H}%;width:${(Math.min(W, x1) - Math.max(0, x0)) * 100 / W}%;height:${(Math.min(H, y1) - Math.max(0, y0)) * 100 / H}%;--dir:${f.dx ? (f.dx > 0 ? 'to right' : 'to left') : (f.dy > 0 ? 'to bottom' : 'to top')}`;
  }
  else if (f.sp === 'star') { d.className = 'flash'; }
  else return;
  fxEl().appendChild(d); setTimeout(() => d.remove(), 600);
}
function shake(strength) {
  if (reduce) return;
  boardEl.classList.remove('shake', 'shake2'); boardEl.offsetWidth;
  boardEl.classList.add(strength > 1 ? 'shake2' : 'shake');
}

async function play(steps) {
  for (const s of steps) {
    if (s.pop.length || (s.cracked && s.cracked.length)) {
      (s.fx || []).forEach(beam);
      s.pop.forEach(id => {
        const e = els.get(id); if (!e) return;
        e.classList.add('pop');
        const c = +e.dataset.k.split(':')[0];
        burst(+e.dataset.x, +e.dataset.y, COL[c], s.pop.length > 12 ? 2 : 4);
      });
      (s.cracked || []).forEach(c => { burst(c.x, c.y, '#d8f3ff', 7, 'frost'); const e = [...els.values()].find(el => +el.dataset.x === c.x && +el.dataset.y === c.y); e?.classList.add('crack'); setTimeout(() => e?.classList.remove('crack'), 300); });
      const big = (s.fx || []).some(f => f.sp === 'star' || f.sp === 'falcon' || f.sp === 'bomb') || s.cascade >= 3;
      if (big) shake(s.cascade >= 4 || (s.fx || []).some(f => f.sp === 'star') ? 2 : 1);
      await sleep(s.fx && s.fx.length ? 260 : 200);
    }
    render(s);
    if (s.dmg > 0) hitFoe(s.dmg, s.wk);
    ui();
    await sleep(s.pop.length ? 230 : 160);
  }
}

function hitFoe(d, wk) {
  const f = $('foe'); f.classList.remove('hit'); f.offsetWidth; f.classList.add('hit');
  // Урон по слабости показываем цветом слабой руны, чтобы связь цвета и урона была видна сразу.
  if (wk >= 1) floatText(`-${Math.round(d)} ×2!`, COL[B.L.weak], true);
  else floatText('-' + Math.round(d));
}

function floatText(txt, color, big) {
  const f = document.createElement('div'); f.className = 'float' + (big ? ' big' : ''); f.textContent = txt; f.style.color = color || '#fff';
  f.style.left = (30 + rand.int(40)) + '%'; f.style.top = '30%';
  boardEl.appendChild(f); setTimeout(() => f.remove(), 900);
}

function say(html) { $('log').innerHTML = html; }
function sayAll(msgs, fallback) { if (msgs && msgs.length) say(msgs.join(' ')); else if (fallback) say(fallback); }

/* ---------- панель состояния ---------- */
function ui() {
  const L = B.L;
  $('foeHp').style.width = Math.max(0, B.foeHp / B.foeMax * 100) + '%';
  $('foeHpTxt').textContent = `${Math.max(0, Math.ceil(B.foeHp))} / ${B.foeMax}`;
  $('foeTimer').textContent = B.timer <= 1 ? 'ударит после хода' : `удар через ${B.timer}`;
  $('partyHp').style.width = Math.max(0, B.party / B.maxP * 100) + '%';
  $('partyTxt').innerHTML = `<b>${Math.max(0, Math.round(B.party))}</b>`;
  $('shieldTxt').textContent = B.shield ? `Щит ×${B.shield}` : '';
  $('moves').textContent = B.moves;
  boardEl.classList.toggle('w3', run.whisper >= 3); boardEl.classList.toggle('w6', run.whisper >= 6); boardEl.classList.toggle('hammer', hammer);
  $('heroes').innerHTML = D.heroes.map((h, i) => {
    const p = Math.min(100, B.charge[i] / B.need(i) * 100), ready = p >= 100;
    const tag = i === B.L.weak ? '<i class="tag weak">×2</i>' : i === B.L.resist ? '<i class="tag res">×½</i>' : '';
    return `<button class="hero${ready ? ' ready' : ''}${i === B.L.weak ? ' isweak' : ''}" data-h="${i}" ${ready && !busy && B.status === 'play' ? '' : 'disabled'} style="--c:${COL[i]};--p:${p}" aria-label="${h.name}: ${B.heroDesc(i)}" title="${B.heroDesc(i)}"><span class="ring"><span><svg viewBox="0 0 24 24"><path d="${D.colors[i].glyph}" stroke="#fff" stroke-width="2" fill="none"/></svg></span></span>${tag}${h.name}</button>`;
  }).join('');
  $('relicBar').style.width = B.relic + '%';
  $('relicTxt').textContent = Math.floor(B.relic) + '%';
  $('relicBtn').disabled = B.relic < 100 || busy || B.status !== 'play';
  $('relicBtn').title = runCfg.relic === 'health' ? 'Цена: 25 здоровья отряда' : 'Цена: +1 Шёпот Тени';
  $('whisper').innerHTML = 'Шёпот Тени ' + Array.from({length: 10}, (_, i) => `<i class="${i < run.whisper ? 'on' : ''}"></i>`).join('');
  $('boost').innerHTML = D.boosters.map(b => {
    const n = run.boost[b.id] || 0, ok = !busy && B.canBoost(b.id);
    return `<button data-b="${b.id}" class="${hammer && b.id === 'hammer' ? 'on' : ''}" ${ok ? '' : 'disabled'} title="${b.desc}">${b.name} <b>${n}</b></button>`;
  }).join('') + `<button class="buy" id="buyBtn" title="В игре: покупка за Самоцветы">+ бустеры</button>`;
  $('boons').innerHTML = run.boons.map(id => { const b = D.boons.find(x => x.id === id); return `<span title="${b.desc}">${b.name}</span>`; }).join('');
  const st = META.stats;
  $('stats').innerHTML = [['Угли памяти', META.embers], ['Походов начато', st.runs], ['Побед в боях', st.levels], ['Лучший Поход, боёв', st.best], ['Бустеров использовано', st.boosters], ['«Покупок» бустеров', st.bought], ['Пробуждений Реликвии', st.relic]].map(([a, b]) => `<span>${a}</span><b>${b}</b>`).join('');
}

/* ---------- бой ---------- */
function startBattle() {
  B = new Battle({cfg: runCfg, run, up: META.up, rand});
  els.forEach(e => e.remove()); els.clear();
  boardEl.style.setProperty('--w', B.W); boardEl.style.setProperty('--h', B.H);
  $('cellbg').innerHTML = '<div></div>'.repeat(B.W * B.H);
  sel = null; hammer = false; $('preview').innerHTML = '';
  const L = B.L;
  $('foeName').textContent = L.name;
  $('foeGoal').innerHTML = goalLine(L);
  $('lvlName').textContent = `Бой ${run.level + 1} из ${D.levels.length}`;
  $('eyeL').setAttribute('fill', L.eye); $('eyeR').setAttribute('fill', L.eye); $('foeBody').setAttribute('fill', L.body);
  say(run.level === 0 ? 'Отряд выходит из Тихого Дола. <em>Соберите три руны в ряд</em>, чтобы ударить.' : `Впереди: <em>${L.name}</em>.` + (run.whisper ? ` Шёпот Тени: ${run.whisper}, Тени на старте больше.` : ''));
  render(); busy = false; ui();
  showGoal();
}

/* ---------- цель боя ---------- */
const rune = c => `<b style="color:${COL[c]}">${D.colors[c].name}</b>`;
function goalLine(L) {
  return `Слабость: ${rune(L.weak)} ×2 · ${D.heroes[L.weak].name}` + (L.resist != null ? ` <span class="rs">Устойчив: ${rune(L.resist)} ×½</span>` : '');
}
function showGoal() {
  const L = B.L, h = D.heroes[L.weak];
  const heroLine = L.weak === 0 || L.weak === 2 ? `умение героя бьёт вдвое сильнее` : `умение героя добавляет ${D.rules.weakHeroHit} урона`;
  const html = `<p class="goal">Снизьте жизни врага (<b>${B.foeMax}</b>) до нуля за <b>${B.moves}</b> ходов, пока отряд жив.</p>
    <p class="goal weakp">Слабость: руны ${rune(L.weak)} бьют <b>×2</b>. Заряжайте героя «${h.name}»: ${heroLine}.</p>
    <p class="goal">Устойчивость: руны ${rune(L.resist)} бьют вдвое слабее.</p>
    ${L.ice ? `<p class="goal small">Лёд: ${L.ice} рун вмёрзли${L.iceLayers > 1 ? ' в толстый лёд (2 слоя)' : ''}. Разбивайте его совпадениями рядом.${L.freeze ? ' Каждый удар врага замораживает ещё руну.' : ''}</p>` : ''}
    <p class="goal small">Враг бьёт на ${L.dmg} раз в ${L.every} хода.${L.boss ? ' Каждый удар приносит Тень.' : ''}</p>`;
  modal(`Бой ${run.level + 1}: ${L.name}`, '', {html}, [], {label: 'В бой', fn: closeModal});
}

function startRun() {
  runCfg = cfg();
  run = newRun(META.up);
  META.stats.runs++; saveMeta();
  startBattle();
}

async function doSwap(a, b) {
  if (busy) return;
  const why = B.canSwap(a, b);
  if (why === 'shadow') { say('Тень сковала эту руну. <em>Соберите совпадение рядом</em>, чтобы её выжечь.'); return; }
  if (why === 'ice') {
    say('Руна вмёрзла в лёд. <em>Соберите совпадение рядом</em> или подведите к ней две руны того же цвета: каждый удар откалывает слой.');
    const [x, y] = B.frozen(...a) ? a : b, e = [...els.values()].find(el => +el.dataset.x === x && +el.dataset.y === y);
    if (e) { e.classList.remove('nope'); e.offsetWidth; e.classList.add('nope'); }
    return;
  }
  if (why) return;
  busy = true; sel = null; $('preview').innerHTML = '';
  const r = B.swap(a, b);
  if (!r.ok) { render(r.swapped); await sleep(180); render(r.back); await sleep(180); busy = false; ui(); return; }
  await play(r.steps);
  const cascades = Math.max(0, ...r.steps.map(s => s.cascade || 0));
  sayAll(r.msgs, cascades >= 3 ? rand.pick(QUIPS.combo) : null);
  if (r.msgs.some(m => m.includes('урона.'))) say(r.msgs.join(' ') + ' ' + rand.pick(QUIPS.hurt));
  after();
}

function after() {
  render();
  if (B.status === 'win') return win();
  if (B.status === 'lose') return lose();
  busy = false; ui();
}

async function act(res) {
  if (!res) return;
  busy = true; ui();
  (res.hits || []).forEach(h => hitFoe(h));
  sayAll(res.msgs);
  await play(res.steps || []);
  after();
}

/* ---------- конец боя, Поход, Убежище ---------- */
function modal(title, stars, text, choices, btn) {
  $('mTitle').textContent = title; $('mStars').textContent = stars || ''; if (text && text.html) $('mText').innerHTML = text.html; else $('mText').textContent = text;
  const box = $('mChoices'); box.innerHTML = '';
  (choices || []).forEach(c => {
    const b = document.createElement('button'); b.innerHTML = c.html; b.disabled = !!c.disabled;
    b.addEventListener('click', c.fn); box.appendChild(b);
  });
  $('mBtn').style.display = btn ? '' : 'none';
  if (btn) { $('mBtn').textContent = btn.label; $('mBtn').onclick = btn.fn; }
  $('modal').classList.add('on');
  (box.querySelector('button:not([disabled])') || $('mBtn')).focus();
}
const closeModal = () => $('modal').classList.remove('on');

function win() {
  busy = true; hammer = false; ui();
  const L = B.L, e = L.embers;
  const stars = B.moves >= L.moves * 0.3 ? 3 : B.moves >= L.moves * 0.12 ? 2 : 1;
  run.runEmbers += e; META.embers += e; META.stats.levels++; META.stats.best = Math.max(META.stats.best, run.level + 1); saveMeta();
  const starTxt = '★'.repeat(stars) + '☆'.repeat(3 - stars);
  if (run.level === D.levels.length - 1) {
    return modal('Поход пройден', starTxt, `${L.name} повержен. +${e} Углей памяти, за весь Поход ${run.runEmbers}. Отряд возвращается в Убежище, отдых сбрасывает Шёпот Тени (был ${run.whisper}).`, [], {label: 'В Убежище', fn: shelter});
  }
  modal('Победа', starTxt, `${L.name} повержен. +${e} Углей памяти. Выберите Дар: он действует до конца Похода.`,
    boonChoices(run, META.up, rand).map(b => ({html: `<b>${b.name}</b>${b.desc}`, fn: () => { run.boons.push(b.id); run.level++; closeModal(); startBattle(); }})), null);
}

function lose() {
  busy = true; hammer = false; ui();
  const n = run.boost.breath || 0;
  const breath = () => { run.boost.breath--; META.stats.boosters++; saveMeta(); B.secondWind(); say('Второе дыхание: <em>+5 ходов и +30 здоровья.</em> Бой продолжается.'); closeModal(); busy = false; ui(); };
  modal('Отряд дрогнул', '', B.reason + ' Можно продолжить бой Вторым дыханием или закончить Поход: Угли памяти останутся.', [
    n > 0 ? {html: `<b>Второе дыхание (есть ${n})</b>+5 ходов и +30 здоровья, бой продолжается`, fn: breath}
          : {html: '<b>Купить Второе дыхание</b>в игре за Самоцветы или рекламу, здесь бесплатно', fn: () => { run.boost.breath = 1; META.stats.bought++; breath(); }}
  ], {label: 'Закончить Поход', fn: endRun});
}

function endRun() {
  META.embers += D.rules.runConsolationEmbers; saveMeta();
  modal('Поход окончен', '', `Отряд возвращается в Убежище. Угли за Поход: ${run.runEmbers} и ещё ${D.rules.runConsolationEmbers} за смелость. Дары сгорают, улучшения остаются.`, [], {label: 'В Убежище', fn: shelter});
}

function shelter() {
  modal('Убежище', '', `Угли памяти: ${META.embers}. Улучшения действуют во всех следующих Походах.`,
    D.upgrades.map(u => {
      const l = upL(u.id), cost = D.upgradeCost[l], max = l >= u.max;
      return {html: `<b>${u.name} ${l}/${u.max}</b>${u.desc}${max ? ' · максимум' : ' · цена ' + cost}`, disabled: max || META.embers < cost,
        fn: () => { META.embers -= cost; META.up[u.id] = l + 1; saveMeta(); shelter(); }};
    }),
    {label: 'Начать новый Поход', fn: () => { closeModal(); startRun(); }});
}

function buyMenu() {
  if (busy) return;
  modal('Лавка бустеров', '', 'В игре бустеры покупаются за Самоцветы. В прототипе они бесплатны, мы только считаем, сколько раз их захотелось взять.',
    D.boosters.map(b => ({html: `<b>+1 ${b.name} (сейчас ${run.boost[b.id] || 0})</b>${b.desc}`, fn: () => { run.boost[b.id] = (run.boost[b.id] || 0) + 1; META.stats.bought++; saveMeta(); buyMenu(); ui(); }})),
    {label: 'Готово', fn: () => { closeModal(); ui(); }});
}

/* ---------- лаборатория ---------- */
function renderVariants() {
  const c = cfg();
  $('variants').innerHTML = D.variants.map(v => `<label>${v.name}<select data-v="${v.id}">${v.options.map(o => `<option value="${o.v}" ${String(c[v.id]) === String(o.v) ? 'selected' : ''}>${o.label}${o === v.options[0] ? ' (база)' : ''}</option>`).join('')}</select></label>`).join('');
}

$('variants').addEventListener('change', e => {
  const s = e.target.closest('select'); if (!s) return;
  const v = D.variants.find(x => x.id === s.dataset.v), o = v.options.find(x => String(x.v) === s.value);
  META.cfg[v.id] = o.v; saveMeta();
  $('simRes').innerHTML = '<p class="small">Правила изменены. Прогоните бота или начните новый Поход.</p>';
});

$('labRun').addEventListener('click', () => { if (!busy) startRun(); });

$('simBtn').addEventListener('click', async () => {
  const btn = $('simBtn'), out = $('simRes'), c = cfg(), N = 100, CH = 10;
  btn.disabled = true;
  const rows = [];
  const draw = (extra) => {
    out.innerHTML = rows.map(r => `<div class="r"><span>${r.label}</span><div class="track"><i class="${r.rate < 0.6 ? 'low' : ''}" style="width:${r.rate * 100}%"></i><s></s></div><b>${Math.round(r.rate * 100)}%</b></div>`).join('') + (extra || '');
  };
  for (let l = 0; l < D.levels.length; l++) {
    let wins = 0, done = 0;
    rows.push({label: `Бой ${l + 1}`, rate: 0});
    while (done < N) {
      const r = simulateLevel(c, l, CH, Date.now() + done + l * 1000);
      wins += r.wins; done += CH;
      rows[l].rate = wins / done;
      draw(`<p class="small">Бот играет бой ${l + 1}: ${done} из ${N}…</p>`);
      await new Promise(r => setTimeout(r, 0));
    }
  }
  draw('<p class="small">Считаю целые Походы…</p>');
  await new Promise(r => setTimeout(r, 0));
  const runs = simulateRuns(c, N, Date.now());
  rows.push({label: 'Весь Поход', rate: runs.full});
  draw(`<p class="small">Золотая черта — цель 60%. Весь Поход бот проходит со случайными Дарами, средний Шёпот к концу: ${runs.avgWhisper.toFixed(1)}. Живой игрок с улучшениями и бустерами справится лучше.</p>`);
  btn.disabled = false;
});

/* ---------- ввод ---------- */
/* ---------- превью спецрун: куда и что ударит ---------- */
const TIPS = {
  row: 'Стрела: сдвиньте <em>влево или вправо</em>, и она очистит ряд; <em>вверх или вниз</em> — столбец.',
  col: 'Стрела: сдвиньте <em>влево или вправо</em>, и она очистит ряд; <em>вверх или вниз</em> — столбец.',
  bomb: 'Печать: сдвиньте в любую сторону, и она <em>взорвётся 3×3</em> на новом месте.',
  falcon: 'Сокол: сдвиньте в любую сторону, и он <em>полетит туда до края</em>, сметая полосу шириной 3.',
  star: 'Звёздный Свет: поменяйте с любой руной, и он <em>уберёт все руны её цвета</em>.'
};
const ARROWS = {'1,0': '→', '-1,0': '←', '0,1': '↓', '0,-1': '↑'};
// Клетки, которые заденет сдвиг спецруны из (x,y) в сторону (dx,dy). Без комбо: только сама спецруна.
function previewCells(x, y, dx, dy) {
  const t = B.board[y][x], nx = x + dx, ny = y + dy, out = [];
  if (!t || !B.inside(nx, ny)) return out;
  if (t.sp === 'row' || t.sp === 'col') { if (dx) for (let i = 0; i < B.W; i++) out.push([i, ny]); else for (let i = 0; i < B.H; i++) out.push([nx, i]); }
  if (t.sp === 'bomb') for (let a = -1; a <= 1; a++) for (let b = -1; b <= 1; b++) if (B.inside(nx + a, ny + b)) out.push([nx + a, ny + b]);
  if (t.sp === 'falcon') out.push(...B.ray(nx, ny, dx, dy));
  if (t.sp === 'star') { const c = B.board[ny][nx].c; B.eachTile((u, xx, yy) => { if (u.c === c) out.push([xx, yy]); }); }
  return out;
}
function showPreview(dir) {
  const box = $('preview'); box.innerHTML = '';
  if (!sel || busy) return;
  const [x, y] = sel, t = B.board[y][x];
  if (!t || !t.sp || t.sp === 'used') return;
  const pct = (cx, cy) => `left:${cx * 100 / B.W}%;top:${cy * 100 / B.H}%`;
  let html = '';
  // Без направления (касание на телефоне) показываем все варианты бледно, с направлением — ярко.
  const seen = new Set(), dirs = dir ? [dir] : [[1, 0], [-1, 0], [0, 1], [0, -1]];
  dirs.forEach(([dx, dy]) => previewCells(x, y, dx, dy).forEach(([cx, cy]) => {
    const k = cx + ',' + cy; if (seen.has(k)) return; seen.add(k);
    html += `<div class="pv${dir ? '' : ' faint'}" style="${pct(cx, cy)}"></div>`;
  }));
  for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) {
    const nx = x + dx, ny = y + dy;
    if (!B.inside(nx, ny) || B.shadow[ny][nx]) continue;
    const on = dir && dir[0] === dx && dir[1] === dy;
    html += `<div class="pa${on ? ' on' : ''}" style="${pct(nx, ny)}"><b>${ARROWS[dx + ',' + dy]}</b></div>`;
  }
  box.innerHTML = html;
}
boardEl.addEventListener('pointermove', e => {
  if (!sel || down || busy) return;
  const c = cellAt(e); if (!c) return;
  const dx = c[0] - sel[0], dy = c[1] - sel[1];
  showPreview(Math.abs(dx) + Math.abs(dy) === 1 ? [dx, dy] : null);
});
boardEl.addEventListener('pointerleave', () => { if (sel) showPreview(null); });

let down = null;
function cellAt(e) {
  const r = boardEl.getBoundingClientRect();
  const x = Math.floor((e.clientX - r.left) / r.width * B.W), y = Math.floor((e.clientY - r.top) / r.height * B.H);
  return x >= 0 && y >= 0 && x < B.W && y < B.H ? [x, y] : null;
}
boardEl.addEventListener('pointerdown', e => { const c = cellAt(e); if (c) down = {c, x: e.clientX, y: e.clientY, moved: false}; });
boardEl.addEventListener('pointermove', e => {
  if (!down || down.moved || busy || hammer) return;
  const dx = e.clientX - down.x, dy = e.clientY - down.y;
  if (Math.hypot(dx, dy) < 18) return;
  down.moved = true;
  const [x, y] = down.c;
  doSwap(down.c, Math.abs(dx) > Math.abs(dy) ? [x + Math.sign(dx), y] : [x, y + Math.sign(dy)]);
});
addEventListener('pointerup', () => {
  if (!down) return;
  const d = down; down = null;
  if (d.moved || busy) return;
  const c = d.c;
  if (hammer) { hammer = false; META.stats.boosters++; saveMeta(); act(B.hammer(c)); return; }
  if (sel && (sel[0] !== c[0] || sel[1] !== c[1])) {
    const s = sel, adj = Math.abs(s[0] - c[0]) + Math.abs(s[1] - c[1]) === 1;
    if (adj || B.free) { doSwap(s, c); return; }
  }
  sel = sel && sel[0] === c[0] && sel[1] === c[1] ? null : c;
  render();
  const t = sel && B.board[sel[1]][sel[0]];
  if (t && TIPS[t.sp]) say(TIPS[t.sp] + ' Наведите на стрелку рядом, чтобы увидеть, что она заденет.');
  showPreview(null);
});
$('heroes').addEventListener('click', e => { const b = e.target.closest('[data-h]'); if (b && !busy) act(B.useHero(+b.dataset.h)); });
$('relicBtn').addEventListener('click', () => {
  if (busy) return;
  const r = B.useRelic();
  if (r) { META.stats.relic++; saveMeta(); }
  act(r);
});
$('boost').addEventListener('click', e => {
  if (e.target.closest('#buyBtn')) return buyMenu();
  const b = e.target.closest('[data-b]'); if (!b || busy) return;
  if (b.dataset.b === 'hammer') { hammer = !hammer; say(hammer ? 'Молот готов: <em>нажмите на руну или клетку Тени.</em>' : 'Молот убран.'); ui(); return; }
  const r = B.useBooster(b.dataset.b);
  if (r) { META.stats.boosters++; saveMeta(); }
  act(r);
});
$('hintBtn').addEventListener('click', () => {
  if (busy || B.status !== 'play') return;
  const m = Bot.bestMove(B);
  if (!m) return;
  m.forEach(([x, y]) => els.get(B.board[y][x].id)?.classList.add('hintme'));
  say('Бот сходил бы так: <em>подсвеченные руны</em>.');
});

$('roster').innerHTML = D.heroes.map((h, i) => `<p><b style="color:${COL[i]}">${h.name}</b> · руна «${D.colors[h.color].name}» · ${h.desc}</p>`).join('');
renderVariants();

/* ---------- запуск и сохранение при обновлении страницы ---------- */
const boot = d => {
  if (d && d.run) { run = d.run; runCfg = {...DEFAULT_CFG, ...d.cfg}; startBattle(); }
  else startRun();
};
window.claude?.hot?.snapshot?.(() => ({run, cfg: runCfg}));
window.claude?.hot?.ready ? window.claude.hot.ready(boot) : boot(window.claude?.hot?.data ?? {});
}
