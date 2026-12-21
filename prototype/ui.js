/* Отрисовка и ввод. Вся логика в core.js, здесь только показ шагов и кнопки. */
{
const {Battle, Bot, Rng, newRun, boonChoices, simulateLevel, simulateRuns, DEFAULT_CFG} = window.Core;
const D = window.DATA;
/* Защита от устаревшего index.html (приложение Claude на iPhone могло закэшировать страницу v25 при новых скриптах):
   один раз перезагружаем страницу в обход кэша, а недостающие элементы и стили добавляем сами. */
if (!document.getElementById('webs') || !document.getElementById('titleScr')) {
  try { if (!sessionStorage.getItem('tropa-reload')) { sessionStorage.setItem('tropa-reload', '1'); fetch('index.html', {cache: 'reload'}).finally(() => location.reload()); } } catch (e) {}
  if (!document.getElementById('webs')) { const w = document.createElement('div'); w.className = 'webs'; w.id = 'webs';
  const sh = document.getElementById('shade'); if (sh) sh.after(w); else document.getElementById('board').appendChild(w); }
  const st = document.createElement('style');
  st.textContent = '.webs{position:absolute;inset:0;pointer-events:none;z-index:3}.webs div{position:absolute;width:calc(100%/var(--w));height:calc(100%/var(--h));border:2px dashed #f2f2f2aa;border-radius:6px;box-sizing:border-box}.root{position:absolute;inset:0;pointer-events:none}.root svg{position:absolute;inset:0;width:100%!important;height:100%!important}.tile svg.obj{position:absolute;inset:3%;width:94%;height:94%}.finale{position:absolute;left:50%;top:-6px;transform:translateX(-50%);white-space:nowrap;background:#2a1a08e6;border:1px solid #e2b23a;color:#ffe7a8;border-radius:999px;padding:3px 10px;font-size:13px;font-weight:700;z-index:6}.logt{width:100%;border-collapse:collapse;font-size:13px}.logt td,.logt th{padding:5px 6px;text-align:right}.logt td:first-child,.logt th:first-child{text-align:left}';
  document.head.appendChild(st);
}
const $ = id => document.getElementById(id);
const COL = D.colors.map(c => c.color);
const reduce = matchMedia('(prefers-reduced-motion: reduce)').matches;
const SPEED = 0.85; // все паузы и полёты на 15% короче (в index.html длительности CSS уже умножены)
const sleep = ms => new Promise(r => setTimeout(r, reduce ? 0 : ms * SPEED));
const rand = Rng(Date.now());
const QUIPS = {
  combo: ['Чарльз: «Мур-р, вот это да!»', 'Ник: «Неплохо. Для йорков.»', 'Сем: «Ах, какие искры!»', 'Джеф: «Тяв! Держим строй.»'],
  hurt: ['Джессика: «Держитесь, я рядом!»', 'Чарльз: «Ой. Ой-ой. Шерсть дыбом.»', 'Ник: «Царапина.»']
};

/* ---------- мета-прогресс: живёт в браузере ---------- */
let META = {embers: 0, up: {}, stats: {runs: 0, levels: 0, best: 0, boosters: 0, bought: 0, relic: 0}, cfg: {}, mode: 'chapter', ch1: 0, ch1stars: []};
try { const m = JSON.parse(localStorage.getItem('tropa-meta') || 'null'); if (m) META = {...META, ...m, stats: {...META.stats, ...m.stats}, cfg: m.cfg || {}}; } catch (e) {}
// С v13 основа — правила Candy Crush; старые режимы остаются в переключателе для сравнения.
if (META.spBase !== 13) { META.spMode = 'cc'; META.spBase = 13; }
// v29: жёсткая валюта (золото) и навыки героев за медь.
if (META.gems == null) META.gems = D.economy.startGems;
if (!Array.isArray(META.skills)) META.skills = [0, 0, 0, 0, 0];
/* Баланс, изменённый в редакторе (Настройки → Редактор баланса), хранится в META.bal и накладывается на таблицы data.js.
   BAL_BASE — исходные значения из data.js, чтобы редактор показывал, что изменено, и мог всё сбросить. */
const BAL_TRACKS = Object.keys(D).filter(k => /^chapter\d+$/.test(k));
const BAL_FIELDS = ['target', 'hp', 'moves', 'dmg', 'every', 'embers'];
const balSnap = () => JSON.parse(JSON.stringify({
  levels: Object.fromEntries(BAL_TRACKS.map(t => [t, D[t].map(L => Object.fromEntries(BAL_FIELDS.map(f => [f, L[f]])))])),
  economy: D.economy, skillCost: D.skillCost, lives: {livesMax: D.rules.livesMax, lifeRefillMin: D.rules.lifeRefillMin}}));
const BAL_BASE = balSnap();
function applyBal(b) {
  if (!b) return;
  Object.entries(b.levels || {}).forEach(([t, arr]) => (arr || []).forEach((v, i) => { if (D[t] && D[t][i] && v) BAL_FIELDS.forEach(f => { if (typeof v[f] === 'number') D[t][i][f] = v[f]; }); }));
  const e = b.economy, E = D.economy;
  if (e) {
    if (typeof e.startGems === 'number') E.startGems = e.startGems;
    Object.assign(E.price, e.price || {});
    if (Array.isArray(e.packs)) E.packs.splice(0, E.packs.length, ...e.packs);
    if (Array.isArray(e.exchange)) E.exchange.splice(0, E.exchange.length, ...e.exchange);
  }
  if (Array.isArray(b.skillCost)) D.skillCost.splice(0, D.skillCost.length, ...b.skillCost);
  if (b.lives) Object.assign(D.rules, b.lives);
}
// v32: поменялись карты и цели уровней — старые правки уровней из редактора и отметки «карточку уже видел» не подходят.
if (META.v !== 32) { META.v = 32; META.seen = {}; if (META.bal) delete META.bal.levels; }
// Бустеры отряда лежат в запасе между уровнями главы; новые покупают за медь.
if (!META.boost) META.boost = {...D.startBoosters};
try { applyBal(META.bal); } catch (e) { console.warn('bal', e); }
const EC = D.economy, CU = '<i class="cn cu"></i>', AU = '<i class="cn au"></i>';
const saveMeta = () => { try { localStorage.setItem('tropa-meta', JSON.stringify(META)); } catch (e) {} try { walletUI(); } catch (e) {} };
const upL = id => META.up[id] || 0;
const cfg = () => ({...DEFAULT_CFG, ...META.cfg});

let run, B, busy = false, sel = null, hammer = false, els = new Map(), runCfg = cfg();

/* ---------- звук (Kenney, CC0) ----------
   Таблица «событие → файл, громкость» в D.sfx. Web Audio: без задержки, можно менять высоту тона.
   Браузер разрешает звук только после первого касания, поэтому контекст создаётся лениво. */
const SND = (() => {
  let ctx = null, gain = null; const buf = {}, last = {};
  const list = () => Object.values(D.sfx || {}).flatMap(e => e.f);
  function init() {
    if (ctx) return;
    try { ctx = new (window.AudioContext || window.webkitAudioContext)(); gain = ctx.createGain(); gain.connect(ctx.destination); } catch (e) { ctx = null; return; }
    list().forEach(f => fetch('sfx/' + f + '.mp3').then(r => r.arrayBuffer()).then(a => new Promise((ok, no) => ctx.decodeAudioData(a, ok, no))).then(b => { buf[f] = b; }).catch(() => {}));
  }
  function play(name, o = {}) {
    if (META.sound === false || !ctx) return;
    const e = D.sfx && D.sfx[name]; if (!e) return;
    const now = performance.now(); if (now - (last[name] || 0) < (o.gap ?? 45)) return; last[name] = now;
    const f = Array.isArray(e.f) ? e.f[Math.floor(Math.random() * e.f.length)] : e.f, b = buf[f]; if (!b) return;
    if (ctx.state === 'suspended') ctx.resume();
    const src = ctx.createBufferSource(), g = ctx.createGain();
    src.buffer = b; src.playbackRate.value = (o.rate || 1) * (e.rate || 1) * (1 + (Math.random() - .5) * (e.jit ?? .06));
    g.gain.value = (e.v ?? .6) * (o.v ?? 1);
    src.connect(g); g.connect(gain); src.start(ctx.currentTime + (o.delay || 0) / 1000);
  }
  addEventListener('pointerdown', () => { init(); if (ctx && ctx.state === 'suspended') ctx.resume(); }, {capture: true});
  addEventListener('keydown', () => init(), {capture: true});
  return {play, init};
})();
const sfx = (n, o) => SND.play(n, o);
let readyPrev = [];
function checkReady() {
  if (!B || B.L.heroes === false) return;
  const now = [0, 1, 2, 3, 4].map(i => B.charge[i] >= B.need(i));
  if (readyPrev.length && now.some((r, i) => r && !readyPrev[i]) && B.status === 'play') sfx('ready');
  readyPrev = now;
}
const boardEl = $('board');

/* ---------- отрисовка доски ---------- */
/* ---------- руны-самоцветы ----------
   У каждой стихии своя форма (её узнают и без цвета), объём через градиент, блик и резной знак.
   Градиенты gg0..gg4 лежат в скрытом <svg> в index.html. */
const GEM = [
  {shape: 'M24 3C39 10 45 25 24 45C3 25 9 10 24 3Z', mark: 'M24 11V37M24 19l-6-5M24 26l7-5M24 32l-6-4'},                  // Лист: лист-изумруд
  {shape: 'M24 3L42 13.5V34.5L24 45L6 34.5V13.5Z', mark: 'M13 32l7.5-12 5 7 3-4 6.5 9'},                                 // Камень: гранёный шестигранник
  {shape: 'M24 2C31 11 41 18 39 31C37.5 40 31 45.5 24 45.5S10.5 40 9 31C8 23 14 19 17.5 11.5C20 17 22 19 24.5 19.5C23 13 22 8 24 2Z', mark: 'M24 41c-5 0-8-3.5-7.5-8 .4-3.5 3-5 4.5-8 1 3 3.5 4 4 2 3 3 5 5.5 4.5 8.5-.5 3.5-2.5 5.5-5.5 5.5z'}, // Пламя: огненный кристалл
  {shape: 'M24 4A20 20 0 1 1 23.99 4Z', mark: 'M11 22q3.25-4 6.5 0t6.5 0 6.5 0 6.5 0M11 29q3.25-4 6.5 0t6.5 0 6.5 0 6.5 0'}, // Вода: жемчужина
  {shape: 'M24 2.5L30.5 17L46 18.5L34.2 29L37.5 44.5L24 36.5L10.5 44.5L13.8 29L2 18.5L17.5 17Z', mark: 'M24 13l3 7 7.5.7-5.6 5 1.6 7.3L24 29.3 17.5 33l1.6-7.3-5.6-5 7.5-.7z'} // Звезда: звезда-топаз
];
/* Иконки вместо слов: умения героев, бустеры, Стихийный след. */
const ICO = {
  arrow: 'M4 20L20 4M20 4h-6M20 4v6M7 20l-3 0 0-3',
  shield: 'M12 3l7 3v6c0 4-3 7-7 9-4-2-7-5-7-9V6z',
  spark: 'M12 3v5M12 16v5M3 12h5M16 12h5M6 6l3 3M15 15l3 3M18 6l-3 3M9 15l-3 3',
  heart: 'M12 20s-7-4.5-7-10a4 4 0 017-2.5A4 4 0 0119 10c0 5.5-7 10-7 10z',
  hourglass: 'M7 3h10M7 21h10M8 3c0 5 8 5 8 9s-8 4-8 9M16 3c0 5-8 5-8 9s8 4 8 9',
  sword: 'M20 4L9 15M20 4v5M20 4h-5M6.5 12.5l5 5M4 20l3.5-3.5',
  torch: 'M10 21h4l1-9H9zM12 12c-3-2-2-6 0-9 2 3 3 7 0 9',
  banner: 'M6 21V3M6 4h12l-3 4 3 4H6',
  elixir: 'M10 3h4M11 3v5l-5 9a3 3 0 003 4h6a3 3 0 003-4l-5-9V3M7.5 15h9',
  hammer: 'M5 20l8-8M10 6l3-3 7 7-3 3zM13 9l-2 2',
  staff: 'M3 8h11a3 3 0 10-3-3M3 12h15a3 3 0 11-3 3M3 16h8',
  breath: 'M12 20s-7-4.5-7-10a4 4 0 017-2.5A4 4 0 0119 10c0 5.5-7 10-7 10zM12 9v6M9 12h6',
  plus: 'M12 5v14M5 12h14',
  bolt: 'M13 2L4 14h7l-1 8 9-12h-7z',
  ice: 'M12 2v20M3.3 7l17.4 10M20.7 7L3.3 17',
  sun: 'M12 8a4 4 0 100 8 4 4 0 000-8zM12 2v3M12 19v3M2 12h3M19 12h3M5 5l2 2M17 17l2 2M19 5l-2 2M7 17l-2 2'
};
const ico = (k, cls) => `<svg class="ico${cls ? ' ' + cls : ''}" viewBox="0 0 24 24" aria-hidden="true"><path d="${ICO[k]}"/></svg>`;
function gem(c, dim) {
  const g = GEM[c];
  return `<svg class="gem" viewBox="0 0 48 48" aria-hidden="true"><path d="${g.shape}" fill="url(#gg${c})" stroke="url(#gr${c})" stroke-width="1.6" stroke-linejoin="round"/>`
    + `<path d="${g.mark}" fill="${c === 2 || c === 4 ? '#fff5' : 'none'}" stroke="#0005" stroke-width="3.2" stroke-linecap="round" stroke-linejoin="round" transform="translate(0 1)"/>`
    + `<path d="${g.mark}" fill="${c === 2 || c === 4 ? '#ffffff40' : 'none'}" stroke="#ffffffd0" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/>`
    + `<ellipse cx="17" cy="14" rx="7" ry="4" fill="#fff" opacity=".45" transform="rotate(-30 17 14)"/>${dim ? '<path d="' + g.shape + '" fill="#0006"/>' : ''}</svg>`;
}
// Предметы Главы 2: валун, котёл шаманки, кость, светлячок; мина — значок с таймером поверх руны.
const OBJ_SVG = {
  rock: n => `<svg class="obj" viewBox="0 0 48 48"><path d="M8 34 6 22l8-12 14-4 12 6 4 14-6 12-16 4z" fill="url(#rockG)" stroke="#2a2a26" stroke-width="2" stroke-linejoin="round"/><path d="M14 14l6 2 8-4M30 30l6 2M12 28l6 4" stroke="#ffffff30" stroke-width="2" fill="none" stroke-linecap="round"/>${n < 2 ? '<path d="M24 8l-3 10 6 6-5 10 3 8" stroke="#1a1a16" stroke-width="2.2" fill="none" stroke-linejoin="round"/>' : ''}</svg>`,
  pot: n => `<svg class="obj" viewBox="0 0 48 48"><ellipse cx="24" cy="16" rx="16" ry="5" fill="#1d1a14" stroke="#5a4a2a" stroke-width="2"/><ellipse cx="24" cy="16" rx="12" ry="3" fill="#7fe07a"/><circle cx="19" cy="11" r="2.5" fill="#a8f59e"/><circle cx="28" cy="8" r="2" fill="#a8f59e" opacity=".8"/><path d="M8 17c0 14 6 24 16 24s16-10 16-24" fill="#2b2620" stroke="#5a4a2a" stroke-width="2"/><path d="M14 42l-3 4M34 42l3 4" stroke="#5a4a2a" stroke-width="3" stroke-linecap="round"/><g fill="#e2b23a">${Array.from({length: n}, (_, k) => `<circle cx="${18 + k * 6}" cy="30" r="2.2"/>`).join('')}</g></svg>`,
  bone: () => `<svg class="obj" viewBox="0 0 48 48"><circle cx="24" cy="24" r="19" fill="#2a2433" stroke="#6b5a86" stroke-width="2"/><path d="M15 21c0-7 4-11 9-11s9 4 9 11c0 4-2 6-3 7v4H18v-4c-1-1-3-3-3-7z" fill="#e8e2d0" stroke="#3a3326" stroke-width="1.5"/><circle cx="20" cy="22" r="2.6" fill="#2a2433"/><circle cx="28" cy="22" r="2.6" fill="#2a2433"/><path d="M21 32v3M24 32v3M27 32v3" stroke="#3a3326" stroke-width="1.4"/></svg>`,
  heart: n => `<svg class="obj" viewBox="0 0 48 48"><path d="M6 40c6-4 8-10 18-10s12 6 18 10M10 44c4-2 8-2 14-2s10 0 14 2" stroke="#5a3a1c" stroke-width="3" fill="none" stroke-linecap="round"/><path d="M24 40C10 30 6 22 10 14c4-6 11-5 14 1 3-6 10-7 14-1 4 8 0 16-14 26z" fill="#6a3a1c" stroke="#2a1606" stroke-width="2"/><path d="M24 36C14 28 12 22 14 17c3-4 7-3 10 2 3-5 7-6 10-2 2 5 0 11-10 19z" fill="#c46a2a"/><circle cx="24" cy="24" r="4" fill="#ffb347"/><g fill="#e2b23a">${Array.from({length: n}, (_, k) => `<circle cx="${18 + k * 6}" cy="8" r="2"/>`).join('')}</g></svg>`,
  fly: () => `<svg class="obj fly" viewBox="0 0 48 48"><circle cx="24" cy="24" r="18" fill="url(#flyG)"/><ellipse cx="17" cy="19" rx="7" ry="4" fill="#ffffffaa" transform="rotate(-25 17 19)"/><ellipse cx="31" cy="19" rx="7" ry="4" fill="#ffffffaa" transform="rotate(25 31 19)"/><ellipse cx="24" cy="27" rx="4.5" ry="7" fill="#3a3a20"/><ellipse cx="24" cy="31" rx="3.6" ry="3.6" fill="#fff27a"/></svg>`
};
const ROOT_HTML = '<div class="root"><svg viewBox="0 0 48 48"><g stroke="#5a3a1c" stroke-width="4" fill="none" stroke-linecap="round"><path d="M2 14c10 4 14 12 22 12s14-10 22-10"/><path d="M6 46c4-10 10-14 18-16s14 6 18 16"/><path d="M24 26v-24"/></g><g stroke="#8a5a2c" stroke-width="1.6" fill="none" stroke-linecap="round"><path d="M2 14c10 4 14 12 22 12s14-10 22-10"/><path d="M6 46c4-10 10-14 18-16s14 6 18 16"/></g></svg></div>';
const mineHTML = n => `<span class="mine${n <= 2 ? ' hot' : ''}"><svg viewBox="0 0 20 20"><circle cx="9" cy="11" r="7" fill="#1a1a1a" stroke="#ffb347" stroke-width="1.4"/><path d="M13 5l3-3" stroke="#ffb347" stroke-width="1.6"/></svg><b>${n}</b></span>`;
function tileHTML(t) {
  if (t.rock) return `<div class="st objt">${OBJ_SVG.rock(t.rock)}</div>`;
  if (t.pot) return `<div class="st objt">${OBJ_SVG.pot(t.pot)}</div>`;
  if (t.bone) return `<div class="st objt">${OBJ_SVG.bone()}</div>`;
  if (t.fly) return `<div class="st objt">${OBJ_SVG.fly()}</div>`;
  if (t.heart) return `<div class="st objt">${OBJ_SVG.heart(t.heart)}</div>`;
  if (t.root) return tileHTML({...t, root: 0}).replace(/<\/div>$/, ROOT_HTML + '</div>');
  if (t.mine) return tileHTML({...t, mine: 0}).replace(/<\/div>$/, mineHTML(t.mine) + '</div>');
  const ice = t.ice ? `<div class="ice l${t.ice}"><svg viewBox="0 0 24 24"><path d="M4 6l5 4-2 6M20 5l-6 5 3 7M12 2v6" stroke="#fff" stroke-width=".9" fill="none" opacity="${t.ice > 1 ? .35 : .9}"/></svg></div>` : '';
  // Звёздный Свет: радужная сфера с лучами.
  if (t.sp === 'star') return `<div class="st orb"><svg class="gem" viewBox="0 0 48 48"><defs><radialGradient id="orbHi" cx="35%" cy="30%" r="70%"><stop offset="0" stop-color="#fff"/><stop offset=".35" stop-color="#fff0"/></radialGradient></defs><circle cx="24" cy="24" r="17" fill="url(#orbHi)"/><path d="M24 4v8M24 36v8M4 24h8M36 24h8M10 10l5 5M33 33l5 5M38 10l-5 5M15 33l-5 5" stroke="#fff" stroke-width="2.4" stroke-linecap="round"/></svg>${ice}</div>`;
  let sp = '';
  // Стрела: направление выбирает свайп, поэтому стрелы смотрят во все четыре стороны.
  if ((t.sp === 'row' || t.sp === 'col') && META.spMode === 'cc') {
    // В режиме Candy Crush направление зафиксировано: рисуем двойную стрелу по оси.
    const d = t.sp === 'row' ? 'M6 24h36M11 19l-5 5 5 5M37 19l5 5-5 5M6 16h36M6 32h36' : 'M24 6v36M19 11l5-5 5 5M19 37l5 5 5-5M16 6v36M32 6v36';
    sp = `<svg class="sp arrows" viewBox="0 0 48 48"><g stroke-linecap="round" stroke-linejoin="round" fill="none"><path d="${d}" stroke="#1a1405" stroke-width="6"/><path d="${d}" stroke="#ffe9a0" stroke-width="3"/></g></svg>`;
  } else if (t.sp === 'row' || t.sp === 'col') sp = `<svg class="sp arrows" viewBox="0 0 48 48"><g stroke-linecap="round" stroke-linejoin="round" fill="none"><path d="M6 24h36M24 6v36M11 19l-5 5 5 5M37 19l5 5-5 5M19 11l5-5 5 5M19 37l5 5 5-5" stroke="#1a1405" stroke-width="6"/><path d="M6 24h36M24 6v36M11 19l-5 5 5 5M37 19l5 5-5 5M19 11l5-5 5 5M19 37l5 5 5-5" stroke="#ffe9a0" stroke-width="3"/></g><circle cx="24" cy="24" r="4" fill="#ffe9a0" stroke="#1a1405" stroke-width="2"/></svg>`;
  // Печать: каменное кольцо-печать с насечками вокруг самоцвета.
  if (t.sp === 'bomb') sp = `<svg class="sp seal" viewBox="0 0 48 48"><circle cx="24" cy="24" r="21" fill="none" stroke="#1a1405" stroke-width="6"/><circle cx="24" cy="24" r="21" fill="none" stroke="#e2b23a" stroke-width="3.2" stroke-dasharray="6 3.2"/><g fill="#ffe9a0" stroke="#1a1405" stroke-width="1.5"><path d="M24 0l3 5h-6z"/><path d="M24 48l-3-5h6z"/><path d="M0 24l5-3v6z"/><path d="M48 24l-5 3v-6z"/></g></svg>`;
  // Сокол: птица поверх притушенного самоцвета.
  if (t.sp === 'falcon') return `<div class="st">${gem(t.c, true)}<svg class="sp bird2" viewBox="0 0 24 24"><path d="M2 9c3 0 6 1 8 3 1-3 4-6 9-7-1 3-3 5-5 6 3 0 6 1 8 3-4 1-8 1-11 0l-3 5-1-5C5 13 3 11 2 9z" fill="#fff" stroke="#1a1405" stroke-width="1.2" stroke-linejoin="round"/></svg>${ice}</div>`;
  return `<div class="st">${gem(t.c)}${sp}${ice}</div>`;
}

function render(snap) {
  snap = snap || B.snapshot();
  const {W, H} = B, box = $('tiles'), seen = new Set();
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    const t = snap.board[y][x]; if (!t) continue;
    seen.add(t.id);
    let e = els.get(t.id);
    const key = t.c + ':' + t.sp + ':' + (t.ice || 0) + (t.sp === 'row' || t.sp === 'col' ? ':' + (META.spMode === 'cc' ? 'cc' : '') : '') + (t.c < 0 ? ':o' + (t.rock || t.pot || (t.heart ? 'h' + t.heart : t.bone ? 'b' : 'f')) : '') + (t.mine ? ':m' + t.mine : '') + (t.root ? ':r' : '');
    if (!e) {
      e = document.createElement('div'); e.className = 'tile';
      e.style.left = (x * 100 / W) + '%';
      e.style.top = ((snap.spawn[t.id] ?? y) * 100 / H) + '%';
      box.appendChild(e); els.set(t.id, e);
      e.offsetHeight;
    }
    if (e.dataset.k !== key) {
      e.innerHTML = tileHTML(t); e.dataset.k = key; e.classList.toggle('star', t.sp === 'star');
      // Спецруны стоят спокойно: внимание привлекает только подсказка хода после бездействия.
    }
    const fromY = e.dataset.y != null ? +e.dataset.y : (snap.spawn[t.id] ?? y);
    // Чем дальше падает руна, тем дольше летит: так каскад читается глазом.
    e.style.setProperty('--fall', ((0.16 + 0.055 * Math.max(0, y - fromY)) * SPEED).toFixed(3) + 's');
    e.dataset.y = y; e.dataset.x = x; e.dataset.c = t.sp === 'star' ? -1 : t.c;
    e.style.left = (x * 100 / W) + '%';
    e.style.top = (y * 100 / H) + '%';
    e.classList.toggle('sel', !!sel && sel[0] === x && sel[1] === y);
    e.classList.remove('hintme');
  }
  els.forEach((e, id) => { if (!seen.has(id)) { e.remove(); els.delete(id); } });
  let sh = '';
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) if (snap.shadow[y][x]) sh += `<div style="left:${x * 100 / W}%;top:${y * 100 / H}%"></div>`;
  $('shade').innerHTML = sh;
  let wb = '';
  if (snap.web) for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) if (snap.web[y][x]) wb += `<div style="left:${x * 100 / W}%;top:${y * 100 / H}%"></div>`;
  $('webs').innerHTML = wb;
}

