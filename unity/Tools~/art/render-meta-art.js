// Арт для экранов вне боя (титул, Карта пути, лавка, навыки, достижения) из SVG и CSS прототипа -> PNG для Unity.
// Запуск: node render-meta-art.js <папка Resources/Art>
const fs = require('fs'), path = require('path');
const { chromium } = require('playwright');
const P = path.resolve(__dirname, '../../../prototype') + '/';
const OUT = process.argv[2];
const ui = fs.readFileSync(P + 'ui.js', 'utf8'), html = fs.readFileSync(P + 'index.html', 'utf8');
const DECO = eval('(' + ui.slice(ui.indexOf('const DECO = {') + 13, ui.indexOf('const DECO_SET')).trim().replace(/;$/, '') + ')');
const title = html.match(/<svg class="tbg"[\s\S]*?<\/svg>/g).pop();
const ball = (a, b, edge, shadow) => `<div style="width:84%;height:84%;margin:6% 8% 10%;border-radius:50%;box-sizing:border-box;border:7px solid ${edge};background:radial-gradient(circle at 35% 30%,${a},${b});box-shadow:0 9px 0 ${shadow}"></div>`;
const coin = (a, b, c) => `<div style="width:88%;height:88%;margin:6%;border-radius:50%;position:relative;background:radial-gradient(circle at 35% 30%,${a},${b} 55%,${c});box-shadow:inset 0 0 0 7px #0003"><div style="position:absolute;inset:22%;border-radius:50%;border:6px solid #fff6"></div></div>`;
const svg = (vb, body) => `<svg viewBox="${vb}" style="width:100%;height:100%;display:block">${body}</svg>`;
const star = (fill, stroke) => svg('0 0 24 24', `<path d="M12 1.8l3.1 6.6 7.2.9-5.3 5 1.4 7.1L12 17.9l-6.4 3.5 1.4-7.1-5.3-5 7.2-.9z" fill="${fill}" stroke="${stroke}" stroke-width="1.4" stroke-linejoin="round"/>`);
const items = {
  // Узлы Карты пути (как .mnode в прототипе): пройден, открыт, закрыт, скрытая глава.
  'Map/node_done':   [192, ball('#f6dd8a', '#c8901f', '#6b4a12', '#4a320c')],
  'Map/node_open':   [192, ball('#8fd0ff', '#2f6fb0', '#1d3d66', '#13284a')],
  'Map/node_shut':   [192, ball('#7d7d74', '#45453f', '#333', '#222')],
  'Map/node_locked': [192, ball('#4a4a46', '#2a2a28', '#333', '#222')],
  'Map/badge_new':   [128, `<div style="width:100%;height:56%;margin-top:22%;border-radius:30px;background:#d9534f;box-shadow:0 4px 0 #8a2b28"></div>`],
  'Map/lock': [128, svg('0 0 24 24', '<rect x="4" y="10" width="16" height="12" rx="2.5" fill="#d9b25a" stroke="#5a3d10" stroke-width="1.4"/><path d="M8 10V7a4 4 0 0 1 8 0v3" stroke="#d9b25a" stroke-width="2.6" fill="none"/><circle cx="12" cy="15" r="1.8" fill="#5a3d10"/><path d="M12 16v3" stroke="#5a3d10" stroke-width="1.6"/>')],
  'Map/village': [256, svg('0 0 48 48', '<path d="M6 26L24 10l18 16" fill="none" stroke="#7a3a18" stroke-width="3" stroke-linejoin="round"/><path d="M10 24h28v18H10z" fill="#e8c98a" stroke="#6b4a12" stroke-width="1.6"/><path d="M4 27L24 9l20 18-3 2L24 14 7 29z" fill="#b5532c" stroke="#5a2a10" stroke-width="1.4"/><rect x="20" y="30" width="8" height="12" rx="3" fill="#6b4a2a"/><rect x="13" y="28" width="5" height="5" fill="#ffe08a" stroke="#6b4a12"/><rect x="30" y="28" width="5" height="5" fill="#ffe08a" stroke="#6b4a12"/><rect x="31" y="11" width="4" height="8" fill="#6b4a2a"/>')],
  'Map/fog': [512, `<div style="width:100%;height:100%;background:linear-gradient(#0f1d17 30%,#9fb2a8cc 62%,#9fb2a800)"></div>`],
  'Map/banner': [512, svg('0 0 120 40', '<rect x="2" y="2" width="116" height="36" rx="10" fill="#2a1d0c" fill-opacity=".92" stroke="#e2b23a" stroke-width="2.5"/><rect x="6" y="5" width="108" height="8" rx="4" fill="#fff" opacity=".05"/>')],
  // Валюты и счётчики (как .cn.cu / .cn.au в прототипе).
  'Icons/copper': [128, coin('#f6c39a', '#c46a35', '#7a3a18')],
  'Icons/gold':   [128, coin('#fff3b0', '#f0c030', '#a06a08')],
  'Icons/life': [128, svg('0 0 24 24', '<path d="M12 21s-8-5.2-8-11a4.6 4.6 0 0 1 8-3 4.6 4.6 0 0 1 8 3c0 5.8-8 11-8 11z" fill="#e0453f" stroke="#7a1612" stroke-width="1.3"/><path d="M7.5 8.5a2.4 2.4 0 0 1 3-1.4" stroke="#fff" stroke-width="1.4" fill="none" opacity=".7" stroke-linecap="round"/>')],
  'Icons/life_empty': [128, svg('0 0 24 24', '<path d="M12 21s-8-5.2-8-11a4.6 4.6 0 0 1 8-3 4.6 4.6 0 0 1 8 3c0 5.8-8 11-8 11z" fill="#3a2a2a" stroke="#777" stroke-width="1.3"/>')],
  'Icons/star_on':  [128, star('#ffd35a', '#8a5a08')],
  'Icons/star_off': [128, star('#3a3326', '#7a6a4a')],
  'Icons/trophy': [128, svg('0 0 24 24', '<path d="M7 3h10v6a5 5 0 0 1-10 0z" fill="#f0c030" stroke="#7a5208" stroke-width="1.2"/><path d="M7 5H3.5a3.5 3.5 0 0 0 4 4.5M17 5h3.5a3.5 3.5 0 0 1-4 4.5" stroke="#f0c030" stroke-width="1.6" fill="none"/><path d="M10.5 14h3v3h-3z" fill="#c8901f"/><rect x="7" y="17" width="10" height="4" rx="1" fill="#8a5a2a" stroke="#4a2a10" stroke-width="1"/><path d="M9.5 5v4" stroke="#fff" stroke-width="1.3" opacity=".6" stroke-linecap="round"/>')],
  'Icons/trophy_off': [128, svg('0 0 24 24', '<path d="M7 3h10v6a5 5 0 0 1-10 0z" fill="#555" stroke="#333" stroke-width="1.2"/><path d="M7 5H3.5a3.5 3.5 0 0 0 4 4.5M17 5h3.5a3.5 3.5 0 0 1-4 4.5" stroke="#555" stroke-width="1.6" fill="none"/><path d="M10.5 14h3v3h-3z" fill="#444"/><rect x="7" y="17" width="10" height="4" rx="1" fill="#444"/>')],
  'Icons/gear': [128, svg('0 0 24 24', '<path d="M12 2l2 2.6 3.2-.6.6 3.2L20.4 9 19 12l1.4 3-2.6 1.8-.6 3.2-3.2-.6L12 22l-2-2.6-3.2.6-.6-3.2L3.6 15 5 12 3.6 9l2.6-1.8.6-3.2 3.2.6z" fill="#cfc4ae" stroke="#4a4030" stroke-width="1.2" stroke-linejoin="round"/><circle cx="12" cy="12" r="3.6" fill="#2a241c"/>')],
  'Icons/paw': [128, svg('0 0 24 24', '<g fill="#e8c97a" stroke="#6b4a12" stroke-width="1"><ellipse cx="12" cy="16" rx="5" ry="4.2"/><ellipse cx="5.5" cy="10.5" rx="2.2" ry="2.8"/><ellipse cx="9.5" cy="6" rx="2.2" ry="2.9"/><ellipse cx="14.5" cy="6" rx="2.2" ry="2.9"/><ellipse cx="18.5" cy="10.5" rx="2.2" ry="2.8"/></g>')],
  'Icons/shop': [128, svg('0 0 24 24', '<path d="M4 9h16l-1.5 12h-13z" fill="#b5532c" stroke="#5a2a10" stroke-width="1.3" stroke-linejoin="round"/><path d="M8 9V7a4 4 0 0 1 8 0v2" stroke="#e8c97a" stroke-width="1.8" fill="none"/><circle cx="12" cy="15" r="2.6" fill="#f0c030" stroke="#7a5208"/>')],
  'Icons/map': [128, svg('0 0 24 24', '<path d="M3 5l6-2 6 2 6-2v16l-6 2-6-2-6 2z" fill="#e8d6a8" stroke="#6b4a12" stroke-width="1.3" stroke-linejoin="round"/><path d="M9 3v16M15 5v16" stroke="#6b4a12" stroke-width="1" opacity=".5"/><path d="M5 15c3-1 3-5 6-5s3 3 7-2" stroke="#b5532c" stroke-width="1.5" fill="none" stroke-dasharray="1.5 1.8"/><path d="M17 6l2 2m0-2l-2 2" stroke="#b5532c" stroke-width="1.4"/>')],
  'Icons/campfire': [128, svg('0 0 24 24', '<path d="M12 3c3 4 5 6 5 10a5 5 0 0 1-10 0c0-2 1-3 2-4 0 2 1 3 2 3-1-3 0-6 1-9z" fill="#ff9a3a" stroke="#8a3a08" stroke-width="1"/><path d="M12 10c1.5 2 2.5 3 2.5 5a2.5 2.5 0 0 1-5 0c0-1.5 1.5-3 2.5-5z" fill="#ffe08a"/><path d="M4 21l16-3M20 21L4 18" stroke="#6b4a2a" stroke-width="2.2" stroke-linecap="round"/>')],
  'Icons/boon': [128, svg('0 0 24 24', '<path d="M12 2l2.2 6.5L21 9l-5.2 4.3L17.5 21 12 17l-5.5 4 1.7-7.7L3 9l6.8-.5z" fill="#c77dff" stroke="#4a1a6a" stroke-width="1.2" stroke-linejoin="round"/><circle cx="12" cy="11.5" r="2.4" fill="#fff" opacity=".7"/>')],
  'Icons/back': [128, svg('0 0 24 24', '<path d="M15 4l-8 8 8 8" stroke="#fff" stroke-width="3" fill="none" stroke-linecap="round" stroke-linejoin="round"/>')],
  'Icons/close': [128, svg('0 0 24 24', '<path d="M5 5l14 14M19 5L5 19" stroke="#fff" stroke-width="3" stroke-linecap="round"/>')],
  // Кнопки: основная (золото) и второстепенная (тёмная бронза), для 9-slice.
  'UI/button': [256, svg('0 0 64 64', '<defs><linearGradient id="b" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#f6dd8a"/><stop offset="1" stop-color="#c8901f"/></linearGradient></defs><rect x="2" y="2" width="60" height="56" rx="14" fill="#4a320c"/><rect x="2" y="2" width="60" height="52" rx="14" fill="url(#b)" stroke="#6b4a12" stroke-width="2"/><rect x="8" y="6" width="48" height="10" rx="5" fill="#fff" opacity=".25"/>')],
  'UI/button_dark': [256, svg('0 0 64 64', '<defs><linearGradient id="b" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#4a3a26"/><stop offset="1" stop-color="#2a2016"/></linearGradient></defs><rect x="2" y="2" width="60" height="56" rx="14" fill="#140e08"/><rect x="2" y="2" width="60" height="52" rx="14" fill="url(#b)" stroke="#8a6630" stroke-width="2"/><rect x="8" y="6" width="48" height="8" rx="4" fill="#fff" opacity=".08"/>')],
  'UI/token_ring': [192, `<div style="width:90%;height:90%;margin:5%;border-radius:50%;box-sizing:border-box;border:12px solid #fff;box-shadow:0 8px 18px #000c"></div>`],
};
for (const [k, v] of Object.entries(DECO)) items['Map/deco_' + k] = [192, v.replace('<svg ', '<svg style="width:100%;height:100%;display:block" ')];
(async () => {
  const br = await chromium.launch(), pg = await br.newPage();
  await pg.setContent('<html><body style="margin:0;background:transparent"><div id="s"></div></body></html>');
  for (const [name, [size, h]] of Object.entries(items)) {
    await pg.evaluate(([size, h]) => { const s = document.getElementById('s'); s.style.cssText = `width:${size}px;height:${size}px`; s.innerHTML = h; }, [size, h]);
    const f = path.join(OUT, name + '.png'); fs.mkdirSync(path.dirname(f), {recursive: true});
    await (await pg.$('#s')).screenshot({path: f, omitBackground: true});
  }
  // Фон титульного экрана, портрет 1080×1920, без надписей.
  const bp = await br.newPage({viewport: {width: 1080, height: 1920}});
  await bp.setContent(`<html><body style="margin:0">${title.replace('class="tbg"', 'style="width:1080px;height:1920px;display:block"')}</body></html>`);
  await bp.screenshot({path: path.join(OUT, 'Bg/title.png')});
  await br.close();
  console.log(Object.keys(items).length + 1, 'png');
})();
