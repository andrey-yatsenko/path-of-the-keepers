/* Редактор баланса: кривая сложности и цены.
   Геймдизайнер задаёт цель (сколько % боёв выигрывает новичок) на каждом уровне, бот-новичок проверяет,
   а «Подогнать» сам меняет здоровье врага (или ходы на уровнях со светлячками), чтобы попасть в цель.
   Изменения хранятся в META.bal, их можно экспортировать в JSON и вернуть в data.js (а потом в Unity). */
(function () {
  const {D, saveMeta, applyBal, BAL_BASE, BAL_TRACKS, BAL_FIELDS, balSnap, toast} = window.__bal;
  const C = window.Core;
  const M = () => window.__bal.META;
  let track = BAL_TRACKS[0], tab = 'curve', bot = {}, busy = false, el;
  const N_CHECK = 40, N_TUNE = 40, TUNE_IT = 4;

  const css = `
.bal{position:fixed;inset:0;z-index:60;background:#0b130f;display:none;overflow:auto;-webkit-overflow-scrolling:touch;color:var(--ink,#eee)}
.bal.on{display:block}
.bal .bx{max-width:760px;margin:0 auto;padding:14px 14px 40px}
.bal h2{margin:4px 0 8px;color:var(--gold,#e2b23a);display:flex;align-items:center;justify-content:space-between;gap:8px;font-size:22px}
.bal .tabs,.bal .row{display:flex;gap:6px;flex-wrap:wrap;margin:8px 0}
.bal button{min-height:38px;padding:6px 12px;border-radius:10px;border:1px solid #ffffff2a;background:#1d2b23;color:inherit;font:inherit;font-size:14px}
.bal button.on{background:#e2b23a;color:#241806;border-color:#e2b23a;font-weight:700}
.bal button:disabled{opacity:.5}
.bal .hint{font-size:13px;opacity:.8;margin:4px 0 8px;line-height:1.4}
.bal svg.chart{width:100%;height:auto;background:#122019;border-radius:12px;touch-action:none;display:block}
.bal table{width:100%;border-collapse:collapse;font-size:13px;margin-top:10px}
.bal th{font-weight:600;opacity:.75;text-align:center;padding:4px 2px;font-size:12px}
.bal td{padding:2px;text-align:center;border-top:1px solid #ffffff12}
.bal td.nm{text-align:left;max-width:120px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;font-size:12px}
.bal .tw{overflow-x:auto;-webkit-overflow-scrolling:touch}
@media (max-width:600px){.bal .nm{display:none}.bal input{width:50px!important;font-size:13px!important}.bal th{font-size:11px}}
.bal input{width:58px;background:#0e1813;color:inherit;border:1px solid #ffffff26;border-radius:6px;padding:5px 3px;text-align:center;font:inherit;font-size:14px}
.bal input.chg{border-color:#e2b23a;color:#ffe7a8}
.bal .bot{font-weight:700}
.bal .ok{color:#7fd48a}.bal .lo{color:#ff8a7a}.bal .hi{color:#8fd3ff}
.bal .grp{background:#15231b;border:1px solid #ffffff14;border-radius:12px;padding:10px 12px;margin:10px 0}
.bal .grp h3{margin:0 0 6px;font-size:15px;color:var(--gold,#e2b23a)}
.bal .f{display:flex;align-items:center;justify-content:space-between;gap:8px;padding:4px 0;font-size:14px}
.bal .f input{width:80px}
.bal textarea{width:100%;min-height:120px;background:#0e1813;color:inherit;border:1px solid #ffffff26;border-radius:8px;font:12px monospace}
.bal .prog{font-size:13px;color:#ffe7a8;min-height:18px}
.bal .mult{display:flex;align-items:center;gap:8px;font-size:14px;margin:6px 0}
.bal .mult input[type=range]{flex:1;width:auto}
`;

  function build() {
    const st = document.createElement('style'); st.textContent = css; document.head.appendChild(st);
    el = document.createElement('section'); el.className = 'bal'; el.setAttribute('role', 'dialog'); el.setAttribute('aria-label', 'Редактор баланса');
    el.innerHTML = `<div class="bx"><h2>Редактор баланса <button data-a="close">Закрыть</button></h2>
      <div class="tabs"><button data-tab="curve">Кривая сложности</button><button data-tab="price">Цены</button><button data-tab="io">Сохранить / загрузить</button></div>
      <div id="balBody"></div></div>`;
    document.body.appendChild(el);
    el.addEventListener('click', onClick);
    el.addEventListener('change', onChange);
  }

  const lv = () => D[track];
  const base = (t, i, f) => BAL_BASE.levels[t][i][f];
  // Сохраняем всё, что отличается от data.js.
  function persist() {
    const now = balSnap(), diff = {levels: {}};
    BAL_TRACKS.forEach(t => {
      const arr = now.levels[t].map((v, i) => { const o = {}; BAL_FIELDS.forEach(f => { if (v[f] !== BAL_BASE.levels[t][i][f]) o[f] = v[f]; }); return Object.keys(o).length ? o : null; });
      if (arr.some(Boolean)) diff.levels[t] = arr;
    });
    if (JSON.stringify(now.economy) !== JSON.stringify(BAL_BASE.economy)) diff.economy = now.economy;
    if (JSON.stringify(now.skillCost) !== JSON.stringify(BAL_BASE.skillCost)) diff.skillCost = now.skillCost;
    if (JSON.stringify(now.lives) !== JSON.stringify(BAL_BASE.lives)) diff.lives = now.lives;
    const empty = !Object.keys(diff.levels).length && Object.keys(diff).length === 1;
    if (empty) delete M().bal; else M().bal = diff;
    saveMeta();
  }

  /* ---------- вкладка «Кривая сложности» ---------- */
  const W = 640, H = 260, PL = 34, PR = 10, PT = 14, PB = 30;
  const xAt = i => PL + (i + 0.5) * (W - PL - PR) / lv().length;
  const yAt = p => PT + (100 - p) / 100 * (H - PT - PB);
  function chart() {
    const L = lv(), n = L.length, bw = (W - PL - PR) / n * 0.5, r = bot[track] || [];
    let g = '';
    [0, 25, 50, 75, 100].forEach(p => { g += `<line x1="${PL}" x2="${W - PR}" y1="${yAt(p)}" y2="${yAt(p)}" stroke="#ffffff14"/><text x="${PL - 6}" y="${yAt(p) + 4}" font-size="11" fill="#ffffff80" text-anchor="end">${p}</text>`; });
    L.forEach((l, i) => {
      if (r[i] != null) { const d = r[i] - l.target, col = Math.abs(d) <= 5 ? '#7fd48a' : d < 0 ? '#ff8a7a' : '#8fd3ff';
        g += `<rect x="${xAt(i) - bw / 2}" y="${yAt(r[i])}" width="${bw}" height="${yAt(0) - yAt(r[i])}" rx="3" fill="${col}" opacity=".55"/>`; }
      g += `<text x="${xAt(i)}" y="${H - 10}" font-size="12" fill="#ffffffb0" text-anchor="middle">${i + 1}${l.boss ? '★' : ''}</text>`;
    });
    g += `<polyline fill="none" stroke="#e2b23a" stroke-width="2.5" points="${L.map((l, i) => xAt(i) + ',' + yAt(l.target)).join(' ')}"/>`;
    L.forEach((l, i) => { g += `<circle data-pt="${i}" cx="${xAt(i)}" cy="${yAt(l.target)}" r="9" fill="#e2b23a" stroke="#241806" stroke-width="2" style="cursor:ns-resize"/><text x="${xAt(i)}" y="${yAt(l.target) - 13}" font-size="11" fill="#ffe7a8" text-anchor="middle">${l.target}</text>`; });
    return `<svg class="chart" id="balChart" viewBox="0 0 ${W} ${H}" role="img" aria-label="Кривая сложности: цель побед новичка по уровням">${g}</svg>`;
  }
  function curve() {
    const L = lv(), r = bot[track] || [];
    const cls = (i) => r[i] == null ? '' : Math.abs(r[i] - L[i].target) <= 5 ? 'ok' : r[i] < L[i].target ? 'lo' : 'hi';
    const inp = (i, f) => `<input type="number" inputmode="numeric" data-i="${i}" data-f="${f}" value="${L[i][f]}" class="${L[i][f] !== base(track, i, f) ? 'chg' : ''}" aria-label="${f} уровня ${i + 1}">`;
    return `<div class="row">${BAL_TRACKS.map(t => `<button data-tr="${t}" class="${t === track ? 'on' : ''}">${((D.chapters || []).find(c => c.id === t) || {title: t}).title.split(':')[0]}</button>`).join('')}</div>
      <p class="hint">Жёлтая линия — цель: сколько % боёв выигрывает новичок с навыками, на которые ему к этому уровню хватило меди. Тяните точки вверх (легче) или вниз (труднее). Столбики — результат бота-новичка: зелёный попал в цель (±5), красный труднее цели, синий легче.</p>
      ${chart()}
      <div class="mult">Вся глава: <button data-a="all-" ${busy ? 'disabled' : ''}>труднее −5%</button><button data-a="all+" ${busy ? 'disabled' : ''}>легче +5%</button></div>
      <div class="row"><button data-a="check" ${busy ? 'disabled' : ''}>Проверить ботом</button><button data-a="tune" class="on" ${busy ? 'disabled' : ''}>Подогнать под цель</button><button data-a="reset-ch" ${busy ? 'disabled' : ''}>Сбросить главу</button></div>
      <div class="prog" id="balProg"></div>
      <div class="tw"><table><thead><tr><th>#</th><th>Враг</th><th>Цель %</th><th>Бот %</th><th>Здоровье</th><th>Ходы</th><th>Урон</th><th>Удар, ходов</th><th>Медь</th></tr></thead><tbody>
      ${L.map((l, i) => `<tr><td title="${l.name}">${l.goal ? '✦' : ''}${i + 1}</td><td class="nm" title="${l.name}">${l.goal ? '✦ ' : ''}${l.name}</td><td>${inp(i, 'target')}</td><td class="bot ${cls(i)}">${r[i] != null ? r[i] : '—'}</td><td>${inp(i, 'hp')}</td><td>${inp(i, 'moves')}</td><td>${inp(i, 'dmg')}</td><td>${inp(i, 'every')}</td><td>${inp(i, 'embers')}</td></tr>`).join('')}
      </tbody></table></div>
      <p class="hint">✦ — уровень с целью на доске (светлячки, лёд, Тень): там подгонка меняет число ходов, а не здоровье. Изменения сразу действуют в игре и хранятся в этом браузере.</p>`;
  }

  // Перетаскивание точек цели на графике: двигаем точку и линию прямо в SVG, таблицу обновляем, когда палец отпущен.
  function bindChart() {
    const svg = el.querySelector('#balChart'); if (!svg) return;
    let i = null;
    const toP = e => { const r = svg.getBoundingClientRect(); const y = (e.clientY - r.top) / r.height * H; return Math.max(5, Math.min(100, Math.round(100 - (y - PT) / (H - PT - PB) * 100))); };
    svg.addEventListener('pointerdown', e => { const c = e.target.closest('[data-pt]'); if (!c || busy) return; i = +c.dataset.pt; try { svg.setPointerCapture(e.pointerId); } catch (er) {} e.preventDefault(); });
    svg.addEventListener('pointermove', e => {
      if (i == null) return; const L = lv(); L[i].target = toP(e);
      const pt = svg.querySelector(`[data-pt="${i}"]`); pt.setAttribute('cy', yAt(L[i].target)); pt.nextSibling.setAttribute('y', yAt(L[i].target) - 13); pt.nextSibling.textContent = L[i].target;
      svg.querySelector('polyline').setAttribute('points', L.map((l, k) => xAt(k) + ',' + yAt(l.target)).join(' '));
    });
    const up = () => { if (i == null) return; i = null; persist(); render(); };
    svg.addEventListener('pointerup', up); svg.addEventListener('pointercancel', up);
  }

  const tick = () => new Promise(r => setTimeout(r, 0));
  const prog = t => { const p = el.querySelector('#balProg'); if (p) p.textContent = t; };
  // Один уровень ботом-новичком: % побед.
  async function simLevel(i, n, seed) {
    const res = C.simulateChapter(track, n, seed, {novice: true, power: true, only: [i]});
    await tick(); return Math.round(res[i].rate * 100);
  }
  async function check() {
    busy = true; render(); bot[track] = [];
    for (let i = 0; i < lv().length; i++) { prog(`Бот играет уровень ${i + 1} из ${lv().length}…`); bot[track][i] = await simLevel(i, N_CHECK, 11); render(); }
    busy = false; prog(`Готово: по ${N_CHECK} боёв на уровень. Разброс ±7%, для точности нажмите ещё раз.`); render(true);
  }
  // Подгонка: как /tmp/tune.js — здоровье (или ходы у уровней с целью) двигаем пропорционально промаху.
  async function tune() {
    busy = true; render(); bot[track] = bot[track] || [];
    for (let it = 0; it < TUNE_IT; it++) {
      for (let i = 0; i < lv().length; i++) {
        const L = lv()[i]; prog(`Подгонка: круг ${it + 1} из ${TUNE_IT}, уровень ${i + 1}…`);
        const r = await simLevel(i, N_TUNE, 11 + it * 7); bot[track][i] = r;
        const d = (r - L.target) / 100;
        if (Math.abs(d) < 0.04 || (track === 'chapter1' && i < 2)) continue;
        if (L.goal) L.moves = Math.max(8, L.moves + (d > 0 ? -1 : 1));
        else { const f = Math.max(0.86, Math.min(1.14, 1 + d * 0.9)); L.hp = Math.max(10, Math.round(L.hp * f / 5) * 5); }
      }
      render();
    }
    persist(); busy = false;
    prog('Подгонка готова. Проверьте ещё раз ботом: попадание ±5% — нормально.'); render(true);
  }

  /* ---------- вкладка «Цены» ---------- */
  function price() {
    const E = D.economy, B = BAL_BASE.economy;
    const f = (label, path, val, bv) => `<div class="f"><span>${label}</span><input type="number" inputmode="numeric" data-p="${path}" value="${val}" class="${val !== bv ? 'chg' : ''}"></div>`;
    return `<p class="hint">Цены сразу действуют в игре. Медь — мягкая валюта (за игру), золото — жёсткая (достижения и покупки).</p>
      <div class="grp"><h3>Золото: что сколько стоит</h3>
        ${f('Пополнить жизни', 'price.lives', E.price.lives, B.price.lives)}${f('+5 ходов (почти победа)', 'price.moves', E.price.moves, B.price.moves)}
        ${f('Второе дыхание', 'price.breath', E.price.breath, B.price.breath)}${f('+1 жизнь', 'price.life', E.price.life, B.price.life)}${f('Бустер (в меди)', 'price.boosterCu', E.price.boosterCu, B.price.boosterCu)}
        ${f('Золото на старте', 'startGems', E.startGems, B.startGems)}</div>
      <div class="grp"><h3>Навыки отряда (медь)</h3>${D.skillCost.map((c, i) => f(`Навык ${i + 1}`, 'skill.' + i, c, BAL_BASE.skillCost[i])).join('')}</div>
      <div class="grp"><h3>Обмен золота на медь</h3>${E.exchange.map((x, i) => f(`Вариант ${i + 1}: золото`, `ex.${i}.gems`, x.gems, B.exchange[i] && B.exchange[i].gems) + f(`Вариант ${i + 1}: даёт меди`, `ex.${i}.embers`, x.embers, B.exchange[i] && B.exchange[i].embers)).join('')}</div>
      <div class="grp"><h3>Пакеты золота за деньги</h3>${E.packs.map((p, i) => f(`Пакет ${i + 1} (${p.usd}): золота`, `pack.${i}.gems`, p.gems, B.packs[i] && B.packs[i].gems)).join('')}</div>
      <div class="grp"><h3>Жизни</h3>${f('Жизней максимум', 'lives.livesMax', D.rules.livesMax, BAL_BASE.lives.livesMax)}${f('Минут на одну жизнь', 'lives.lifeRefillMin', D.rules.lifeRefillMin, BAL_BASE.lives.lifeRefillMin)}</div>
      <div class="row"><button data-a="reset-price">Сбросить цены</button></div>`;
  }
  function setPrice(path, v) {
    const E = D.economy, [a, b, c] = path.split('.');
    if (a === 'price') E.price[b] = v;
    if (a === 'startGems') E.startGems = v;
    if (a === 'skill') D.skillCost[+b] = v;
    if (a === 'ex') E.exchange[+b][c] = v;
    if (a === 'pack') E.packs[+b][c] = v;
    if (a === 'lives') D.rules[b] = v;
  }

  /* ---------- вкладка «Сохранить / загрузить» ---------- */
  function io() {
    const json = JSON.stringify(M().bal || {}, null, 1);
    return `<p class="hint">Здесь всё, что вы поменяли относительно исходного баланса. Скопируйте и пришлите мне: я перенесу числа в data.js и в гит, а позже — в таблицы Unity. Можно и вставить сюда чужие настройки.</p>
      <textarea id="balJson" spellcheck="false">${json === '{}' ? '' : json}</textarea>
      <div class="row"><button data-a="copy">Скопировать</button><button data-a="import">Загрузить из поля</button><button data-a="reset-all">Сбросить всё</button></div>`;
  }

  function render(keepScroll) {
    const y = el.scrollTop;
    el.querySelectorAll('[data-tab]').forEach(b => b.classList.toggle('on', b.dataset.tab === tab));
    const p = el.querySelector('#balProg'), pt = p ? p.textContent : '';
    el.querySelector('#balBody').innerHTML = tab === 'curve' ? curve() : tab === 'price' ? price() : io();
    if (tab === 'curve') { bindChart(); prog(pt); }
    if (keepScroll !== false) el.scrollTop = y;
  }

  function onClick(e) {
    const b = e.target.closest('button'); if (!b) return;
    if (b.dataset.tab) { tab = b.dataset.tab; render(false); return; }
    if (b.dataset.tr) { track = b.dataset.tr; render(); return; }
    const a = b.dataset.a;
    if (a === 'close') { el.classList.remove('on'); return; }
    if (busy) return;
    if (a === 'check') check();
    if (a === 'tune') tune();
    if (a === 'all-' || a === 'all+') { lv().forEach(L => { L.target = Math.max(5, Math.min(100, L.target + (a === 'all+' ? 5 : -5))); }); persist(); render(); toast(a === 'all+' ? 'Цель всей главы +5%. Нажмите «Подогнать».' : 'Цель всей главы −5%. Нажмите «Подогнать».'); }
    if (a === 'reset-ch') { lv().forEach((L, i) => BAL_FIELDS.forEach(f => { L[f] = base(track, i, f); })); bot[track] = []; persist(); render(); }
    if (a === 'reset-price') { applyBal({economy: BAL_BASE.economy, skillCost: BAL_BASE.skillCost, lives: BAL_BASE.lives}); persist(); render(); }
    if (a === 'reset-all') { applyBal(BAL_BASE); bot = {}; persist(); render(); toast('Баланс сброшен к исходному.'); }
    if (a === 'copy') { const t = el.querySelector('#balJson'); t.select(); try { navigator.clipboard.writeText(t.value); } catch (e) { document.execCommand('copy'); } toast('Скопировано.'); }
    if (a === 'import') { try { const j = JSON.parse(el.querySelector('#balJson').value || '{}'); applyBal(BAL_BASE); applyBal(j); persist(); render(); toast('Настройки загружены.'); } catch (err) { toast('Не получилось прочитать: проверьте текст.'); } }
  }
  function onChange(e) {
    const t = e.target; if (t.tagName !== 'INPUT') return;
    const v = Math.max(0, Math.round(+t.value)); if (!Number.isFinite(v)) return;
    if (t.dataset.f) { lv()[+t.dataset.i][t.dataset.f] = v; if (t.dataset.f !== 'target') { bot[track] = bot[track] || []; bot[track][+t.dataset.i] = null; } }
    if (t.dataset.p) setPrice(t.dataset.p, v);
    persist(); render();
  }

  window.BalanceEditor = {open() { if (!el) build(); el.classList.add('on'); render(false); }};
})();