/* ---------- эффекты: осколки, лучи спецрун, трещины льда, тряска ---------- */
// Каждый эффект здесь — заготовка под Unity: см. раздел GDD «Визуальные эффекты и перенос на Unity».
const fxEl = () => $('fx');
function cellPos(x, y) { return {l: (x + 0.5) * 100 / B.W, t: (y + 0.5) * 100 / B.H}; }
// Стихии рун: у каждой свои частицы и своё «облачко» при разрушении.
// Лист — листья кружатся и опадают, Камень — камешки и пыль, Пламя — искры летят вверх,
// Вода — капли по дуге и круги, Звезда — мерцающая пыль. Лёд — осколки и иней.
const ELEM = [
  {cls: 'leaf', colors: ['#7fd86a', '#3f8f36', '#b6ea8a'], puff: null},
  {cls: 'pebble', colors: ['#a3a9b1', '#6e737b', '#cfd3d8'], puff: 'dust'},
  {cls: 'ember', colors: ['#ffe17a', '#ff9a3a', '#ff5a2a'], puff: 'glow'},
  {cls: 'drop', colors: ['#9fdcff', '#3f9be0', '#e0f5ff'], puff: 'ripple'},
  {cls: 'spark', colors: ['#fff6c0', '#ffd35a', '#ffffff'], puff: 'twinkle'}
];
const FROST = {cls: 'frost', colors: ['#e6f7ff', '#bfe6ff', '#ffffff'], puff: 'mist'};
const rnd = (a, b) => a + Math.random() * (b - a);
function particle(l, t, el, power) {
  const d = document.createElement('div'), k = el.cls;
  let dx, dy;
  if (k === 'ember') { dx = rnd(-18, 18); dy = rnd(-70, -35) * power; }
  else if (k === 'pebble') { dx = rnd(-40, 40) * power; dy = rnd(-25, 10); }
  else { const a = rnd(0, Math.PI * 2), r = rnd(25, 55) * power; dx = Math.cos(a) * r; dy = Math.sin(a) * r; }
  d.className = 'pt ' + k;
  d.style.cssText = `left:${l}%;top:${t}%;--col:${el.colors[Math.floor(Math.random() * el.colors.length)]};--dx:${dx}px;--dy:${dy}px;--rot:${rnd(-360, 360)}deg;--s:${rnd(.7, 1.3)}`;
  fxEl().appendChild(d); setTimeout(() => d.remove(), 1000);
}
function puff(l, t, el, size) {
  if (!el.puff) return;
  const d = document.createElement('div'); d.className = 'puff ' + el.puff;
  d.style.cssText = `left:${l}%;top:${t}%;width:${(size || 1) * 100 / B.W}%;--col:${el.colors[1]}`;
  fxEl().appendChild(d); setTimeout(() => d.remove(), 800);
}
function elemBurst(x, y, c, n, opt = {}) {
  if (reduce) return;
  const el = c === 'frost' ? FROST : ELEM[c] || ELEM[4], {l, t} = cellPos(x, y);
  for (let i = 0; i < n; i++) particle(l, t, el, opt.power || 1);
  if (!opt.noPuff) puff(l, t, el, opt.size);
}
// Старое имя оставлено для вызовов из других мест.
function burst(x, y, color, n, kind) { elemBurst(x, y, kind === 'frost' ? 'frost' : COL.indexOf(color), n); }
function beam(f) {
  const d = document.createElement('div'), W = B.W, H = B.H, el = ELEM[f.c] || ELEM[4];
  d.style.setProperty('--ec', el.colors[0]); d.style.setProperty('--ec2', el.colors[1]);
  // Вдоль линии удара летят частицы стихии спецруны.
  const trail = cells => { if (!reduce) cells.forEach(([x, y], k) => setTimeout(() => elemBurst(x, y, f.c, 2, {noPuff: true, power: .7}), k * 18)); };
  if ((f.sp === 'row' || f.sp === 'col') && (f.dx || f.dy)) {
    // Стрела, пущенная в одну сторону: луч от клетки до края.
    const path = []; for (let k = 0; B.inside(f.x + f.dx * k, f.y + f.dy * k); k++) path.push([f.x + f.dx * k, f.y + f.dy * k]);
    const x0 = Math.min(f.x, path.at(-1)[0]), x1 = Math.max(f.x, path.at(-1)[0]) + 1, y0 = Math.min(f.y, path.at(-1)[1]), y1 = Math.max(f.y, path.at(-1)[1]) + 1;
    d.className = 'beam part ' + (f.dx ? 'h' : 'v') + ' el' + f.c;
    d.style.cssText += `;left:${x0 * 100 / W}%;top:${y0 * 100 / H}%;width:${(x1 - x0) * 100 / W}%;height:${(y1 - y0) * 100 / H}%;--o:${f.dx > 0 ? 'left' : f.dx < 0 ? 'right' : 'center'} ${f.dy > 0 ? 'top' : f.dy < 0 ? 'bottom' : 'center'}`;
    trail(path);
  }
  else if (f.sp === 'row' || f.sp === 'col') {
    // Луч может застрять в паутине: рисуем только пролетевший отрезок [a..b].
    const h = f.sp === 'row', n = h ? W : H, lo = f.a ?? 0, hi = f.b ?? n - 1, full = lo === 0 && hi === n - 1;
    d.className = 'beam ' + (h ? 'h' : 'v') + (full ? '' : ' part') + ' el' + f.c;
    d.style.cssText += h ? `;top:${f.y * 100 / H}%;height:${100 / H}%;left:${lo * 100 / W}%;width:${(hi - lo + 1) * 100 / W}%` : `;left:${f.x * 100 / W}%;width:${100 / W}%;top:${lo * 100 / H}%;height:${(hi - lo + 1) * 100 / H}%`;
    if (!full) d.style.setProperty('--o', 'center');
    trail(Array.from({length: hi - lo + 1}, (_, k) => h ? [lo + k, f.y] : [f.x, lo + k]).sort((a, b) => h ? Math.abs(a[0] - f.x) - Math.abs(b[0] - f.x) : Math.abs(a[1] - f.y) - Math.abs(b[1] - f.y)));
  }
  else if (f.sp === 'jeff') {
    // Стрела Джеффа: зелёная вспышка в клетке помехи.
    const {l, t} = cellPos(f.x, f.y); d.className = 'shock el0'; d.style.cssText += `;left:${l}%;top:${t}%;width:${140 / W}%`;
    elemBurst(f.x, f.y, 0, 8, {power: 1.2});
  }
  else if (f.sp === 'bomb') {
    const {l, t} = cellPos(f.x, f.y); d.className = 'shock el' + f.c; d.style.cssText += `;left:${l}%;top:${t}%;width:${300 / W}%`;
    if (!reduce) { for (let k = 0; k < 10; k++) particle(l, t, el, 1.6); puff(l, t, el, 3); }
  }
  else if (f.sp === 'falcon' && f.tx != null) {
    // Сокол режима Candy Crush: крест на месте, перелёт к цели, крест у цели.
    const a = cellPos(f.x, f.y), b = cellPos(f.tx, f.ty);
    d.className = 'shock el' + f.c; d.style.cssText += `;left:${a.l}%;top:${a.t}%;width:${300 / W}%`;
    if (!reduce) {
      const bird = document.createElement('div'); bird.className = 'bird';
      const ang = Math.atan2((b.t - a.t) * H, (b.l - a.l) * W) * 180 / Math.PI;
      bird.style.cssText = `left:${a.l}%;top:${a.t}%;--tx:${(b.l - a.l)}cqw;--ty:${(b.t - a.t)}cqh;--r:${ang}deg`;
      bird.innerHTML = '<svg viewBox="0 0 24 24"><path d="M2 9c3 0 6 1 8 3 1-3 4-6 9-7-1 3-3 5-5 6 3 0 6 1 8 3-4 1-8 1-11 0l-3 5-1-5C5 13 3 11 2 9z" fill="#fff"/></svg>';
      fxEl().appendChild(bird); setTimeout(() => bird.remove(), 500);
      setTimeout(() => { const s2 = document.createElement('div'); s2.className = 'shock el' + f.c; s2.style.cssText = `--ec:${el.colors[0]};--ec2:${el.colors[1]};left:${b.l}%;top:${b.t}%;width:${300 / W}%`; fxEl().appendChild(s2); setTimeout(() => s2.remove(), 650); elemBurst(f.tx, f.ty, f.c, 8, {power: 1.3}); }, 380);
    }
  }
  else if (f.sp === 'falcon' && (f.dx || f.dy)) {
    d.className = 'streak el' + f.c;
    const x0 = f.dx > 0 ? f.x : f.dx < 0 ? 0 : f.x - 1, x1 = f.dx > 0 ? W : f.dx < 0 ? f.x + 1 : f.x + 2;
    const y0 = f.dy > 0 ? f.y : f.dy < 0 ? 0 : f.y - 1, y1 = f.dy > 0 ? H : f.dy < 0 ? f.y + 1 : f.y + 2;
    d.style.cssText += `;left:${Math.max(0, x0) * 100 / W}%;top:${Math.max(0, y0) * 100 / H}%;width:${(Math.min(W, x1) - Math.max(0, x0)) * 100 / W}%;height:${(Math.min(H, y1) - Math.max(0, y0)) * 100 / H}%;--dir:${f.dx ? (f.dx > 0 ? 'to right' : 'to left') : (f.dy > 0 ? 'to bottom' : 'to top')}`;
    const path = []; for (let k = 0; ; k++) { const x = f.x + f.dx * k, y = f.y + f.dy * k; if (!B.inside(x, y)) break; path.push([x, y]); }
    trail(path);
    // Сам сокол пролетает по полосе.
    if (!reduce) {
      const bird = document.createElement('div'); bird.className = 'bird';
      const a = cellPos(f.x, f.y), b = cellPos(path.at(-1)[0] + f.dx, path.at(-1)[1] + f.dy);
      bird.style.cssText = `left:${a.l}%;top:${a.t}%;--tx:${(b.l - a.l)}cqw;--ty:${(b.t - a.t)}cqh;--r:${f.dx > 0 ? 0 : f.dx < 0 ? 180 : f.dy > 0 ? 90 : -90}deg`;
      bird.innerHTML = '<svg viewBox="0 0 24 24"><path d="M2 9c3 0 6 1 8 3 1-3 4-6 9-7-1 3-3 5-5 6 3 0 6 1 8 3-4 1-8 1-11 0l-3 5-1-5C5 13 3 11 2 9z" fill="#fff"/></svg>';
      fxEl().appendChild(bird); setTimeout(() => bird.remove(), 500);
    }
  }
  else if (f.sp === 'star') { d.className = 'flash'; if (!reduce) for (let k = 0; k < 24; k++) particle(rnd(5, 95), rnd(5, 95), ELEM[4], .8); }
  else return;
  fxEl().appendChild(d); setTimeout(() => d.remove(), 650);
}
// Заряд летит с руны к её герою: так видно, кого заряжает какой цвет.
function chargeOrb(tileEl, c) {
  if (reduce || B.L.heroes === false) return;
  const to = document.querySelector(`.hero[data-h="${c}"] .ring`); if (!to) return;
  const a = tileEl.getBoundingClientRect(), b = to.getBoundingClientRect();
  const o = document.createElement('div'); o.className = 'corb'; o.style.background = COL[c];
  o.style.left = (a.left + a.width / 2) + 'px'; o.style.top = (a.top + a.height / 2) + 'px';
  document.body.appendChild(o);
  requestAnimationFrame(() => { o.style.transform = `translate(${b.left + b.width / 2 - a.left - a.width / 2}px, ${b.top + b.height / 2 - a.top - a.height / 2}px) scale(.5)`; o.style.opacity = '.2'; });
  setTimeout(() => { o.remove(); to.classList.remove('gain'); to.offsetWidth; to.classList.add('gain'); }, 480);
}
function shake(strength) {
  if (reduce) return;
  boardEl.classList.remove('shake', 'shake2'); boardEl.offsetWidth;
  boardEl.classList.add(strength > 1 ? 'shake2' : 'shake');
}

async function play(steps) {
  let prevBoard = B.snapshot().board;
  for (const s of steps) {
    if (s.pop.length || (s.cracked && s.cracked.length) || s.flown) {
      (s.fx || []).forEach(beam);
      // Звук: лопание рун всё выше с каждым каскадом, плюс голос каждой спецруны и льда.
      if (s.pop.length) sfx('pop', {rate: 1 + Math.min(s.cascade || 0, 6) * .07, gap: 0});
      new Set((s.fx || []).map(f => f.sp)).forEach(sp => sfx(sp === 'row' || sp === 'col' ? 'arrow' : sp, {gap: 0}));
      if (s.cracked && s.cracked.length) { const kinds = new Set(s.cracked.map(c => c.kind)); if (kinds.has('web')) sfx('web', {gap: 0}); if (kinds.has('root')) sfx('root', {gap: 0}); if (s.cracked.some(c => c.kind === 'heart' && !c.left)) sfx('heart', {gap: 0}); if (kinds.has('pot')) sfx('bubble', {gap: 0}); }
      if (s.cracked && s.cracked.some(c => c.kind === 'ice' || c.kind === 'rock' || c.kind === 'pot' || c.kind === 'bone' || c.kind === 'heart')) { const k = s.cracked.some(c => c.kind !== 'ice' && c.kind !== 'web' && c.kind !== 'root') ? 'rock' : ''; sfx(k ? (s.cracked.some(c => !c.left) ? 'rockbreak' : 'rockhit') : s.cracked.some(c => !c.left) ? 'ice' : 'icehit'); }
      if (s.flown) { sfx('fly'); toastFly(s.flown); }
      if (s.dmg > 0 && !B.L.goal) strike(s);
      let orbs = 0;
      s.pop.forEach(id => {
        const e = els.get(id); if (!e) return;
        e.classList.add('pop');
        const c = +e.dataset.k.split(':')[0];
        if (c < 0) { elemBurst(+e.dataset.x, +e.dataset.y, 1, 6); return; }
        if (orbs++ < 10 && !e.dataset.k.includes('star')) chargeOrb(e, c);
        elemBurst(+e.dataset.x, +e.dataset.y, c, s.pop.length > 12 ? 2 : 5, {noPuff: s.pop.length > 8 && Math.random() < .6});
      });
      (s.cracked || []).forEach(c => { elemBurst(c.x, c.y, c.kind === 'ice' || c.kind === 'web' ? 'frost' : c.kind === 'pot' ? 3 : c.kind === 'root' || c.kind === 'heart' ? 0 : 1, c.left ? 6 : 10, {power: c.left ? .8 : 1.2}); const e = [...els.values()].find(el => +el.dataset.x === c.x && +el.dataset.y === c.y); e?.classList.add('crack'); setTimeout(() => e?.classList.remove('crack'), 300); });
      const big = (s.fx || []).some(f => f.sp === 'star' || f.sp === 'falcon' || f.sp === 'bomb') || s.cascade >= 3;
      if (big) shake(s.cascade >= 4 || (s.fx || []).some(f => f.sp === 'star') ? 2 : 1);
      if (s.pop.length) comboPop(s.cascade || 0);
      // Стихийный след спецрун: подпись цветом стихии.
      (s.elemFx || []).forEach((e, k) => setTimeout(() => elemFxShow(e), 120 + k * 160));
      // Сильный шаг (спецруна, комбо, длинный каскад) — короткий стоп-кадр.
      if ((s.fx || []).length >= 2 || (s.fx || []).some(f => f.sp === 'star') || s.cascade >= 4) await hitstop(70);
      await sleep(s.fx && s.fx.length ? 260 : 200);
    }
    const spN = b => b ? b.flat().filter(t => t && t.sp && t.sp !== 'used').length : 0;
    if (s.pop.length && spN(s.board) > spN(prevBoard)) sfx('made', {delay: 60});
    // Звёздный Свет копирует спецруну: руны цвета превращаются в спецруны, короткая пауза перед залпом.
    if (s.convert) {
      sfx('star', {gap: 0}); sfx('made', {delay: 120});
      s.board.forEach((r, y) => r.forEach((t, x) => { if (t && t.sp && t.sp !== 'used' && !(prevBoard[y][x] && prevBoard[y][x].sp)) elemBurst(x, y, 4, 4, {power: .7}); }));
    }
    prevBoard = s.board;
    render(s);
    if (s.convert) await sleep(520);
    if (s.dmg > 0 && !s.pop.length) hitFoe(s.dmg, s.wk);
    ui();
    await sleep(s.pop.length ? 230 : 160);
  }
}

// Удар по врагу (Swink: снаряд, вспышка, отдача, цифра, полоска HP с «хвостом»).
const SHOT_MS = Math.round(340 * SPEED);
function strike(s) {
  const counts = {}, tiles = [];
  s.pop.forEach(id => { const e = els.get(id); if (!e) return; const c = +e.dataset.k.split(':')[0]; if (c >= 0 && c < 5) { counts[c] = (counts[c] || 0) + 1; tiles.push([e, c]); } });
  const main = s.wk >= 1 ? B.L.weak : +(Object.entries(counts).sort((a, b) => b[1] - a[1])[0] || [4])[0];
  const big = s.wk >= 1 || s.dmg >= 40;
  if (!reduce) {
    // Не больше четырёх снарядов: из каждой стихии, которая участвовала в ударе.
    const pick = [], seen = new Set();
    tiles.forEach(t => { if (!seen.has(t[1])) { seen.add(t[1]); pick.push(t); } });
    for (const t of tiles) { if (pick.length >= 4) break; if (!pick.includes(t)) pick.push(t); }
    pick.slice(0, 4).forEach(([e, c], k) => shot(e.getBoundingClientRect(), c, big && c === main, k * 40));
  }
  setTimeout(() => hitFoe(s.dmg, s.wk, main), reduce ? 0 : SHOT_MS);
}
function shot(a, c, big, delay) {
  const to = $('fport').getBoundingClientRect();
  const o = document.createElement('div'); o.className = 'shot' + (big ? ' big' : ''); o.style.setProperty('--hc', ELEM[c] ? ELEM[c].colors[0] : COL[c]);
  const x0 = a.left + a.width / 2, y0 = a.top + a.height / 2, x1 = to.left + to.width / 2 + rnd(-8, 8), y1 = to.top + to.height / 2 + rnd(-8, 8);
  o.style.left = x0 + 'px'; o.style.top = y0 + 'px';
  document.body.appendChild(o);
  // Дуга: снаряд сначала уходит вбок, потом летит в портрет.
  const mx = (x1 - x0) / 2 + rnd(-60, 60), my = (y1 - y0) / 2 - 40;
  o.animate([{transform: 'translate(0,0) scale(.6)', opacity: .9}, {transform: `translate(${mx}px,${my}px) scale(1.1)`, opacity: 1, offset: .45}, {transform: `translate(${x1 - x0}px,${y1 - y0}px) scale(.7)`, opacity: 1}],
    {duration: SHOT_MS - delay, delay, easing: 'cubic-bezier(.4,0,.9,.6)', fill: 'both'}).onfinish = () => o.remove();
}
function hitFoe(d, wk, c) {
  if (d <= 0 || B.L.goal) return;
  const weak = wk >= 1, big = weak || d >= 40;
  sfx(big ? 'hitbig' : 'hit', {gap: 60});
  const col = c != null && ELEM[c] ? ELEM[c].colors[0] : weak ? COL[B.L.weak] : '#ffd2a8';
  B.shownHp = Math.max(B.foeHp, (B.shownHp ?? B.foeMax) - d);
  const f = $('foe'), p = $('fport');
  f.style.setProperty('--hc', col);
  f.classList.remove('hit', 'hit2'); p.classList.remove('struck', 'struck2'); f.offsetWidth;
  f.classList.add(big ? 'hit2' : 'hit'); p.classList.add(big ? 'struck2' : 'struck');
  if (big && d >= 25) hitstop(55);
  const bar = $('foeHp').parentElement; bar.classList.add('flash'); setTimeout(() => bar.classList.remove('flash'), 160);
  if (!reduce) {
    const sl = document.createElement('div'); sl.className = 'slash'; sl.style.setProperty('--a', rnd(-55, -20) * (Math.random() < .5 ? 1 : -1) + 'deg');
    p.appendChild(sl); setTimeout(() => sl.remove(), 400);
    for (let k = 0; k < (big ? 10 : 5); k++) {
      const sp = document.createElement('div'), a = Math.random() * 6.28, r = rnd(22, big ? 52 : 36);
      sp.className = 'spark2'; sp.style.setProperty('--sx', Math.cos(a) * r + 'px'); sp.style.setProperty('--sy', Math.sin(a) * r + 'px');
      p.appendChild(sp); setTimeout(() => sp.remove(), 500);
    }
  }
  const n = document.createElement('div'); n.className = 'fdmg' + (big ? ' big' : '');
  n.innerHTML = `−${Math.round(d)}${weak ? '<small>×2!</small>' : ''}`;
  n.style.left = (40 + rand.int(30)) + '%';
  p.appendChild(n); setTimeout(() => n.remove(), 950);
  ui();
  if (B.shownHp <= 0) setTimeout(() => p.classList.add('dead'), 120);
}

// Стихийный след: значок стихии и эффект летят туда, где он сработал (герои, враг, отряд).
const ELEM_ICO = [['bolt', `+${D.rules.spElem ? D.rules.spElem.leafCharge : 2}`], ['ice', '×2'], ['sword', `×${D.rules.spElem ? D.rules.spElem.fireMul : 1.25}`], ['heart', `+${D.rules.spElem ? D.rules.spElem.waterHeal : 8}`], ['hourglass', '+1']];
function elemFxShow(e) {
  const [k, v] = ELEM_ICO[e.c] || ['spark', ''];
  const f = document.createElement('div'); f.className = 'float elemf'; f.style.color = COL[e.c];
  f.innerHTML = `${gem(e.c)}${ico(k)}<b>${v}</b>`; f.title = `${D.colors[e.c].name}: ${e.t}`;
  f.style.left = (8 + rand.int(22)) + '%'; f.style.top = (28 + rand.int(14)) + '%'; boardEl.appendChild(f); setTimeout(() => f.remove(), 1100);
  const pulse = el => { if (!el) return; el.classList.remove('epulse'); void el.offsetWidth; el.style.setProperty('--ec', COL[e.c]); el.classList.add('epulse'); setTimeout(() => el.classList.remove('epulse'), 900); };
  if (e.c === 0) document.querySelectorAll('.hero .ring').forEach(pulse);
  if (e.c === 2 || e.c === 4) { const fp = $('fport'); if (fp) { fp.style.setProperty('--ec', COL[e.c]); fp.classList.remove('epulsef'); void fp.offsetWidth; fp.classList.add('epulsef'); setTimeout(() => fp.classList.remove('epulsef'), 900); } }
  if (e.c === 3) pulse($('partyRow'));
}
function floatText(txt, color, big) {
  const f = document.createElement('div'); f.className = 'float' + (big ? ' big' : ''); f.textContent = txt; f.style.color = color || '#fff';
  f.style.left = (30 + rand.int(40)) + '%'; f.style.top = '30%';
  boardEl.appendChild(f); setTimeout(() => f.remove(), 900);
}

/* ---------- раны отряда и большой удар босса ---------- */
// Рана считается по показанному здоровью: герой выбывает в момент, когда до отряда долетел удар.
let woundSeen = 0;
function woundedShown(i) { const p = B.party; B.party = B.shownParty ?? p; const w = B.wounded(i); B.party = p; return w; }
// Мини-портреты на полоске здоровья: у чьей метки полоска кончилась, тот герой ранен.
function woundMarks() {
  const bar = $('pbar'); if (!bar || !R.woundOrder) return;
  let m = $('wmarks'); if (!m) { m = document.createElement('div'); m.id = 'wmarks'; m.className = 'wmarks'; bar.appendChild(m); }
  m.innerHTML = B.L.heroes === false ? '' : R.woundOrder.map((h, k) => `<i class="${woundedShown(h) ? 'off' : ''}" style="left:${80 - k * 20}%;--c:${COL[h]}" title="${D.heroes[h].name}">${(window.ART && ART[D.heroes[h].art]) || ''}</i>`).join('');
}
function woundNews() {
  if (!B || B.L.heroes === false) return;
  const n = B.woundedN(), was = woundSeen; woundSeen = n;
  if (n > was && B.status === 'play') {
    const i = R.woundOrder[n - 1], h = D.heroes[i];
    bark(i, 'Я ранен…', 1500);
    say(`<em>${h.name} ранен</em> и не может помочь. Лечите отряд Джессикой: от ${B.woundHeal(i)} здоровья он вернётся.`);
    if (!META.seenWound) { META.seenWound = 1; saveMeta(); toast('Каждые 20% потерянного здоровья выводят из боя одного героя. <b>Джессика лечит всегда.</b>'); }
  } else if (n < was) sfx('ready');
}
let brokenSeen = 0;
function teleUI(reset) {
  let t = $('tele'); if (!t) { t = document.createElement('div'); t.id = 'tele'; t.className = 'tele'; $('webs').after(t); }
  if (reset) brokenSeen = 0;
  t.innerHTML = (B.tele && B.status === 'play' ? B.tele : []).map(([x, y]) => `<div style="left:${x * 100 / B.W}%;top:${y * 100 / B.H}%"></div>`).join('');
  t.classList.remove('land');
  if ((B.broken || 0) > brokenSeen) { brokenSeen = B.broken; floatText('Замах сбит!', '#ffe9a0', true); sfx('hitbig', {gap: 0}); shake(1); }
  $('fport').classList.toggle('stunned', B.vulnT > 0 && B.status === 'play');
}

/* ---------- карточка героя ---------- */
let infoHero = null, hoverHero = null;
function heroInfo(i) { infoHero = i; if (i != null) infoRelic = false; ui(); }
function drawInfo() {
  const box = $('heroInfo'), i = infoHero;
  if (i == null || !B || B.L.heroes === false) { infoHero = null; box.hidden = true; box.innerHTML = ''; syncFocus(); return; }
  const h = D.heroes[i], need = B.need(i), have = Math.min(need, B.charge[i]), ready = have >= need;
  const tag = i === B.L.weak ? '<span class="tg w">бьёт по слабости врага</span>' : i === B.L.resist ? '<span class="tg r">враг устойчив к его руне</span>' : '';
  box.style.setProperty('--c', COL[i]);
  box.innerHTML = `<div class="pic">${window.ART && ART[h.art] ? ART[h.art] : ''}</div>
    <div class="tx"><b>${h.name}</b> <small>${h.role}</small>${tag}
      <p><span class="lb">Умение:</span> ${B.heroDesc(i)}.</p>
      ${B.sk(i) ? `<p><span class="lb">Навыки:</span> ${D.heroSkills[i].slice(0, B.sk(i)).map(t => t.desc).join('; ')}.</p>` : ''}
      <p><span class="lb">Заряд:</span> собирайте руны <i class="gm">${gem(i)}</i> ${D.colors[i].name}, сейчас <b>${have} из ${need}</b>.</p>
      <p class="how">${woundedShown(i) ? `<b>Ранен.</b> Вернётся, когда у отряда будет ${B.woundHeal(i)} здоровья. Заряд копится и сейчас.` : ready ? 'Готов! Нажмите на героя ещё раз, чтобы применить. Ход не тратится.' : 'Когда кольцо заполнится, нажмите на героя. Ход не тратится. Руны героя подсвечены на доске.'}</p></div>
    <button class="x" aria-label="Закрыть">✕</button>`;
  box.hidden = false; syncFocus();
}

/* ---------- карточка Реликвии ---------- */
// Что даёт, чем платишь, как заряжается и совет «стоит ли сейчас», чтобы игрок решал осознанно.
let infoRelic = false;
function relicInfo(on) { infoRelic = on; if (on) heroInfo(null); else ui(); }
function drawRelicInfo() {
  const box = $('relicInfo'), q = $('relicQ');
  q.setAttribute('aria-expanded', String(infoRelic));
  if (!infoRelic || !B || B.L.relic === false) { infoRelic = false; box.hidden = true; box.innerHTML = ''; q.setAttribute('aria-expanded', 'false'); return; }
  const d = R.relicDamage, pct = Math.round(d / B.foeMax * 100), sh = B.shadowCount(), spent = B.relicSpent();
  const ch = !!run.track, health = runCfg.relic === 'health';
  const cost = health ? `отряд теряет <b>${R.relicHealthCost} здоровья</b> (сейчас ${Math.max(0, Math.ceil(B.party))}).`
    : ch ? '<b>+1 Шёпот Тени</b>. В главе он живёт только до конца этого боя, так что цена почти незаметна.'
    : `<b>+1 Шёпот Тени</b> до конца Похода (сейчас ${run.whisper}). Каждый Шёпот добавляет клетку Тени в начале боя, с 2 Шёпотов Тень растёт быстрее, а с 4 Чарльз начинает красть силу у своих.`;
  let adv, go = false;
  if (spent) adv = 'Реликвия уже пробуждена в этом бою и вернётся в следующем.';
  else if (B.foeHp <= d) { adv = `Враг почти повержен: Реликвия <b>добьёт его прямо сейчас</b>.`; go = true; }
  else if (sh >= 4) { adv = `На доске ${sh} клеток Тени: Реликвия выжжет их все. Хороший момент.`; go = true; }
  else if (health && B.party <= R.relicHealthCost + 10) adv = 'Здоровья мало: цена Реликвии может стоить вам боя. Лучше приберечь.';
  else if (ch || health) adv = 'Можно пробуждать, когда зарядится. Выгоднее всего, если Тени много или врагу осталось немного.';
  else adv = 'Если бой идёт ровно, приберегите: каждый Шёпот усложнит следующие бои. Пробуждайте, когда Тени много или чтобы добить врага.';
  box.innerHTML = `<div class="tx"><b>Реликвия</b> <small>раз за бой</small>
      <p><span class="lb">Удар:</span> ${d} урона врагу (≈${pct}% его здоровья) и <b>вся Тень на доске выжжена</b>${sh ? ` (сейчас ${sh} кл.)` : ''}. Ход не тратится.</p>
      <p><span class="lb">Цена:</span> ${cost}</p>
      <p><span class="lb">Заряд:</span> каскады, создание и срабатывание спецрун. Сейчас ${spent ? 'угасла' : Math.floor(B.relic) + '%'}.</p>
      <p class="adv${go && B.relic >= 100 ? ' go' : ''}">${adv}</p></div>
    <button class="x" aria-label="Закрыть">✕</button>`;
  box.hidden = false;
}

/* ---------- полировка боя (Swink): стоп-кадр, комбо, реплики, тревога ---------- */
// Стоп-кадр: на долю секунды всё замирает, удар «весит» больше.
async function hitstop(ms) {
  if (reduce) return;
  document.body.classList.add('hitstop');
  const f = document.createElement('div'); f.className = 'hflash'; boardEl.appendChild(f);
  await sleep(ms);
  document.body.classList.remove('hitstop'); setTimeout(() => f.remove(), 200);
}
// Счётчик каскадов посреди доски: чем длиннее цепочка, тем крупнее и ярче надпись и выше звук.
const COMBO_WORDS = ['', '', 'Хорошо!', 'Отлично!', 'Великолепно!', 'Легендарно!'];
function comboPop(n) {
  if (n < 2) return;
  const d = document.createElement('div'); d.className = 'combo c' + Math.min(n, 5);
  d.innerHTML = `<b>×${n}</b><span>${COMBO_WORDS[Math.min(n, 5)]}</span>`;
  fxEl().appendChild(d); setTimeout(() => d.remove(), 900);
  sfx('star', {rate: .8 + n * .12, v: .5, gap: 0});
}
// Реплика: пузырь над портретом врага или над карточкой героя. Текст дублируется в журнал.
const pick = a => a[Math.floor(Math.random() * a.length)];
function bark(who, text, ms = 2200) {
  if (!text) return;
  const el = who === 'foe' ? $('fport') : document.querySelector(`.hero[data-h="${who}"]`);
  if (!el || !el.offsetParent) return;
  const r = el.getBoundingClientRect(), b = document.createElement('div');
  b.className = 'bark' + (who === 'foe' ? ' foe' : ''); b.textContent = text;
  b.style.left = (r.left + r.width / 2) + 'px'; b.style.top = (who === 'foe' ? r.bottom + 6 : r.top - 6) + 'px';
  document.body.appendChild(b);
  // Не даём пузырю вылезти за край экрана.
  const hw = b.offsetWidth / 2 + 6, cx = r.left + r.width / 2, nx = Math.max(hw, Math.min(innerWidth - hw, cx)); b.style.left = nx + 'px'; b.style.setProperty('--tail', (cx - nx) + 'px');
  setTimeout(() => b.classList.add('out'), ms - 250); setTimeout(() => b.remove(), ms);
}
function foeBark(kind) { if (kind === 'start' && B.L.boss) sfx('roar'); const set = (D.barks.foe[B.L.art] || {})[kind]; if (set) bark('foe', pick(set)); }
function heroBark(kind) {
  const opts = (D.barks.heroes[kind] || []).filter(([i]) => B.L.heroes !== false);
  if (!opts.length) return; const [i, t] = pick(opts); bark(i, t);
}
// Тревога: мало здоровья у отряда, последние ходы.
function dangerUI() {
  if (!B) return;
  const low = B.status === 'play' && (B.shownParty ?? B.party) < B.maxP * 0.3;
  document.body.classList.toggle('lowhp', low);
  $('moves').parentElement.classList.toggle('last', B.status === 'play' && B.moves <= 3);
  $('fport').classList.toggle('windup', B.status === 'play' && !!B.L.dmg && B.timer <= 1);
  $('fport').classList.toggle('wounded', B.status === 'play' && !B.L.goal && B.foeHp < B.foeMax * 0.25);
  if (low && !B.lowBarked) { B.lowBarked = true; setTimeout(() => heroBark('low'), 500); }
  if (!B.halfBarked && !B.L.goal && B.foeHp > 0 && B.foeHp <= B.foeMax / 2) { B.halfBarked = true; setTimeout(() => { foeBark('half'); setTimeout(() => heroBark('half'), 1300); }, 300); }
}
// Победа: стоп-кадр на последнем ударе, вспышка и салют из всех стихий.
async function victoryFx() {
  if (B.victoryShown) return; B.victoryShown = true;
  await hitstop(160);
  foeBark('die');
  if (!reduce) for (let k = 0; k < 18; k++) setTimeout(() => elemBurst(rand.int(B.W), rand.int(B.H), rand.int(5), 6, {power: 1.4}), k * 40);
  const v = document.createElement('div'); v.className = 'vict'; v.textContent = B.L.goal ? GOALS[B.L.goal].vict : 'Победа!';
  fxEl().appendChild(v); setTimeout(() => v.remove(), 1300);
  setTimeout(() => heroBark('win'), 300);
  await finale();
}
// Финал как Sugar Crush: каждый оставшийся ход превращается в выстрел питомца, а за ходы даётся медь.
async function finale() {
  const left = Math.max(0, B.moves), n = Math.min(left, R.finaleShots), emb = B.finaleEmbers();
  if (!left || !emb) return;
  await sleep(350);
  const heroes = [...document.querySelectorAll('.hero')].filter(h => h.offsetParent);
  const mv = $('moves'), from = heroes.length ? null : mv.getBoundingClientRect();
  const tag = document.createElement('div'); tag.className = 'finale'; tag.innerHTML = `Финал! <b>+0</b> <i class="cn cu"></i>`;
  $('fport').appendChild(tag);
  for (let k = 0; k < n; k++) {
    const c = heroes.length ? k % heroes.length : rand.int(5), h = heroes[c];
    if (h) { h.classList.remove('fin'); h.offsetWidth; h.classList.add('fin'); }
    if (!reduce) shot(h ? h.getBoundingClientRect() : from, h ? +h.dataset.h : c, false, 0);
    sfx('ready', {rate: 1 + k * .07, gap: 0});
    mv.textContent = left - Math.round((k + 1) * left / n);
    tag.querySelector('b').textContent = '+' + Math.round((k + 1) * emb / n);
    setTimeout(() => { const p = $('fport'); p.classList.remove('struck'); p.offsetWidth; p.classList.add('struck'); }, reduce ? 0 : SHOT_MS);
    await sleep(120);
  }
  await sleep(SHOT_MS + 250);
  setTimeout(() => tag.remove(), 900);
}

/* ---------- Глава 2: лечение котла и светлячки ---------- */
function floatHeal(h) {
  const p = $('fport'), n = document.createElement('div'); n.className = 'fdmg heal'; n.textContent = '+' + Math.round(h);
  n.style.left = (40 + rand.int(30)) + '%'; p.appendChild(n); setTimeout(() => n.remove(), 950);
}
function toastFly(n) {
  for (let x = 0; x < B.W; x++) if (Math.random() < .5) elemBurst(x, B.H - 1, 4, 3, {power: .8});
  const f = $('foe'); f.classList.remove('flyhit'); f.offsetWidth; f.classList.add('flyhit');
}

/* ---------- удар врага по отряду ---------- */
// Выпад портрета, когти по панели отряда, цифра урона, полоска здоровья с «хвостом». Щит Ника — синий пузырь «Блок!».
async function enemyStrike(st) {
  const mid = el => { const r = el.getBoundingClientRect(); return [r.left + r.width / 2, r.top + r.height / 2]; };
  // Взрыв мин: вспышка в клетке мины, потом урон по отряду.
  if (B.booms && B.booms.length) {
    B.booms.forEach(([x, y]) => { elemBurst(x, y, 2, 14, {power: 1.5}); const b = document.createElement('div'); b.className = 'boom'; const c = cellPos(x, y); b.style.cssText = `left:${c.l}%;top:${c.t}%;width:${200 / B.W}%`; fxEl().appendChild(b); setTimeout(() => b.remove(), 600); });
    sfx('mine'); shake(2); await sleep(260);
  }
  if (st.big) { const t = $('tele'); if (t) t.classList.add('land'); shake(2); }
  const p = $('fport');
  if (!st.mine || B.timer === B.L.every) { p.classList.remove('lunge'); p.offsetWidth; p.classList.add('lunge'); }
  await sleep(230);
  const target = document.querySelector('.herowrap .heroes').offsetParent ? document.querySelector('.herowrap') : $('partyRow');
  const [tx, ty] = mid(st.blocked ? $('partyRow') : target);
  const fx = (cls, html, x, y, ms) => { const d = document.createElement('div'); d.className = cls; if (html) d.innerHTML = html; d.style.left = x + 'px'; d.style.top = y + 'px'; document.body.appendChild(d); setTimeout(() => d.remove(), ms); return d; };
  sfx(st.blocked ? 'block' : 'claw');
  if (!st.mine) { const v = (D.foeVoice || {})[B.L.art]; if (v) sfx(B.L.boss && v !== 'roar' ? 'roar' : v, {gap: 0}); if (B.L.freeze) setTimeout(() => sfx('freeze', {gap: 0}), 420); }
  if (!st.mine && Math.random() < .35) foeBark('hit');
  else if (!st.blocked && st.dmg >= 12 && Math.random() < .3) setTimeout(() => heroBark('hurt'), 400);
  if (st.blocked) {
    fx('bubble', '', tx, ty, 520);
    fx('pdmg blk', 'Блок!', tx, ty - 10, 1000);
    // Контрудар Ника: щит отражает удар обратно во врага.
    if (st.counter) {
      await sleep(260);
      const h = document.querySelector('.hero[data-h="1"]'), r = h && h.offsetParent ? h.getBoundingClientRect() : $('partyRow').getBoundingClientRect();
      if (!reduce) shot(r, 1, true, 0);
      await sleep(reduce ? 0 : SHOT_MS); hitFoe(st.counter, B.L.weak === 1 ? 1 : 0, 1);
    }
  } else {
    if (!reduce) {
      fx('claw', '<svg viewBox="0 0 120 90"><path d="M20 10L70 80"/><path d="M45 6L95 76"/><path d="M70 4L112 64"/></svg>', tx, ty, 450);
      fx('vign', '', 0, 0, 520);
    }
    const n = fx('pdmg', '−' + st.dmg, mid($('pbar'))[0], mid($('pbar'))[1], 1000);
    $('partyRow').classList.remove('hurt'); document.querySelector('.herowrap').classList.remove('hurt');
    $('partyRow').offsetWidth; $('partyRow').classList.add('hurt'); document.querySelector('.herowrap').classList.add('hurt');
    $('pbar').classList.add('flashr'); setTimeout(() => $('pbar').classList.remove('flashr'), 200);
    setTimeout(() => { $('partyRow').classList.remove('hurt'); document.querySelector('.herowrap').classList.remove('hurt'); }, 420);
  }
  B.shownParty = B.party; ui();
  await sleep(380);
}

// Число жизней врага «скатывается» к новому значению, а не прыгает.
let hpAnim = {v: null, raf: 0};
function countHp(to) {
  const el = $('foeHpTxt'), from = hpAnim.v == null || reduce ? to : hpAnim.v;
  cancelAnimationFrame(hpAnim.raf);
  const t0 = performance.now(), dur = 380;
  const step = () => { const k = Math.max(0, Math.min(1, (performance.now() - t0) / dur)); hpAnim.v = from + (to - from) * (1 - (1 - k) ** 3); el.textContent = `${Math.ceil(hpAnim.v)} / ${B.foeMax}`; if (k < 1) hpAnim.raf = requestAnimationFrame(step); };
  if (from === to) { hpAnim.v = to; el.textContent = `${Math.ceil(to)} / ${B.foeMax}`; } else hpAnim.raf = requestAnimationFrame(step);
}
function say(html) { $('log').innerHTML = html; }
function sayAll(msgs, fallback) { if (msgs && msgs.length) say(msgs.join(' ')); else if (fallback) say(fallback); }

/* ---------- панель состояния ---------- */
function ui() { uiCore(); drawInfo(); drawRelicInfo(); checkReady(); dangerUI(); }
function uiCore() {
  const L = B.L;
  // Во время замаха и оглушения строка под именем говорит только о них: высота карточки не меняется, доска не прыгает.
  $('foeGoal').innerHTML = B.tele ? '<span class="armor tl">Заденьте линию спецруной: удар сорвётся</span>'
    : B.vulnT > 0 ? `<span class="armor stun">✷ Открыт: урон ×${R.vulnMul}, ходов: ${B.vulnT}</span>`
    : goalLine(L) + (B.armorT > 0 ? ` <span class="armor">🛡 Броня ${B.armorT}: бьёт только ${rune(L.weak)}</span>` : '');
  if (L.goal) {
    // Цель на доске: полоска показывает, сколько ещё осталось.
    const w = Math.min(1, B.goalLeft() / Math.max(1, B.goalMax)) * 100 + '%';
    $('foeHp').style.width = w; $('foeHpLag').style.width = w;
    $('foeHpTxt').textContent = GOALS[L.goal].left(B);
  } else {
    const shown = Math.max(0, B.shownHp ?? B.foeHp), w = shown / B.foeMax * 100 + '%';
    $('foeHp').style.width = w; $('foeHpLag').style.width = w;
    countHp(shown);
  }
  $('foe').classList.toggle('flies', L.goal === 'flies'); $('foe').dataset.goal = L.goal || '';
  $('foeTimer').textContent = !L.dmg ? 'не бьёт' : B.tele ? `⚠ большой удар: ${B.timer} ${plural(B.timer, 'ход', 'хода', 'ходов')}` : B.timer <= 1 ? '⚔ ударит после хода' : `удар через ${B.timer}`;
  $('foeTimer').classList.toggle('warn', !!L.dmg && (B.timer <= 1 || !!B.tele) && B.status === 'play');
  const pw = Math.max(0, (B.shownParty ?? B.party) / B.maxP * 100) + '%';
  $('partyHp').style.width = pw; $('partyLag').style.width = pw;
  woundMarks();
  $('partyTxt').innerHTML = `<b>${Math.max(0, Math.round(B.shownParty ?? B.party))}</b>`;
  $('shieldTxt').textContent = B.shield ? `Щит ×${B.shield}` : '';
  $('moves').textContent = B.moves;
  boardEl.classList.toggle('w3', run.whisper >= 3); boardEl.classList.toggle('w6', run.whisper >= 6); boardEl.classList.toggle('hammer', hammer);
  // Герой = портрет + руна, которая его заряжает, + счётчик + что даст нажатие.
  $('heroes').innerHTML = D.heroes.map((h, i) => {
    const need = B.need(i), have = Math.min(need, B.charge[i]), p = have / need * 100, ready = have >= need;
    const tag = i === B.L.weak ? '<i class="tag weak">×2</i>' : i === B.L.resist ? '<i class="tag res">×½</i>' : '';
    const hurt = woundedShown(i);
    const ok = ready && !hurt && !busy && B.status === 'play' && L.heroes !== false;
    const lit = ready && !hurt && B.status === 'play';
    const short = i === 0 ? `${ico('arrow')}${B.jeffN()}×${Math.round(B.jeffA() * B.mult(0))}` : i === 1 ? `${ico('shield')}${B.nickShield()} ${ico('sword')}${B.counterDmg()}` : i === 2 ? `${ico('spark')}${B.semN()}` : i === 3 ? `${ico('heart')}+${B.healAmt()}` : `${ico('hourglass')}+${B.run.whisper < 4 ? B.stealN() : B.run.whisper >= 7 ? 3 : 1}`;
    return `<button class="hero${lit ? ' ready' : ''}${hurt ? ' hurt5' : ''}${i === B.L.weak ? ' isweak' : ''}" data-h="${i}" ${L.heroes === false ? 'disabled' : ''} aria-disabled="${!ok}" aria-expanded="${infoHero === i}" style="--c:${COL[i]};--p:${p}" aria-label="${h.name}${hurt ? ', ранен' : ''}: заряд от рун ${D.colors[i].name}, ${have} из ${need}. ${B.heroDesc(i)}" title="${h.name}: ${B.heroDesc(i)}">
      <span class="ring"><span class="por">${window.ART && ART[h.art] ? ART[h.art] : `<svg viewBox="0 0 24 24"><path d="${h.icon}" stroke="#fff" stroke-width="2" fill="none" stroke-linecap="round" stroke-linejoin="round"/></svg>`}</span><i class="src">${gem(i)}</i></span>
      <b class="hn">${h.name}<small class="hr">${h.role}</small></b>
      ${lit ? '<span class="go">Нажми!</span>' : hurt ? `<span class="wnd">ранен · ❤${B.woundHeal(i)}</span>` : ''}
      <span class="ab">${short}</span>${tag}</button>`;
  }).join('');
  $('relicBar').style.width = B.relic + '%';
  const spent = B.relicSpent();
  $('relicTxt').textContent = spent ? 'угасла до следующего боя' : Math.floor(B.relic) + '%';
  $('relicBtn').disabled = spent || B.relic < 100 || busy || B.status !== 'play';
  $('relicBtn').title = runCfg.relic === 'health' ? 'Цена: 25 здоровья отряда' : 'Цена: +1 Шёпот Тени';
  $('relicSub').innerHTML = `${ico('sword')}${R.relicDamage} ${ico('sun')}`; $('relicSub').title = `${R.relicDamage} урона и выжигает Тень`;
  $('whisper').innerHTML = 'Шёпот Тени ' + Array.from({length: 10}, (_, i) => `<i class="${i < run.whisper ? 'on' : ''}"></i>`).join('');
  $('boost').innerHTML = D.boosters.filter(b => b.id !== 'breath' || run.boost.breath > 0).map(b => {
    const n = run.boost[b.id] || 0, ok = !busy && B.canBoost(b.id);
    return `<button data-b="${b.id}" class="bi${hammer && b.id === 'hammer' ? ' on' : ''}" ${ok ? '' : 'disabled'} title="${b.name}: ${b.desc}" aria-label="${b.name}: ${b.desc}, есть ${n}">${ico(b.id)}<b>${n}</b><small>${b.name}</small></button>`;
  }).join('') + `<button class="buy bi" id="buyBtn" title="Купить бустеры за медь" aria-label="Купить бустеры">${ico('plus')}<small>купить</small></button>`;
  $('boons').innerHTML = run.boons.map(id => { const b = D.boons.find(x => x.id === id); return `<span title="${b.desc}">${b.name}</span>`; }).join('');
  const st = META.stats;
  $('stats').innerHTML = [['Медные монеты', META.embers], ['Походов начато', st.runs], ['Побед в боях', st.levels], ['Лучший Поход, боёв', st.best], ['Бустеров использовано', st.boosters], ['«Покупок» бустеров', st.bought], ['Пробуждений Реликвии', st.relic]].map(([a, b]) => `<span>${a}</span><b>${b}</b>`).join('');
}

/* ---------- журнал боёв (аналитика плейтестов) ----------
   Каждый бой пишет строку в META.log: уровень, итог (win / lose / quit), ходы, секунды, звёзды, каскад, спецруны,
   была ли скрытая помощь и «+5 ходов». Страница «Журнал боёв» в Настройках сортирует уровни по «скуке». */
const fightKey = () => run.track ? `${run.track}:${run.level}` : `run:${run.level}`;
const plural = (n, a, b, c) => { const m = n % 10, h = n % 100; return m === 1 && h !== 11 ? a : m >= 2 && m <= 4 && (h < 12 || h > 14) ? b : c; };
function logFight(res) {
  if (!B || B.logged) return;
  const sp = B.cnt.row + B.cnt.bomb + B.cnt.falcon + B.cnt.star;
  const e = {k: fightKey(), n: B.L.name, r: res, mv: B.L.moves - B.moves + (B.extraUsed ? R.nearWinMoves : 0), ml: Math.max(0, B.moves), m0: B.L.moves,
    s: Math.round((Date.now() - B.t0) / 1000), st: res === 'win' ? starsFor(B) : 0, cas: B.cnt.maxCas || 0, sp,
    hp: B.L.goal ? Math.round(Math.min(1, B.goalLeft() / Math.max(1, B.goalMax)) * 100) : Math.round(Math.max(0, B.foeHp) / B.foeMax * 100),
    h: B.helped ? 1 : 0, x: B.extraUsed ? 1 : 0, t: Date.now()};
  META.log = (META.log || []).concat(e).slice(-R.logMax); B.logged = e; saveMeta();
}
// Бой продолжился (Второе дыхание или «+5 ходов»): строка поражения снимается, итог запишется позже.
function unlogFight() { if (B && B.logged) { META.log = (META.log || []).filter(x => x !== B.logged); B.logged = null; saveMeta(); } }
function levelName(k) { const [t, l] = k.split(':'); return t === 'run' ? `Поход, бой ${+l + 1}` : `Гл. ${chN(t)} · ур. ${+l + 1}`; }
// «Скука» уровня, 0–100: выходы из боя, лёгкие победы с большим запасом ходов, мало событий (каскадов и спецрун),
// долгие бои. «Трудность» — доля поражений. Нужны хотя бы 2 попытки, чтобы уровень попал в таблицу.
function logStats() {
  const by = {};
  (META.log || []).forEach(e => { (by[e.k] = by[e.k] || {k: e.k, n: e.n, a: []}).a.push(e); });
  return Object.values(by).map(g => {
    const a = g.a, N = a.length, win = a.filter(e => e.r === 'win'), quit = a.filter(e => e.r === 'quit').length;
    const easy = win.filter(e => e.ml / e.m0 >= 0.4).length, avg = f => a.reduce((s, e) => s + f(e), 0) / N;
    const secs = avg(e => e.s), perMove = a.reduce((s, e) => s + e.s, 0) / Math.max(1, a.reduce((s, e) => s + e.mv, 0));
    const action = avg(e => Math.min(1, (e.sp + Math.max(0, e.cas - 1)) / Math.max(1, e.mv) * 2));
    const bore = Math.round(100 * (0.35 * quit / N + 0.3 * easy / N + 0.2 * (1 - action) + 0.15 * Math.min(1, Math.max(0, perMove - 4) / 8)));
    return {k: g.k, n: g.n, N, win: win.length / N, quit, secs, perMove, bore, hard: Math.round(100 * a.filter(e => e.r === 'lose').length / N), help: a.filter(e => e.h).length, extra: a.filter(e => e.x).length, stars: win.length ? win.reduce((s, e) => s + e.st, 0) / win.length : 0};
  });
}
function logPage() {
  const rows = logStats().sort((x, y) => y.bore - x.bore), tot = (META.log || []).length;
  const td = r => `<tr><td>${levelName(r.k)}<small>${r.n}</small></td><td>${r.N}</td><td>${Math.round(r.win * 100)}%</td><td>${r.quit}</td><td>${Math.round(r.secs)} с</td><td>${r.stars ? r.stars.toFixed(1) : '—'}</td><td>${r.help}/${r.extra}</td><td><b class="${r.bore >= 50 ? 'bad' : r.bore >= 30 ? 'mid' : ''}">${r.bore}</b></td></tr>`;
  achHead('Журнал боёв');
  $('achList').innerHTML = `<p class="next">Сверху самые скучные уровни. <b>Скука</b> растёт, когда из боя выходят, когда побеждают с запасом 40%+ ходов, когда мало каскадов и спецрун и когда ход длится дольше 4 секунд. «Помощь / +5» — сколько раз сработала скрытая помощь и честные «+5 ходов».</p>` +
    (rows.length ? `<table class="logt"><tr><th>Уровень</th><th>Боёв</th><th>Побед</th><th>Выходов</th><th>Время</th><th>★</th><th>Помощь / +5</th><th>Скука</th></tr>${rows.map(td).join('')}</table>` : '<p>Пока пусто: сыграйте несколько боёв.</p>') +
    `<div class="btns"><button id="logCopy">Скопировать журнал (JSON)</button><button id="logClear" class="ghost">Очистить</button></div>`;
  $('achDone').textContent = `${tot} ${plural(tot, 'бой', 'боя', 'боёв')}`;
  $('logCopy').onclick = () => { const j = JSON.stringify(META.log || []); (navigator.clipboard ? navigator.clipboard.writeText(j) : Promise.reject()).then(() => toast('Журнал скопирован: пришлите его в чат.'), () => prompt('Скопируйте журнал', j)); };
  $('logClear').onclick = () => { META.log = []; saveMeta(); logPage(); };
  $('achPage').classList.add('on'); $('achClose').focus();
}

// Заголовок страницы достижений/журнала (в старом index.html нет #achHead).
function achHead(t) { const h = $('achHead'); if (h) h.textContent = t; else { const d = $('achDone'), T = $('achTitle'); T.textContent = t + ' '; if (d) T.appendChild(d); } }

/* ---------- бой ---------- */
function startBattle() {
  bank();
  B = new Battle({cfg: runCfg, run, up: {...META.up, sk: META.skills}, rand, spMode: META.spMode});
  B.t0 = Date.now(); B.front = !!run.track && run.level === chAt(run.track);
  // Скрытая помощь: после двух поражений подряд на этом уровне доска чуть добрее. Игроку не говорим.
  if (((META.streak || {})[fightKey()] || 0) >= R.helpAfter) B.giveHelp();
  els.forEach(e => e.remove()); els.clear();
  infoHero = null; hoverHero = null; B.shownParty = B.party; readyPrev = [];
  { const lg = $('partyLag'); lg.style.transition = 'none'; lg.style.width = (B.party / B.maxP * 100) + '%'; lg.offsetWidth; lg.style.transition = ''; }
  B.shownHp = B.foeHp; hpAnim.v = null; $('fport').classList.remove('dead', 'struck', 'struck2');
  { const lag = $('foeHpLag'); lag.style.transition = 'none'; lag.style.width = '100%'; lag.offsetWidth; lag.style.transition = ''; }
  boardEl.style.setProperty('--w', B.W); boardEl.style.setProperty('--h', B.H);
  $('cellbg').innerHTML = Array.from({length: B.W * B.H}, (_, k) => `<div${B.isHole(k % B.W, Math.floor(k / B.W)) ? ' class="hole"' : ''}></div>`).join('');
  boardEl.classList.toggle('shaped', !!(B.L.map && B.L.map.some(l => l.includes('#')))); teleUI(true); woundSeen = B.woundedN();
  sel = null; hammer = false; $('preview').innerHTML = '';
  const L = B.L;
  $('foeName').textContent = L.name;
  const ch = !!run.track;
  if (ch) curCh = run.track;
  $('lvlName').textContent = ch ? `Глава ${chN(run.track)} · уровень ${run.level + 1} из ${D[run.track].length}` : `Бой ${run.level + 1} из ${D.levels.length}`;
  // Уровни главы показывают только те системы, которые игрок уже изучил.
  $('heroes').style.display = L.heroes === false ? 'none' : '';
  document.querySelector('.relic').style.display = L.relic === false ? 'none' : '';
  $('boost').style.display = L.boosters === false ? 'none' : '';
  $('boons').style.display = ch ? 'none' : '';
  renderMap();
  // Портрет врага из art.js; без него — старый силуэт.
  if (!$('fport').dataset.base) $('fport').dataset.base = $('fport').innerHTML;
  $('fport').innerHTML = window.ART && ART[L.art] ? ART[L.art] : $('fport').dataset.base;
  if ($('eyeL')) { $('eyeL').setAttribute('fill', L.eye); $('eyeR').setAttribute('fill', L.eye); $('foeBody').setAttribute('fill', L.body); }
  if (ch) say(L.teach ? `<em>Новое: ${L.teach.title}.</em> ${L.teach.text}` : `Впереди: <em>${L.name}</em>.`);
  else say(run.level === 0 ? 'Отряд выходит из деревни корги. <em>Соберите три руны в ряд</em>, чтобы ударить.' : `Впереди: <em>${L.name}</em>.` + (run.whisper ? ` Шёпот Тени: ${run.whisper}, Тени на старте больше.` : ''));
  render(); busy = false; ui(); armHint();
  showGoal();
}

/* ---------- цель боя ---------- */
// Цели на доске (L.goal). Без goal цель одна: победить врага.
const cells = n => plural(n, 'клетка', 'клетки', 'клеток');
const GOALS = {
  flies: {icon: () => OBJ_SVG.fly(), todo: L => `опустить ${L.flies} светлячков в нижний ряд.`, left: b => `Светлячки: ${b.fliesGot} / ${b.L.flies} спасено`, near: b => `не хватило ${b.goalLeft()} светлячка`, vict: 'Светлячки спасены!', done: 'светлячки спасены'},
  ice: {icon: () => '<span class="gi ice"></span>', todo: () => 'расколоть весь лёд на доске.', left: b => `Лёд: осталось ${b.goalLeft()} ${cells(b.goalLeft())}`, near: b => `осталось льда: ${b.goalLeft()} ${cells(b.goalLeft())}`, vict: 'Лёд расколот!', done: 'весь лёд расколот'},
  shadow: {icon: () => '<span class="gi shd"></span>', todo: () => 'выжечь всю Тень на доске.', left: b => `Тень: осталось ${b.goalLeft()} ${cells(b.goalLeft())}`, near: b => `осталось Тени: ${b.goalLeft()} ${cells(b.goalLeft())}`, vict: 'Тень рассеяна!', done: 'вся Тень выжжена'}
};
const rune = c => `<b style="color:${COL[c]}">${D.colors[c].name}</b>`;
function goalLine(L) {
  if (L.goal) return `Цель: ${GOALS[L.goal].todo(L)}`;
  if (L.weak == null) return 'Слабостей нет: бейте любыми рунами.';
  return `Слабость: ${rune(L.weak)} ×2 · ${D.heroes[L.weak].name}` + (L.resist != null ? ` <span class="rs">Устойчив: ${rune(L.resist)} ×½</span>` : '');
}
function teachHTML(t) {
  if (!t) return '';
  let pic = '';
  if (t.sp) pic = `<div class="tpic">${tileHTML({c: 0, sp: t.sp})}</div>`;
  if (t.ice) pic = `<div class="tpic">${tileHTML({c: 3, sp: null, ice: 2})}</div>`;
  if (t.obj) pic = `<div class="tpic">${tileHTML({c: t.obj.mine ? 2 : -1, sp: null, ...t.obj})}</div>`;
  if (t.web) pic = `<div class="tpic">${tileHTML({c: 1, sp: null})}<div class="webs" style="--w:1;--h:1"><div style="left:0;top:0"></div></div></div>`;
  if (t.heroes) pic = `<div class="legend">${D.heroes.map((h, i) => `<div><i>${gem(i)}</i>→ ${h.name}, ${h.role}</div>`).join('')}</div>`;
  return `<div class="teach">${pic}<div><b>Новое: ${t.title}</b><p>${t.text}</p></div></div>`;
}
// Перед боем показываем только новое: карточку новой механики (один раз на уровне).
// Остальное — короткая плашка на доске: номер уровня, враг и цвет слабости. Детали — в карточке врага по нажатию.
function showGoal() {
  const L = B.L, t = L.teach, key = fightKey();
  const fresh = t && !/^(Передышка|Экзамен)$/.test(t.title) && !(META.seen || {})[key];
  if (fresh) {
    (META.seen = META.seen || {})[key] = 1; saveMeta();
    return modal(run.track ? `Уровень ${run.level + 1}` : `Бой ${run.level + 1}`, '', {html: teachHTML(t)}, [], {label: 'В бой', fn: closeModal});
  }
  levelBanner();
}
function levelBanner() {
  const L = B.L, d = document.createElement('div');
  const chip = L.goal ? `<i class="chip">${GOALS[L.goal].icon()}<b>×${B.goalMax}</b></i>` : L.weak != null ? `<i class="chip">${gem(L.weak)}<b>×2</b></i>` : '';
  d.className = 'lvban'; d.innerHTML = `<small>${run.track ? `Уровень ${run.level + 1}` : `Бой ${run.level + 1}`}</small><b>${L.name}</b>${chip}`;
  boardEl.appendChild(d); setTimeout(() => d.remove(), reduce ? 900 : 1900);
  if (B.fresh && !B.startBarked) { B.startBarked = true; setTimeout(() => foeBark('start'), 900); }
}

/* ---------- Достижения ---------- */
const st = k => META.stats[k] || 0;
function achProgress(a) { return a.stat === 'ch1stars' ? chStars(false, 'chapter1') : st(a.stat); }
// Переносим счётчики боя в META один раз за бой.
function bank(extra) {
  if (!B || B.banked) return; B.banked = true;
  const c = B.cnt, S = META.stats;
  ['row', 'falcon', 'bomb', 'star', 'ice'].forEach(k => S[k] = (S[k] || 0) + c[k]);
  S.weak = Math.round((S.weak || 0) + c.weak);
  if (c.heroes.length === 5) S.team = (S.team || 0) + 1;
  Object.entries(extra || {}).forEach(([k, v]) => S[k] = (S[k] || 0) + v);
  saveMeta(); checkAch();
}
function checkAch() {
  META.ach = META.ach || [];
  const fresh = D.achievements.filter(a => !META.ach.includes(a.id) && achProgress(a) >= a.need);
  fresh.forEach(a => {
    META.ach.push(a.id);
    if (a.reward.kind === 'embers') META.embers += a.reward.n;
    if (a.gems) META.gems += a.gems;
    toast(`Достижение: <b>${a.name}</b> · ${a.reward.text}${a.gems ? ` · +${a.gems} ${AU}` : ''}`);
  });
  if (fresh.length) { saveMeta(); modeTabs(); walletUI(); }
}
const unlocked = id => (META.ach || []).some(x => D.achievements.find(a => a.id === x && a.reward.id === id));
let toastQ = Promise.resolve();
function toast(html) {
  toastQ = toastQ.then(() => new Promise(r => {
    const t = $('toast'); t.innerHTML = html; t.classList.add('on');
    setTimeout(() => { t.classList.remove('on'); setTimeout(r, 300); }, 2600);
  }));
}
function achPage() {
  const list = D.achievements.map(a => ({a, have: Math.min(a.need, achProgress(a)), done: (META.ach || []).includes(a.id)}));
  const next = list.filter(x => !x.done).sort((x, y) => y.have / y.a.need - x.have / x.a.need)[0];
  const kind = {embers: 'Медь', unlock: 'Доступ', trophy: 'Трофей'};
  const row = x => `<div class="ach${x.done ? ' done' : ''}">
      <div class="am">${x.done ? '✓' : Math.floor(x.have / x.a.need * 100) + '%'}</div>
      <div class="ab2"><b>${x.a.name}</b><span>${x.a.desc}</span>
        <div class="bar"><i style="width:${x.have / x.a.need * 100}%"></i></div><small>${x.have} / ${x.a.need}</small></div>
      <div class="rw k-${x.a.reward.kind}"><em>${kind[x.a.reward.kind]}</em>${x.a.reward.text}${x.a.gems ? `<i class="gm">+${x.a.gems} ${AU}</i>` : ''}</div></div>`;
  $('achList').innerHTML = (next ? `<p class="next">Ближайшее: <b>${next.a.name}</b> — ${next.a.desc.toLowerCase()} (${next.have}/${next.a.need}). Награда: ${next.a.reward.text}.</p>` : '<p class="next">Все достижения получены!</p>') + list.map(row).join('');
  achHead('Достижения');
  $('achDone').textContent = `${list.filter(x => x.done).length} из ${list.length}`;
  $('achPage').classList.add('on'); $('achClose').focus();
}

/* ---------- Глава 1 ---------- */
const R = D.rules;

/* ---------- Жизни (монетизация): -1 за проигрыш или выход из начатого боя, +1 каждые 30 минут ---------- */
const LIFE_MS = R.lifeRefillMin * 60000;
if (META.lives == null) { META.lives = R.livesMax; META.lifeTs = 0; }
let lockedGo = null;
function refill() {
  const now = Date.now();
  if (META.lives >= R.livesMax) { META.lifeTs = 0; return; }
  if (!META.lifeTs) META.lifeTs = now;
  const n = Math.floor((now - META.lifeTs) / LIFE_MS);
  if (n > 0) { META.lives = Math.min(R.livesMax, META.lives + n); META.lifeTs = META.lives >= R.livesMax ? 0 : META.lifeTs + n * LIFE_MS; saveMeta(); }
}
const mmss = ms => { const s = Math.max(0, Math.ceil(ms / 1000)); return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`; };
function livesUI() {
  refill();
  const full = META.lives >= R.livesMax, el = $('lives');
  el.classList.toggle('full', full);
  el.innerHTML = `<span class="hrt${META.lives ? '' : ' empty'}">♥</span>${META.lives}/${R.livesMax}<small>${full ? 'полные' : '+1 через ' + mmss(META.lifeTs + LIFE_MS - Date.now())}</small>`;
  el.setAttribute('aria-label', `Жизни: ${META.lives} из ${R.livesMax}` + (full ? '' : `, следующая через ${mmss(META.lifeTs + LIFE_MS - Date.now())}`));
  // Ждали жизнь — как только она появилась, продолжаем.
  if (lockedGo && META.lives > 0) { const g = lockedGo; lockedGo = null; closeModal(); g(); }
}
function loseLife(why) {
  refill();
  if (META.lives >= R.livesMax) META.lifeTs = Date.now();
  META.lives = Math.max(0, META.lives - 1); META.stats.livesLost = (META.stats.livesLost || 0) + 1; saveMeta();
  const el = $('lives'); el.classList.remove('bump'); el.offsetWidth; el.classList.add('bump');
  toast(`<b>−1 ♥</b> ${why}. Осталось ${META.lives} из ${R.livesMax}.`);
  livesUI();
}
// Начать бой можно, только если есть жизнь. Иначе — окно «Жизни кончились».
function withLife(go) {
  refill();
  if (META.lives > 0) return go();
  if (!B) go();
  noLives(go);
}
function noLives(go) {
  busy = true; lockedGo = go;
  const next = mmss(META.lifeTs + LIFE_MS - Date.now());
  modal('Жизни кончились', '♡♡♡♡♡', `Новая жизнь через ${next}, все ${R.livesMax} восстановятся за ${Math.round((R.livesMax - META.lives) * R.lifeRefillMin / 60 * 10) / 10} ч. Можно подождать или пополнить жизни.`,
    [{html: `<b>Пополнить до ${R.livesMax} ♥ · ${EC.price.lives} ${AU}</b>у вас ${META.gems} ${AU}`, fn: () => pay(EC.price.lives, () => { META.lives = R.livesMax; META.lifeTs = 0; META.stats.livesBought = (META.stats.livesBought || 0) + 1; saveMeta(); livesUI(); }, () => noLives(go))},
     {html: `<b>+1 ♥ · ${EC.price.life} ${AU}</b>сыграть ещё одну попытку`, fn: () => pay(EC.price.life, () => { META.lives = 1; saveMeta(); livesUI(); }, () => noLives(go))},
     {html: '<b>Попросить жизнь у друзей</b>будет в игре; здесь даёт 1 ♥', fn: () => { META.lives = 1; saveMeta(); livesUI(); }}],
    {label: 'Подождать', ghost: true, fn: () => { closeModal(); say(`Отряд отдыхает. <em>Новая жизнь через ${mmss(META.lifeTs + LIFE_MS - Date.now())}</em>, бой начнётся сам.`); }});
}
// Выход из начатого боя тоже стоит жизнь (как в Candy Crush), чтобы не сбрасывать неудачную доску бесплатно.
function abandonCheck() { if (B && B.status === 'play' && !B.fresh && !lockedGo) { logFight('quit'); loseLife('за выход из начатого боя'); } }
addEventListener('pagehide', () => { if (B && B.status === 'play' && !B.fresh) { logFight('quit'); } });
setInterval(livesUI, 1000);
function starsFor(b) { return b.moves >= b.L.moves * R.starMoves[1] ? 3 : b.moves >= b.L.moves * R.starMoves[0] ? 2 : 1; }
// Звёзды главы; withoutBoss — только уровни до босса.
// Главы: прогресс глав хранится в META.ch1/ch1stars, META.ch2/ch2stars и т.д.
// ТЕСТ (убрать перед релизом): все уровни открыты, кнопка «Пройти на ★★★». Вся логика — в блоке «ТЕСТ» в конце файла.
const testOn = () => META.test !== false;
const chN = t => D.chapters.findIndex(c => c.id === t) + 1;
const chKey = t => 'ch' + chN(t);
const chInfo = t => D.chapters.find(c => c.id === t);
const chAt = t => META[chKey(t)] || 0;
const chArr = t => META[chKey(t) + 'stars'] || (META[chKey(t) + 'stars'] = []);
// Следующая глава открывается победой над боссом предыдущей.
const chOpen = t => testOn() || chN(t) <= 1 || chAt(D.chapters[chN(t) - 2].id) >= D[D.chapters[chN(t) - 2].id].length;
let curCh = META.track && D[META.track] ? META.track : 'chapter1';
function chStars(withoutBoss, t = curCh) { return D[t].slice(0, withoutBoss ? -1 : undefined).reduce((a, _, k) => a + (chArr(t)[k] || 0), 0); }
function bossOpen(t = curCh) { return testOn() || chStars(true, t) >= chInfo(t).bossStars; }
function startChapterLevel(i, t = curCh) {
  const C = D[t];
  if (i === C.length - 1 && !bossOpen(t)) {
    modal(`${C[i].name} ждёт`, '', `${C[i].name} не выйдет к слабому отряду. Нужно ${chInfo(t).bossStars}★ на уровнях 1–${C.length - 1}, сейчас ${chStars(true, t)}★. Три звезды дают уровни, пройденные с запасом ходов.`, [], {label: 'Понятно', fn: closeModal});
    return;
  }
  abandonCheck();
  withLife(() => {
    curCh = t; META.track = t;
    META.mode = 'chapter'; saveMeta();
    runCfg = {...DEFAULT_CFG};
    run = newRun(META.up); run.track = t; run.level = i; run.boost = META.boost;
    // Здоровье отряда переходит между уровнями главы: только на новом уровне (переигровка старых — с полным).
    const hp = (META.party || {})[t];
    if (i === chAt(t) && i > 0 && hp != null) run.partyHp = Math.max(R.minStartHp, hp);
    modeTabs();
    startBattle();
  });
}
function renderMap() {
  const box = $('chMap');
  if (!run || !run.track) { box.style.display = 'none'; return; }
  box.style.display = '';
  const C = D[curCh], info = chInfo(curCh), at = chAt(curCh), arr = chArr(curCh);
  const tabs = `<div class="chtabs">${D.chapters.map(c => `<button data-ch="${c.id}" class="${c.id === curCh ? 'on' : ''}" ${chOpen(c.id) ? '' : 'disabled'} title="${c.title}">${c.title.split(':')[0]}${chOpen(c.id) ? '' : ' 🔒'}</button>`).join('')}<span>${info.title.split(': ')[1] || ''}</span></div>`;
  box.innerHTML = tabs + C.map((L, i) => {
    const gate = L.boss && !bossOpen();
    const open = (testOn() || i <= at) && !gate, st = arr[i] || 0, cur = i === run.level && run.track === curCh;
    if (gate && i <= at) return `<button class="node boss gate" data-l="${i}" title="Нужно ${info.bossStars}★ на уровнях 1–${C.length - 1}"><b>${i + 1}</b><small>${chStars(true)}/${info.bossStars}★</small></button>`;
    return `<button class="node${cur ? ' cur' : ''}${L.boss ? ' boss' : ''}" data-l="${i}" ${open ? '' : 'disabled'} title="${L.name}${L.teach ? ' · новое: ' + L.teach.title : ''}${L.boss ? ` · нужно ${info.bossStars}★` : ''}"><b>${i + 1}</b><small>${st ? '★'.repeat(st) : open ? '' : (L.boss ? info.bossStars + '★' : '🔒')}</small></button>`;
  }).join('') + `<div class="chstars">★ ${chStars()} / ${C.length * 3}<span>Босс: ${info.bossStars}★ · Все звёзды: +${info.allStarsEmbers} меди и трофей</span></div>`;
}
function modeTabs() {
  $('modeCh').classList.toggle('on', META.mode === 'chapter');
  $('modeRun').classList.toggle('on', META.mode === 'run');
  $('modeRun').textContent = unlocked('run') ? 'Поход' : 'Поход 🔒';
}

function startRun() {
  abandonCheck();
  withLife(() => {
    META.mode = 'run'; saveMeta(); modeTabs();
    runCfg = cfg();
    run = newRun(META.up);
    META.stats.runs++; saveMeta();
    startBattle();
  });
}

async function doSwap(a, b) {
  if (busy) return;
  const why = B.canSwap(a, b);
  if (why === 'shadow' || why === 'ice' || why === 'rock') sfx('bad');
  if (why === 'root') { say('Руну держат корни. <em>Соберите совпадение рядом</em>, чтобы перерубить корень, или разбейте Сердце древня.'); sfx('bad'); return; }
  if (why === 'rock') { say('Валун и котёл не сдвинуть. <em>Собирайте совпадения рядом</em>: каждое откалывает кусок.'); return; }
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
  sfx('swap');
  if (!r.ok) { render(r.swapped); await sleep(180); sfx('bad'); render(r.back); await sleep(180); busy = false; ui(); return; }
  await play(r.steps);
  const cascades = Math.max(0, ...r.steps.map(s => s.cascade || 0));
  sayAll(r.msgs, cascades >= 3 ? rand.pick(QUIPS.combo) : null);
  if (cascades >= 3 && Math.random() < .6) heroBark('combo');
  if (r.msgs.some(m => m.includes('урона.'))) say(r.msgs.join(' ') + ' ' + rand.pick(QUIPS.hurt));
  // Ждём, пока долетят последние снаряды; при победе даём досмотреть, как враг падает.
  if (B.status === 'win') { await sleep(SHOT_MS); await victoryFx(); }
  await sleep(B.status === 'win' ? 800 : SHOT_MS - 150);
  if (B.heal) { floatHeal(B.heal); sfx('bubble'); }
  B.shownHp = B.foeHp; ui();
  if (B.strike) await enemyStrike(B.strike);
  after();
}

function after() {
  B.shownParty = B.party; teleUI(); woundNews();
  render(); setTimeout(armHint, 0);
  if (B.status === 'win') return win();
  if (B.status === 'lose') return lose();
  busy = false; ui();
}

async function act(res, from) {
  if (!res) return;
  busy = true; ui();
  const hits = res.hits || [], c = from && from.dataset.h != null ? +from.dataset.h : 4;
  sfx(from && from.id === 'relicBtn' ? 'relic' : c === 2 ? 'magic' : 'hero');
  // Удары героя и Реликвии летят от их кнопки, по одному.
  hits.forEach((h, k) => {
    setTimeout(() => { if (from && !reduce) shot(from.getBoundingClientRect(), c, hits.length === 1, 0); setTimeout(() => hitFoe(h, c === B.L.weak ? 1 : 0, c), reduce ? 0 : SHOT_MS); }, k * 150);
  });
  sayAll(res.msgs);
  if (hits.length) await sleep(hits.length * 150 + SHOT_MS);
  await play(res.steps || []);
  if (B.status === 'win') await victoryFx();
  await sleep(B.status === 'win' ? 800 : 60);
  B.shownHp = B.foeHp; ui();
  after();
}

/* ---------- конец боя, Поход, Убежище ---------- */
function modal(title, stars, text, choices, btn) {
  $('mTitle').textContent = title; $('mStars').innerHTML = [...(stars || '')].map((c, k) => `<i class="${c === '★' ? 'on' : ''}" style="animation-delay:${200 + k * 260}ms">${c}</i>`).join('');
  [...(stars || '')].forEach((c, k) => { if (c === '★') setTimeout(() => sfx('ready', {rate: 1 + k * .15, gap: 0}), 200 + k * 260); }); if (text && text.html) $('mText').innerHTML = text.html; else $('mText').textContent = text;
  const box = $('mChoices'); box.innerHTML = '';
  (choices || []).forEach(c => {
    const b = document.createElement('button'); b.innerHTML = c.html; b.disabled = !!c.disabled;
    b.addEventListener('click', c.fn); box.appendChild(b);
  });
  $('mBtn').style.display = btn ? '' : 'none';
  if (btn) { $('mBtn').textContent = btn.label; $('mBtn').onclick = btn.fn; $('mBtn').classList.toggle('ghost', !!btn.ghost); }
  $('modal').classList.add('on');
  (box.querySelector('button:not([disabled])') || $('mBtn')).focus();
}
const closeModal = () => { $('modal').classList.remove('on'); if (typeof armHint === 'function') setTimeout(armHint, 0); if (B && B.fresh && B.status === 'play' && !B.startBarked) { B.startBarked = true; setTimeout(() => foeBark('start'), 350); } };

function win() {
  sfx('win');
  busy = true; hammer = false; ui();
  const fin = B.finaleEmbers(), L = B.L, e = L.embers + fin;
  const stars = starsFor(B);
  logFight('win'); if (META.streak) delete META.streak[fightKey()];
  const beat = L.goal ? `${L.name}: ${GOALS[L.goal].done}.` : `${L.name} повержен.`;
  // Привал: здоровье отряда после победы на новом уровне переходит на следующий (+campHeal), после босса — полное.
  let hpTxt = '';
  if (run.track && B.front) {
    META.party = META.party || {};
    if (run.level === D[run.track].length - 1) delete META.party[run.track];
    else { const ch = R.campHeal + (META.skills[3] >= 2 ? 10 : 0), nh = Math.min(B.maxP, Math.max(0, B.party) + ch); META.party[run.track] = nh; hpTxt = ` Отряд: ❤ ${nh}/${B.maxP} (+${ch} на привале).`; }
  }
  const finTxt = (hpTxt) + (fin ? ` Финал: ${B.moves} ${plural(B.moves, 'ход', 'хода', 'ходов')} в запасе ${plural(B.moves, 'дал', 'дали', 'дали')} +${fin} ${plural(fin, 'медная монета', 'медные монеты', 'медных монет')}.` : '');
  if (run.track) {
    const t = run.track, C = D[t], info = chInfo(t), k = chKey(t), arr = chArr(t);
    const i = run.level, last = i === C.length - 1, before = arr[i] || 0;
    arr[i] = Math.max(before, stars);
    bank({[k + 'won']: 1, [k + 'boss']: last ? 1 : 0, pureBoss: last && !B.cnt.relic ? 1 : 0});
    META.embers += e; META.stats.levels++;
    META[k] = Math.max(chAt(t), Math.min(i + 1, C.length));
    let bonus = '';
    if (!META[k + 'trophy'] && chStars(false, t) === C.length * 3) { META[k + 'trophy'] = true; META.embers += info.allStarsEmbers; bonus = ` Все ${C.length * 3} звёзд главы! +${info.allStarsEmbers} меди и трофей.`; }
    saveMeta(); renderMap();
    const starTxt = '★'.repeat(stars) + '☆'.repeat(3 - stars);
    // Переигрывать предлагаем, только если звёзд меньше трёх, и как второстепенное действие.
    // «К карте» открывает Карту пути, отряд проходит по тропе к следующему уровню.
    const toMap = {label: 'К карте', ghost: true, fn: () => { closeModal(); mapScreen({walk: true}); }};
    const replayC = stars < 3 ? [{html: `<b>Переиграть за ★★★</b>оставьте ${Math.ceil(L.moves * R.starMoves[1])} ходов`, fn: () => { closeModal(); startChapterLevel(i, t); }}] : [];
    const replay = toMap;
    const nextCh = D.chapters[chN(t)];
    if (last) return modal(`${info.title.split(':')[0]} пройдена`, starTxt, `${beat} +${e} медных монет.${finTxt}${bonus}` + (nextCh ? ` Открыта ${nextCh.title}: новые враги и предметы на доске.` : ' Это последняя глава прототипа.'),
      [...(nextCh ? [{html: `<b>${nextCh.title}</b>уровень 1: ${D[nextCh.id][0].name}`, fn: () => { closeModal(); goNext(0, nextCh.id); }}] : []), ...replayC,
       {html: '<b>Начать Поход</b>4 боя подряд, Дары, Убежище', fn: () => { closeModal(); startRun(); }}], replay);
    const next = C[i + 1];
    if (i + 1 === C.length - 1 && !bossOpen(t)) {
      const need = info.bossStars - chStars(true, t), worst = C.slice(0, -1).map((_, k) => k).filter(k => (arr[k] || 0) < 3);
      return modal('Победа', starTxt, `${beat} +${e} медных монет.${finTxt}${bonus} Чтобы выйти к боссу, нужно ${info.bossStars}★ на уровнях 1–${C.length - 1}. Не хватает ${need}★: переиграйте уровни, где меньше трёх звёзд.`,
        worst.slice(0, 3).map(k => ({html: `<b>Уровень ${k + 1}: ${'★'.repeat(arr[k] || 0)}${'☆'.repeat(3 - (arr[k] || 0))}</b>${C[k].name}`, fn: () => { closeModal(); startChapterLevel(k, t); }})), toMap);
    }
    return modal('Победа', starTxt, `${beat} +${e} медных монет.${finTxt}${bonus}` + (next.teach ? ` Дальше: ${next.name}. Новое: ${next.teach.title}.` : ''),
      [{html: `<b>Дальше: уровень ${i + 2}</b>${next.name}`, fn: () => { closeModal(); goNext(i + 1, t); }}, ...replayC], replay);
  }
  run.runEmbers += e; META.embers += e; META.stats.levels++; META.stats.best = Math.max(META.stats.best, run.level + 1); saveMeta();
  const starTxt = '★'.repeat(stars) + '☆'.repeat(3 - stars);
  if (run.level === D.levels.length - 1) {
    bank({runsWon: 1, darkRun: run.whisper >= 8 ? 1 : 0});
    return modal('Поход пройден', starTxt, `${beat} +${e} медных монет.${finTxt} За весь Поход ${run.runEmbers}. Отряд возвращается в Убежище, отдых сбрасывает Шёпот Тени (был ${run.whisper}).`, [], {label: 'В Убежище', fn: shelter});
  }
  modal('Победа', starTxt, `${beat} +${e} медных монет.${finTxt} Выберите Дар: он действует до конца Похода.`,
    boonChoices(run, META.up, rand).map(b => ({html: `<b>${b.name}</b>${b.desc}`, fn: () => { run.boons.push(b.id); run.level++; closeModal(); startBattle(); }})), null);
}

function lose() {
  sfx('lose');
  busy = true; hammer = false; ui();
  const n = run.boost.breath || 0;
  const key = fightKey(); META.streak = META.streak || {}; META.streak[key] = (META.streak[key] || 0) + 1;
  logFight('lose');
  // Честные «+5 ходов»: только если врагу осталось ≤10% жизней (или не хватило одного светлячка), один раз за бой.
  const near = B.nearWin(), left = B.L.goal ? GOALS[B.L.goal].near(B) : `врагу осталось ${Math.ceil(B.foeHp)} из ${B.foeMax} жизней`;
  const extra = near ? [{html: `<b>+${R.nearWinMoves} ходов · ${EC.price.moves} ${AU}</b>${left}; один раз за бой`, fn: () => pay(EC.price.moves, () => {
    unlogFight(); META.streak[key]--; META.stats.extra = (META.stats.extra || 0) + 1; saveMeta();
    B.extraMoves(); say(`Ещё ${R.nearWinMoves} ходов. <em>${left[0].toUpperCase() + left.slice(1)}</em>, добейте!`); closeModal(); busy = false; ui(); }, relose)}] : [];
  const relose = () => { META.streak[key]--; unlogFight(); lose(); };
  const breath = () => { unlogFight(); META.streak[key]--; run.boost.breath--; META.stats.boosters++; saveMeta(); B.secondWind(); B.shownParty = B.party; say('Второе дыхание: <em>+5 ходов и +30 здоровья.</em> Бой продолжается.'); closeModal(); busy = false; ui(); };
  if (run.track) {
    const i = run.level;
    return modal(near ? 'Почти!' : 'Не вышло', '', B.reason + (near ? ` До победы рукой подать: ${left}.` : '') + ' Попробуйте ещё раз: на этом уровне всё решает навык.' + (B.L.teach ? ` Подсказка: ${B.L.teach.text}` : ''),
      [...(B.L.boosters === false ? extra : [...extra, n > 0 ? {html: `<b>Второе дыхание (есть ${n})</b>+5 ходов и +30 здоровья`, fn: breath} : {html: `<b>Второе дыхание · ${EC.price.breath} ${AU}</b>+5 ходов и +30 здоровья`, fn: () => pay(EC.price.breath, () => { run.boost.breath = 1; META.stats.bought++; breath(); }, relose)}]),
       {html: '<b>К карте</b>−1 ♥ за проигрыш', fn: () => { closeModal(); loseLife('за проигрыш'); mapScreen(); }}],
      {label: `Ещё раз (−1 ♥, осталось ${Math.max(0, META.lives - 1)})`, fn: () => { closeModal(); loseLife('за проигрыш'); startChapterLevel(i); }});
  }
  modal(near ? 'Почти!' : 'Отряд дрогнул', '', B.reason + (near ? ` До победы рукой подать: ${left}.` : '') + ' Можно продолжить бой или закончить Поход: Медные монеты останутся.', [...extra,
    n > 0 ? {html: `<b>Второе дыхание (есть ${n})</b>+5 ходов и +30 здоровья, бой продолжается`, fn: breath}
          : {html: `<b>Второе дыхание · ${EC.price.breath} ${AU}</b>+5 ходов и +30 здоровья, бой продолжается`, fn: () => pay(EC.price.breath, () => { run.boost.breath = 1; META.stats.bought++; breath(); }, relose)}
  ], {label: 'Закончить Поход (−1 ♥)', fn: () => { loseLife('за проигранный Поход'); endRun(); }});
}

function endRun() {
  META.embers += D.rules.runConsolationEmbers; saveMeta();
  modal('Поход окончен', '', `Отряд возвращается в Убежище. Медь за Поход: ${run.runEmbers} и ещё ${D.rules.runConsolationEmbers} за смелость. Дары сгорают, улучшения остаются.`, [], {label: 'В Убежище', fn: shelter});
}

function shelter() {
  modal('Убежище', '', `Медные монеты: ${META.embers}. Улучшения действуют во всех следующих Походах.`,
    D.upgrades.map(u => {
      const l = upL(u.id), cost = D.upgradeCost[l], max = l >= u.max;
      return {html: `<b>${u.name} ${l}/${u.max}</b>${u.desc}${max ? ' · максимум' : ' · цена ' + cost}`, disabled: max || META.embers < cost,
        fn: () => { META.embers -= cost; META.up[u.id] = l + 1; saveMeta(); shelter(); }};
    }),
    {label: 'Начать новый Поход', fn: () => { closeModal(); startRun(); }});
}

function buyMenu() {
  if (busy) return;
  // Бустеры — только за медь, которую дают за бои. Золото тратится на жизни и продолжение боя.
  const c = EC.price.boosterCu;
  modal('Лавка бустеров', '', {html: `Бустер стоит ${c} ${CU}. У вас ${META.embers} ${CU}.`},
    D.boosters.filter(b => b.id !== 'breath').map(b => ({html: `<b>${ico(b.id)} ${b.name} · ${c} ${CU}</b>${b.desc} (сейчас ${run.boost[b.id] || 0})`, disabled: META.embers < c,
      fn: () => { META.embers -= c; run.boost[b.id] = (run.boost[b.id] || 0) + 1; META.stats.bought++; saveMeta(); sfx('coin', {gap: 0}); buyMenu(); ui(); }})),
    {label: 'Готово', fn: () => { closeModal(); ui(); }});
}

/* ---------- экономика: Медь (мягкая валюта), Золото (жёсткая), навыки героев ---------- */

function walletUI() {
  let w = $('wallet');
  if (!w && $('lives')) { w = document.createElement('button'); w.id = 'wallet'; w.className = 'wallet'; $('lives').before(w); w.addEventListener('click', () => { if (!busy || $('modal').classList.contains('on')) shop(); }); }
  if (w) { w.innerHTML = `<span>${CU}${META.embers}</span><span>${AU}${META.gems}</span>`; w.setAttribute('aria-label', `Медные монеты ${META.embers}, золото ${META.gems}. Открыть лавку`); }
}
// Покупка за золото: хватает — платим и делаем, не хватает — открываем лавку, а после неё возвращаемся (back).
function pay(cost, fn, back) {
  if (META.gems >= cost) { META.gems -= cost; META.stats.gemsSpent = (META.stats.gemsSpent || 0) + cost; saveMeta(); walletUI(); sfx('coin', {gap: 0}); fn(); return; }
  shop(`Не хватает ${cost - META.gems} ${AU}.`, back);
}
function shop(note, back) {
  const close = back ? {label: '← Назад', fn: back} : {label: 'Готово', fn: () => { closeModal(); if (B && B.status === 'play') busy = false; ui && B && ui(); }, ghost: true};
  const again = () => shop('', back);
  modal('Лавка', '', {html: `${note ? `<b class="warn">${note}</b><br>` : ''}<span class="wal">${CU} Медные монеты: <b>${META.embers}</b> — за игру, тратятся на навыки отряда и бустеры.<br>${AU} Золотые монеты: <b>${META.gems}</b> — за достижения и покупки, тратятся на жизни и продолжение боя.</span>`},
    [...EC.packs.map(p => ({html: `<b>${AU} ${p.gems}${p.tag ? ` <i class="tag">${p.tag}</i>` : ''} · ${p.usd}</b>за деньги; в прототипе — бесплатно (тест)`,
       fn: () => { META.gems += p.gems; META.stats.packs = (META.stats.packs || 0) + 1; saveMeta(); walletUI(); sfx('confetti'); toast(`+${p.gems} ${AU}`); again(); }})),
     ...EC.exchange.map(x => ({html: `<b>Обмен: ${x.gems} ${AU} → ${x.embers} ${CU}</b>Медь можно потратить на навыки отряда`, disabled: META.gems < x.gems,
       fn: () => pay(x.gems, () => { META.embers += x.embers; saveMeta(); walletUI(); sfx('coinflip'); toast(`+${x.embers} ${CU}`); again(); })})),
     {html: '<b>Навыки отряда →</b>новые умения героев за медь', fn: () => skills(() => shop(note, back))}],
    close);
}
function skills(back) {
  const cost = D.skillCost;
  modal('Навыки отряда', '', {html: `${CU} Медные монеты: <b>${META.embers}</b>. Навыки открываются по порядку и действуют во всех боях.`},
    D.heroes.map((h, i) => {
      const l = META.skills[i], tree = D.heroSkills[i], nx = tree[l], c = cost[l];
      const dots = tree.map((t, k) => `<i class="${k < l ? 'on' : ''}" title="${t.name}: ${t.desc}"></i>`).join('');
      return {html: `<span class="skp">${window.ART && ART[h.art] ? ART[h.art] : ''}</span><b>${h.name} <span class="dots">${dots}</span></b>${nx ? `${nx.name}: ${nx.desc} · <b class="pr">${c} ${CU}</b>` : 'все навыки открыты'}`,
        disabled: !nx || META.embers < c,
        fn: () => { META.embers -= c; META.skills[i]++; saveMeta(); walletUI(); sfx('magic', {gap: 0}); toast(`${h.name}: ${nx.name}`); skills(back); }};
    }),
    back ? {label: '← Назад', fn: back} : {label: 'Готово', fn: () => { closeModal(); }, ghost: true});
  const n = D.heroes.findIndex((h, i) => D.heroSkills[i][META.skills[i]] && META.embers < cost[META.skills[i]]);
  if (n >= 0 && !$('mChoices').querySelector('button:not([disabled])')) $('mText').innerHTML += `<br><small>Не хватает меди: проходите уровни или обменяйте золото в лавке.</small>`;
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
  star: 'Звёздный Свет: поменяйте с любой руной, и он <em>уберёт все руны её цвета</em>. Поменяйте со спецруной, и все руны её цвета <em>станут такими же спецрунами</em>.'
};
const TIPS_CC = {
  row: 'Стрела (режим Candy Crush): срабатывает, только если <em>собрать её в ряд</em> с рунами её цвета. Очистит <em>весь ряд</em>.',
  col: 'Стрела (режим Candy Crush): срабатывает, только если <em>собрать её в ряд</em> с рунами её цвета. Очистит <em>весь столбец</em>.',
  bomb: 'Печать (режим Candy Crush): срабатывает, только если <em>собрать её в ряд</em>, и взрывается 3×3.',
  falcon: 'Сокол: срабатывает в совпадении, бьёт крестом вокруг себя и <em>летит к самой важной цели</em>: льду, Тени или руне слабого цвета врага.',
  star: TIPS.star
};
const TIPS_DIR = {...TIPS, row: 'Стрела: сдвиньте в любую сторону, и она <em>полетит туда до края</em>, очищая руны на пути.'};
TIPS_DIR.col = TIPS_DIR.row;
const ELEM_TIP = ' <b>Стихийный след:</b> спецруна Листа заряжает всех героев, Камня бьёт лёд и предметы дважды, Пламени усиливает урон, Воды лечит отряд, Звезды отнимает ход у врага.';
const tipFor = sp => { const t = (META.spMode === 'cc' ? TIPS_CC : META.spMode === 'dir' ? TIPS_DIR : TIPS)[sp]; return t && sp !== 'star' && D.rules.spElem ? t + ELEM_TIP : t; };
// Клетки, которые заденет сдвиг спецруны из (x,y) в сторону (dx,dy). Без комбо: только сама спецруна.
function previewCells(x, y, dx, dy) {
  const t = B.board[y][x], nx = x + dx, ny = y + dy, out = [];
  if (!t || !B.inside(nx, ny)) return out;
  if (META.spMode === 'cc' && t.sp !== 'star') {
    // Candy Crush: показываем линию, которую очистит спецруна, если сдвиг соберёт её в ряд.
    const B2 = B; B2.swapRaw(x, y, nx, ny); const ok = B2.findRuns().some(r => r.dir !== 'sq' && r.cells.some(([a, b]) => a === nx && b === ny)); B2.swapRaw(x, y, nx, ny);
    if (!ok) return out;
    if (t.sp === 'row') for (let i = 0; i < B.W; i++) out.push([i, ny]);
    if (t.sp === 'col') for (let i = 0; i < B.H; i++) out.push([nx, i]);
    if (t.sp === 'bomb') for (let a = -1; a <= 1; a++) for (let b = -1; b <= 1; b++) if (B.inside(nx + a, ny + b)) out.push([nx + a, ny + b]);
    return out;
  }
  if ((t.sp === 'row' || t.sp === 'col') && META.spMode === 'dir') { for (let k = 0; B.inside(nx + dx * k, ny + dy * k); k++) out.push([nx + dx * k, ny + dy * k]); return out; }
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
  if (t && tipFor(t.sp)) say(tipFor(t.sp) + (META.spMode === 'cc' && t.sp !== 'star' ? '' : ' Сдвиньте её, и подсветка покажет, что она заденет.'));
  showPreview(null);
});
// Переключатель режима спецрун для плейтеста. Действует сразу, в текущем бою.
function spModeUI() { document.querySelectorAll('#spMode button').forEach(b => b.setAttribute('aria-checked', String(b.dataset.m === (META.spMode || 'cc')))); }
$('spMode').addEventListener('click', e => {
  const b = e.target.closest('[data-m]'); if (!b) return;
  META.spMode = b.dataset.m; saveMeta(); spModeUI();
  if (B) { B.spMode = META.spMode; if (!B.hasMove()) B.shuffle(); render(); }
  say({swipe: 'Режим «Свайп по оси»: Стрела от сдвига бьёт всю линию по оси свайпа, Печать взрывается на новом месте.', dir: 'Режим «В сторону свайпа»: Стрела летит только туда, куда её сдвинули, до края доски.', cc: 'Основной режим: спецруна срабатывает, только когда её соберут в ряд. Направление Стрелы задано при создании (видно по иконке), просто так её не сдвинуть.'}[META.spMode]);
});
spModeUI();
// Телефон: вкладка «Настройки» показывает Лабораторию, правила и тестовые переключатели вместо игры.
const mobile = matchMedia('(max-width: 899px)');
function placeTest() {
  const sp = $('spMode'), lab = document.querySelector('.side .lab');
  if (mobile.matches && sp.parentElement !== lab) lab.appendChild(sp);
  if (!mobile.matches && sp.parentElement === lab) boardEl.parentElement.insertBefore(sp, boardEl);
}
function setTab(on) { document.body.classList.toggle('tab-set', on); $('setBtn').setAttribute('aria-pressed', String(on)); if (on) scrollTo(0, 0); }
$('setBtn').addEventListener('click', () => setTab(!document.body.classList.contains('tab-set')));
['modeCh', 'modeRun', 'achBtn'].forEach(id => $(id).addEventListener('click', () => setTab(false)));
mobile.addEventListener('change', placeTest); placeTest();
// Наведение мышью подсвечивает руны героя. На касание подсветка не «залипает»: её включает и выключает карточка героя.
const syncFocus = () => { boardEl.dataset.focus = infoHero != null ? infoHero : hoverHero != null ? hoverHero : ''; };
$('heroes').addEventListener('pointerover', e => { if (e.pointerType !== 'mouse') return; const b = e.target.closest('[data-h]'); hoverHero = b ? +b.dataset.h : null; syncFocus(); });
$('heroes').addEventListener('pointerleave', () => { hoverHero = null; syncFocus(); });
// Заряженный герой — нажатие применяет умение. Незаряженный — открывает карточку «что делает и чем заряжается».
$('heroes').addEventListener('click', e => {
  const b = e.target.closest('[data-h]'); if (!b || b.disabled) return;
  const i = +b.dataset.h, ok = b.getAttribute('aria-disabled') === 'false';
  if (ok && !busy) { heroInfo(null); act(B.useHero(i), b); return; }
  heroInfo(infoHero === i ? null : i);
});
$('heroInfo').addEventListener('click', e => { if (e.target.closest('.x')) heroInfo(null); });
// Тап в любое другое место закрывает карточку.
addEventListener('pointerdown', e => { if (infoHero != null && !e.target.closest('#heroes, #heroInfo')) heroInfo(null); }, true);
$('relicQ').addEventListener('click', () => relicInfo(!infoRelic));
$('relicInfo').addEventListener('click', e => { if (e.target.closest('.x')) relicInfo(false); });
// Тап по панели Реликвии (кроме кнопки, когда она готова) тоже открывает подсказку.
$('relicBox').addEventListener('click', e => { if (!e.target.closest('#relicQ, #relicInfo, #relicBtn:not(:disabled)')) relicInfo(!infoRelic); });
addEventListener('pointerdown', e => { if (infoRelic && !e.target.closest('#relicBox')) relicInfo(false); }, true);
$('relicBtn').addEventListener('click', () => {
  if (busy) return;
  relicInfo(false);
  const r = B.useRelic();
  if (r) { META.stats.relic++; saveMeta(); }
  act(r, $('relicBtn'));
});
$('boost').addEventListener('click', e => {
  if (e.target.closest('#buyBtn')) return buyMenu();
  const b = e.target.closest('[data-b]'); if (!b || busy) return;
  if (b.dataset.b === 'hammer') { hammer = !hammer; say(hammer ? 'Молот готов: <em>нажмите на руну или клетку Тени.</em>' : 'Молот убран.'); ui(); return; }
  const r = B.useBooster(b.dataset.b);
  if (r) { META.stats.boosters++; saveMeta(); }
  act(r);
});
/* ---------- подсказка хода после бездействия (как в Candy Crush) ---------- */
const HINT_MS = 5000;
let idleT = 0;
function clearHint() { document.querySelectorAll('.tile.nudge').forEach(e => { e.classList.remove('nudge'); e.style.removeProperty('--hx'); e.style.removeProperty('--hy'); }); }
function showHint() {
  if (!B || busy || B.status !== 'play' || $('modal').classList.contains('on')) return;
  const m = Bot.bestMove(B); if (!m) return;
  const [[x1, y1], [x2, y2]] = m;
  // Две руны хода покачиваются навстречу друг другу.
  [[x1, y1, x2 - x1, y2 - y1], [x2, y2, x1 - x2, y1 - y2]].forEach(([x, y, dx, dy]) => {
    const e = els.get(B.board[y][x].id); if (!e) return;
    e.style.setProperty('--hx', dx * 12 + '%'); e.style.setProperty('--hy', dy * 12 + '%'); e.classList.add('nudge');
  });
}
function armHint() { clearTimeout(idleT); clearHint(); if (B && B.status === 'play' && !busy) idleT = setTimeout(showHint, HINT_MS); }
boardEl.addEventListener('pointerdown', armHint, true);
$('hintBtn').addEventListener('click', () => { if (busy || !B || B.status !== 'play') return; clearTimeout(idleT); showHint(); say('Бот сходил бы так: <em>покачивающиеся руны</em>.'); });

$('chMap').addEventListener('click', e => { const b = e.target.closest('[data-l]'); if (b && !b.disabled && !busy) startChapterLevel(+b.dataset.l); });
$('modeCh').addEventListener('click', () => mapScreen());
// Вкладки глав на карте: показываем карту выбранной главы и начинаем с её текущего уровня.
$('chMap').addEventListener('click', e => { const b = e.target.closest('[data-ch]'); if (!b || b.disabled || busy || b.dataset.ch === curCh) return; e.stopPropagation(); const t = b.dataset.ch; startChapterLevel(Math.min(chAt(t), D[t].length - 1, D[t].length - 2 + (bossOpen(t) ? 1 : 0)), t); }, true);
$('modeRun').addEventListener('click', () => {
  if (unlocked('run')) return startRun();
  modal('Поход закрыт', '', 'Поход откроется, когда вы получите достижение «Глава 1 пройдена»: победите Вожака стаи. Так игрок приходит в Поход, уже зная все механики.', [], {label: 'Для плейтеста: открыть сейчас', ghost: true, fn: () => { closeModal(); startRun(); }});
});
$('achBtn').addEventListener('click', achPage);
// Кнопка журнала: если страница старая (закэшированный index.html без кнопки), создаём её сами.
{ let lb = $('logBtn'); if (!lb) { const box = $('labRun') && $('labRun').parentElement; if (box) { lb = document.createElement('button'); lb.id = 'logBtn'; lb.textContent = 'Журнал боёв: самые скучные уровни'; box.appendChild(lb); } } if (lb) lb.addEventListener('click', logPage); }
$('achClose').addEventListener('click', () => $('achPage').classList.remove('on'));
$('roster').innerHTML = D.heroes.map((h, i) => `<p><b style="color:${COL[i]}">${h.name}</b> (${h.role}) · руна «${D.colors[h.color].name}» · ${h.desc}</p>`).join('');
renderVariants();

/* ---------- Экраны мобильной игры: титульный экран и Карта пути ----------
   Титульный экран открывается при запуске. «Играть» ведёт на Карту пути: снизу Убежище (деревня корги),
   вверх идёт тропа через зоны-главы. Видны пройденные зоны, текущая и одна следующая (её уровни скрыты),
   дальше туман: конец пути игрок не видит. Нажатие на уровень начинает бой. */
// В старом закэшированном index.html экранов нет: тогда игра работает как раньше, без них.
const HAS_SCR = !!$('titleScr') && !!$('mapBody');
const on = (id, ev, fn) => { const e = $(id); if (e) e.addEventListener(ev, fn); };
const ZONES = {
  chapter1: {bg: ['#2d5a34', '#1d3d27'], deco: 'pine', place: 'Лес волков'},
  chapter2: {bg: ['#3b4a2a', '#26331f'], deco: 'reed', place: 'Крысиные топи'},
  chapter3: {bg: ['#3a2c45', '#231b2d'], deco: 'web', place: 'Чаща Паучихи'}
};
const DECO = {
  pine: '<svg viewBox="0 0 40 52"><path d="M20 2L6 22h8L3 36h11L2 48h36L26 36h11L26 22h8z" fill="#1f4a2a" stroke="#0e2614" stroke-width="1.5"/><rect x="17" y="46" width="6" height="6" fill="#4a3320"/></svg>',
  oak: '<svg viewBox="0 0 44 48"><circle cx="22" cy="18" r="16" fill="#2f6b38"/><circle cx="12" cy="22" r="9" fill="#285c31"/><circle cx="32" cy="22" r="9" fill="#285c31"/><rect x="19" y="30" width="6" height="16" fill="#4a3320"/></svg>',
  reed: '<svg viewBox="0 0 40 48"><ellipse cx="20" cy="44" rx="18" ry="4" fill="#24414a" opacity=".8"/><path d="M12 44V14M20 44V8M28 44V16" stroke="#6b7a3a" stroke-width="2.5"/><rect x="10" y="12" width="4" height="10" rx="2" fill="#6b4a2a"/><rect x="18" y="6" width="4" height="10" rx="2" fill="#6b4a2a"/></svg>',
  pond: '<svg viewBox="0 0 48 24"><ellipse cx="24" cy="12" rx="22" ry="9" fill="#2a4f5a"/><ellipse cx="18" cy="10" rx="6" ry="2" fill="#5f8f8a" opacity=".6"/></svg>',
  web: '<svg viewBox="0 0 44 44" fill="none" stroke="#d8d0e0" stroke-width="1" opacity=".75"><path d="M2 2L42 42M42 2L2 42M22 0V44M0 22H44"/><path d="M22 8L32 12 36 22 32 32 22 36 12 32 8 22 12 12Z"/><path d="M22 15L27 17 29 22 27 27 22 29 17 27 15 22 17 17Z"/></svg>',
  shroom: '<svg viewBox="0 0 36 36"><path d="M4 18a14 12 0 0 1 28 0z" fill="#7a3a6a"/><circle cx="12" cy="13" r="2" fill="#e8d8f0"/><circle cx="22" cy="10" r="2" fill="#e8d8f0"/><rect x="14" y="18" width="8" height="14" rx="3" fill="#d8cbb0"/></svg>',
  rock: '<svg viewBox="0 0 40 26"><path d="M4 24L10 8 22 3 34 10 38 24z" fill="#5a5a52" stroke="#33332d" stroke-width="1.5"/></svg>'
};
const DECO_SET = {pine: ['pine', 'pine', 'oak', 'rock'], reed: ['reed', 'pond', 'reed', 'rock'], web: ['web', 'shroom', 'web', 'oak']};
const ROW = 92, BOTTOM = 110, BANNER = 150, FOG = 260;
let mapPrev = null;
function mapModel() {
  const open = D.chapters.filter(c => chOpen(c.id)), shown = open.slice();
  const next = D.chapters[open.length]; if (next) shown.push(next);
  const pts = [];
  let y = BOTTOM, j = 0;
  const zones = shown.map(c => {
    const z = {c, locked: !chOpen(c.id), y0: y};
    y += BANNER; z.banner = y - BANNER / 2;
    D[c.id].forEach((L, i) => { pts.push({t: c.id, i, L, y, x: 50 + 28 * Math.sin(j * .9 + .6), locked: z.locked}); y += ROW; j++; });
    z.y1 = y; return z;
  });
  return {zones, pts, H: y + FOG};
}
function mapScreen(opts = {}) {
  if (!HAS_SCR) return startChapterLevel(Math.min(chAt(curCh), D[curCh].length - 1));
  const box = $('mapBody'), m = mapModel(), W = box.clientWidth || 360;
  const top = y => m.H - y;
  const at = t => chAt(t), arr = t => chArr(t);
  // Тропа: плавная кривая через все точки, от деревни снизу вверх; в зоне-превью — пунктир.
  const P = [{x: 50, y: 40}, ...m.pts];
  let dDone = '', dOpen = '', dLock = '';
  for (let k = 1; k < P.length; k++) {
    const a = P[k - 1], b = P[k], my = (a.y + b.y) / 2;
    const seg = `M${a.x} ${top(a.y)}C${a.x} ${top(my)} ${b.x} ${top(my)} ${b.x} ${top(b.y)}`;
    const done = b.t && (b.i < at(b.t)) || !b.t;
    if (b.locked) dLock += seg; else if (done || (b.t && b.i <= at(b.t))) dDone += seg; else dOpen += seg;
  }
  const rnd = Rng(7);
  const zonesHTML = m.zones.map((z, k) => {
    const Z = ZONES[z.c.id] || ZONES.chapter1, n = Math.round((z.y1 - z.y0) / 70);
    const decos = Array.from({length: n}, (_, q) => {
      const side = q % 2 ? rnd.int(14) + 1 : 85 + rnd.int(12), yy = z.y0 + 30 + q * 70 + rnd.int(30);
      return `<i class="deco" style="left:${side}%;top:${top(yy)}px">${DECO[rnd.pick(DECO_SET[Z.deco])]}</i>`;
    }).join('');
    const ch = chN(z.c.id), done = at(z.c.id) >= D[z.c.id].length;
    return `<div class="zone${z.locked ? ' locked' : ''}" style="top:${top(z.y1)}px;height:${z.y1 - z.y0}px;background:linear-gradient(0deg,${Z.bg[1]},${Z.bg[0]})"></div>${decos}
      <div class="zbanner${z.locked ? ' locked' : ''}" style="top:${top(z.banner)}px"><b>Глава ${ch}</b>${z.locked ? `${Z.place} · откроется после босса главы ${ch - 1}` : `${Z.place}${done ? ' · пройдена ✓' : ''}`}</div>`;
  }).join('');
  const nodes = m.pts.map(p => {
    const st = (arr(p.t)[p.i] || 0), L = p.L, boss = !!L.boss, cur = !p.locked && p.i === Math.min(at(p.t), D[p.t].length - 1) && at(p.t) < D[p.t].length;
    const open = !p.locked && (testOn() || p.i <= at(p.t)), gate = boss && open && !bossOpen(p.t);
    const cls = ['mnode', boss ? 'boss' : '', p.locked ? 'locked' : open ? (st ? 'done' : 'open') : 'shut', cur ? 'cur' : '', gate ? 'gate' : ''].join(' ');
    const face = boss && window.ART && ART[L.art] && !p.locked ? `<span class="bart">${ART[L.art]}</span>` : `<b>${p.locked ? '?' : p.i + 1}</b>`;
    const sub = p.locked ? '' : open ? (st ? '★'.repeat(st) + '☆'.repeat(3 - st) : gate ? `${chStars(true, p.t)}/${chInfo(p.t).bossStars}★` : '') : '🔒';
    const name = p.locked ? 'Неизвестно' : L.name;
    return `<button class="${cls}" data-t="${p.t}" data-i="${p.i}" style="left:${p.x}%;top:${top(p.y)}px" ${open ? '' : 'disabled'} aria-label="Глава ${chN(p.t)}, уровень ${p.i + 1}: ${name}${sub ? ', ' + sub : ''}">${face}<small>${sub}</small>${L.teach && open && !st ? '<em>новое</em>' : ''}</button>`;
  }).join('');
  const curP = m.pts.find(p => !p.locked && p.i === Math.min(at(p.t), D[p.t].length - 1) && at(p.t) < D[p.t].length) || m.pts.filter(p => !p.locked).at(-1);
  const tok = curP ? `<div class="ptoken" id="ptoken" style="left:${curP.x}%;top:${top(curP.y) - 58}px">${(window.ART && ART.jeff) || ''}</div>` : '';
  const total = D.chapters.reduce((a, c) => a + chStars(false, c.id), 0);
  const php = curP && (META.party || {})[curP.t];
  $('mapStars').innerHTML = `★ ${total}` + (php != null ? ` · ❤ ${php}` : '') + `<br><small class="mwal">${CU}${META.embers} ${AU}${META.gems}</small>`;
  box.innerHTML = `<div class="mcanvas" style="height:${m.H}px">${zonesHTML}
    <div class="fog" style="height:${FOG + 40}px"><span>Дальше тропа скрыта туманом…</span></div>
    <svg class="mpath" viewBox="0 0 100 ${m.H}" preserveAspectRatio="none" style="height:${m.H}px">
      <path d="${dLock}" class="lk" vector-effect="non-scaling-stroke"/><path d="${dOpen}" class="op" vector-effect="non-scaling-stroke"/><path d="${dDone}" class="dn" vector-effect="non-scaling-stroke"/></svg>
    <div class="village" style="top:${top(40)}px"><span>🏡</span><b>Убежище</b><small>деревня корги, начало пути</small></div>
    ${nodes}${tok}</div>`;
  $('modal').classList.remove('on');
  $('mapScr').classList.add('on'); document.body.classList.add('noscroll');
  $('mapBack').textContent = B && B.status === 'play' && !B.fresh ? '← К бою' : '← В меню';
  // Камера на текущий уровень; если открылся новый, отряд идёт по тропе от прошлого узла.
  const key = curP ? curP.t + ':' + curP.i : '';
  const scrollTo = p => { if (p) box.scrollTop = top(p.y) - box.clientHeight * .6; };
  const from = opts.walk && mapPrev && mapPrev !== key ? m.pts.find(p => p.t + ':' + p.i === mapPrev) : null;
  if (from && curP && !reduce) {
    scrollTo(from);
    const t = $('ptoken'); t.style.left = from.x + '%'; t.style.top = (top(from.y) - 58) + 'px';
    setTimeout(() => { box.scrollTo({top: top(curP.y) - box.clientHeight * .6, behavior: 'smooth'}); t.classList.add('walk'); t.style.left = curP.x + '%'; t.style.top = (top(curP.y) - 58) + 'px'; sfx('ready', {rate: .8}); }, 350);
  } else scrollTo(curP);
  mapPrev = key;
}
function closeMap() { if (!HAS_SCR) return; $('mapScr').classList.remove('on'); document.body.classList.remove('noscroll'); }
on('mapBody', 'click', e => {
  const b = e.target.closest('.mnode'); if (!b || b.disabled) return;
  const t = b.dataset.t, i = +b.dataset.i;
  if (testOn()) return testMenu(t, i);
  closeMap(); closeModal(); startChapterLevel(i, t);
});
on('mapBack', 'click', () => { if (B && B.status === 'play' && !B.fresh) closeMap(); else { closeMap(); titleScreen(); } });
on('mapHome', 'click', () => { closeMap(); titleScreen(); });

/* ---------- ТЕСТ: пропуск уровней (убрать перед релизом) ----------
   Удалить: этот блок, testOn() и его вызовы, строку «Тестовый режим» в Настройках. */
function testUI() {
  let b = $('skipBtn');
  if (!b) { b = document.createElement('button'); b.id = 'skipBtn'; b.className = 'skipbtn'; b.textContent = '⏭ ТЕСТ: пройти на ★★★'; $('partyRow').after(b); b.addEventListener('click', skipLevel); }
  b.hidden = !testOn();
}
// Обычная победа со всеми наградами, но без боя. В журнал боёв не пишется, чтобы не портить статистику.
function skipLevel() {
  if (busy || !B || B.status !== 'play' || $('modal').classList.contains('on')) return;
  B.logged = {skip: 1}; B.fresh = false; B.moves = Math.max(B.moves, Math.ceil(B.L.moves * R.starMoves[1]));
  if (!B.L.goal) B.foeHp = B.shownHp = 0;
  B.status = 'win'; win();
}
function testMenu(t, i) {
  const L = D[t][i], play = () => { META.lives = Math.max(1, META.lives); closeMap(); closeModal(); startChapterLevel(i, t); };
  modal(`Глава ${chN(t)} · уровень ${i + 1}`, '', L.name, [
    {html: '<b>Играть</b>обычный бой', fn: play},
    {html: '<b>ТЕСТ: пройти на ★★★</b>сразу победа и награды', fn: () => { play(); closeModal(); skipLevel(); }},
    ...(i || chN(t) > 1 ? [{html: '<b>ТЕСТ: пройти всё до этого уровня</b>по ★★★ за каждый, без меди', fn: () => {
      D.chapters.slice(0, chN(t)).forEach(c => { const n = c.id === t ? i : D[c.id].length, arr = chArr(c.id); for (let k = 0; k < n; k++) arr[k] = 3; META[chKey(c.id)] = Math.max(chAt(c.id), n); });
      saveMeta(); closeModal(); mapScreen(); }}] : [])
  ], {label: 'Закрыть', ghost: true, fn: closeModal});
}
testUI();

/* ---------- титульный экран ---------- */
function anyProgress() { return D.chapters.some(c => chAt(c.id) > 0) || (META.stats && META.stats.levels > 0); }
function titleScreen() {
  if (!HAS_SCR) return;
  const has = anyProgress();
  $('tPlay').innerHTML = has ? 'Продолжить путь' : 'Новая игра';
  $('tNew').hidden = !has;
  $('tRun').textContent = unlocked('run') ? 'Поход' : 'Поход 🔒';
  const total = D.chapters.reduce((a, c) => a + chStars(false, c.id), 0);
  $('tInfo').innerHTML = has ? `★ ${total} · ${CU}${META.embers} · ${AU}${META.gems} · ♥ ${META.lives}/${R.livesMax}` : 'Пятеро друзей выходят в путь, чтобы найти пропавшего товарища.';
  if (!$('tParty').innerHTML && window.ART) $('tParty').innerHTML = D.heroes.map((h, k) => `<span style="--d:${k * 120}ms">${ART[h.art] || ''}</span>`).join('');
  $('modal').classList.remove('on'); $('achPage').classList.remove('on');
  $('titleScr').classList.add('on'); document.body.classList.add('noscroll');
}
function closeTitle() { if (!HAS_SCR) return; $('titleScr').classList.remove('on'); document.body.classList.remove('noscroll'); }
on('tPlay', 'click', () => { closeTitle(); mapScreen({walk: false}); });
on('tNew', 'click', () => {
  modal('Новая игра?', '', 'Прогресс глав, звёзды, медь, улучшения и достижения будут стёрты. Настройки звука останутся.', [
    {html: '<b>Да, начать заново</b>весь прогресс будет удалён', fn: () => { const snd = META.sound; localStorage.setItem('tropa-meta', JSON.stringify({sound: snd})); location.reload(); }}
  ], {label: 'Отмена', ghost: true, fn: closeModal});
});
on('tRun', 'click', () => { closeTitle(); $('modeRun').click(); });
on('tAch', 'click', () => achPage());
// Лавка и навыки на титульном экране (в старом закэшированном index.html кнопок нет — добавляем сами).
if ($('titleScr') && !$('tShop')) { const r = document.createElement('div'); r.className = 'trow'; r.innerHTML = '<button id="tSkills">🐾 Навыки</button><button id="tShop"><i class="cn au"></i> Лавка</button>'; ($('tAch') && $('tAch').parentNode ? $('tAch').parentNode.after(r) : null); }
on('tSkills', 'click', () => skills());
// Редактор баланса живёт в balance.js: подгружаем его при первом открытии (старый закэшированный index.html его не знает).
window.__bal = {D, get META() { return META; }, saveMeta, applyBal, BAL_BASE, BAL_TRACKS, BAL_FIELDS, balSnap, toast: h => toast(h), $};
function openBalance() {
  if (window.BalanceEditor) return window.BalanceEditor.open();
  const sc = document.createElement('script'); sc.src = 'balance.js?v=' + Date.now(); sc.onload = () => window.BalanceEditor.open(); document.body.appendChild(sc);
}
on('tShop', 'click', () => shop());
on('tSet', 'click', () => {
  modal('Настройки', '', 'Звук, лаборатория механик для плейтеста и журнал боёв.', [
    {html: `<b>Звук: ${META.sound === false ? 'выключен' : 'включён'}</b>нажмите, чтобы переключить`, fn: () => { $('sndBtn').click(); $('tSet').click(); }},
    {html: '<b>Журнал боёв</b>самые скучные уровни по вашим боям', fn: () => { closeModal(); logPage(); }},
    {html: '<b>Редактор баланса</b>кривая сложности и цены: меняйте, проверяйте ботом', fn: () => { closeModal(); openBalance(); }},
    {html: '<b>Лаборатория механик</b>варианты правил и прогон бота', fn: () => { closeModal(); closeTitle(); if (!B) startChapterLevel(Math.min(chAt(curCh), D[curCh].length - 1)); setTab(true); }},
    {html: `<b>Тестовый режим: ${testOn() ? 'включён' : 'выключен'}</b>все уровни открыты, кнопка «Пройти на ★★★»`, fn: () => { META.test = !testOn(); saveMeta(); testUI(); $('tSet').click(); }}
  ], {label: 'Готово', fn: closeModal});
});
on('homeBtn', 'click', () => { closeModal(); titleScreen(); });

// После победы: карта, отряд идёт по тропе, и следующий бой открывается сам (как в Candy Crush).
let mapAuto = null;
function goNext(i, t) {
  if (!HAS_SCR) return startChapterLevel(i, t);
  mapScreen({walk: true});
  clearTimeout(mapAuto);
  mapAuto = setTimeout(() => { if ($('mapScr').classList.contains('on')) { closeMap(); startChapterLevel(i, t); } }, reduce ? 300 : 1900);
}
['mapBody', 'mapBack', 'mapHome'].forEach(id => on(id, 'pointerdown', () => clearTimeout(mapAuto)));

/* ---------- запуск и сохранение при обновлении страницы ---------- */
const boot = d => {
  livesUI(); walletUI();
  if (d && d.run) { run = d.run; runCfg = {...DEFAULT_CFG, ...d.cfg}; modeTabs(); startBattle(); }
  else if (META.mode === 'run') startRun();
  else { startChapterLevel(Math.min(chAt(curCh), D[curCh].length - 1)); titleScreen(); }
  checkAch();
};
window.claude?.hot?.snapshot?.(() => ({run, cfg: runCfg}));
window.claude?.hot?.ready ? window.claude.hot.ready(boot) : boot(window.claude?.hot?.data ?? {});

// Кнопка звука в шапке и тихий щелчок на кнопках интерфейса (у героев и Реликвии свои звуки).
function soundUI() { const b = $('sndBtn'), on = META.sound !== false; b.textContent = on ? '🔊' : '🔇'; b.setAttribute('aria-pressed', String(on)); b.setAttribute('aria-label', on ? 'Звук включён' : 'Звук выключен'); }
$('sndBtn').addEventListener('click', () => { META.sound = META.sound === false; saveMeta(); soundUI(); SND.init(); sfx('click'); });
soundUI();
document.addEventListener('click', e => { const b = e.target.closest('button'); if (b && !b.disabled && !b.closest('#heroes') && b.id !== 'relicBtn' && b.id !== 'sndBtn') sfx('click', {v: .7}); }, true);
}
