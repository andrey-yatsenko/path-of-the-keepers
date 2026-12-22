// Предметы бустеров, огонь и волны стихий: рисованные SVG в стиле UI-кита → Assets/Resources/Art/Kit/Fx/*.png.
// Запуск: node boosters.js (нужен playwright с Chromium).
const { chromium } = require('playwright'), path = require('path');
const OUT = path.join(__dirname, '../../Assets/Resources/Art/Kit/Fx'), INK = '#2a1a10';
const grad = (id, stops, dir = 'x1="0" y1="0" x2="0" y2="1"') => `<linearGradient id="${id}" ${dir}>${stops.map(([o, c]) => `<stop offset="${o}" stop-color="${c}"/>`).join('')}</linearGradient>`;
const across = 'x1="0" y1="0" x2="1" y2="0"';
const DEFS = grad('wood', [[0, '#5b3518'], [.35, '#a86a35'], [.6, '#8a5227'], [1, '#4a2a12']], across)
  + grad('steel', [[0, '#d7dde3'], [.4, '#9aa3ad'], [.75, '#6c7580'], [1, '#4b535d']])
  + grad('face', [[0, '#f2f5f8'], [1, '#8b949f']]) + grad('gold', [[0, '#ffe9a0'], [.5, '#e0a93c'], [1, '#8f5d17']])
  + grad('cloth', [[0, '#c9382c'], [.6, '#9d221c'], [1, '#6f1413']]) + grad('glass', [[0, '#e9fbff'], [1, '#8fd0ee']]) + grad('brew', [[0, '#66c9ff'], [1, '#1352b8']])
  + grad('fireO', [[0, '#ff9a1f'], [.55, '#f4511e'], [1, '#c62412']]) + grad('fireM', [[0, '#ffd84a'], [1, '#ff8a12']]) + grad('fireI', [[0, '#fffbe0'], [1, '#ffe066']]) + grad('leaf', [[0, '#a6e84f'], [1, '#2f8a2c']]);
const line = `stroke="${INK}" stroke-width="7" stroke-linejoin="round" stroke-linecap="round"`;
const paw = (x, y, k) => `<g transform="translate(${x} ${y}) scale(${k})" fill="url(#gold)" stroke="${INK}" stroke-width="3"><ellipse cx="0" cy="14" rx="19" ry="15"/><ellipse cx="-24" cy="-6" rx="7" ry="10"/><ellipse cx="-9" cy="-19" rx="7.500" ry="11"/><ellipse cx="9" cy="-19" rx="7.500" ry="11"/><ellipse cx="24" cy="-6" rx="7" ry="10"/></g>`;
const flame = (o, m, i) => `<path d="${o}" fill="url(#fireO)"/><path d="${m}" fill="url(#fireM)"/><path d="${i}" fill="url(#fireI)"/>`;
const ART = {
  // Рукоять внизу, голова вверху: код вращает молот вокруг конца рукояти.
  hammer: `<rect x="113" y="70" width="30" height="180" rx="10" fill="url(#wood)" ${line}/>
    <g fill="#6b3a1c" stroke="${INK}" stroke-width="4"><rect x="110" y="196" width="36" height="12" rx="5"/><rect x="110" y="214" width="36" height="12" rx="5"/></g>
    <path d="M52 22 H204 L212 34 V96 L204 108 H52 L44 96 V34Z" fill="url(#steel)" ${line}/>
    <path d="M44 34 L52 22 H78 V108 H52 L44 96Z" fill="url(#face)" ${line}/><path d="M212 34 L204 22 H178 V108 H204 L212 96Z" fill="url(#face)" ${line}/>
    <rect x="100" y="16" width="56" height="98" rx="8" fill="url(#gold)" ${line}/><path d="M128 36 L146 65 L128 94 L110 65Z" fill="#b8791f" stroke="${INK}" stroke-width="4"/><path d="M128 46 L139 65 L128 65Z" fill="#fff0b5"/>
    <path d="M84 34 H94 M162 34 H172 M54 38 V60" stroke="#fff" stroke-opacity=".75" stroke-width="5" stroke-linecap="round" fill="none"/>`,
  torch: `<path d="M112 128 H146 L138 248 H120Z" fill="url(#wood)" ${line}/><path d="M120 176 L139 164 M119 200 L140 188 M121 222 L138 212" stroke="${INK}" stroke-width="4" stroke-opacity=".6"/>
    <path d="M100 100 H158 L150 138 H108Z" fill="#7c5a34" ${line}/><path d="M104 114 H154" stroke="url(#gold)" stroke-width="10"/>
    ${flame('M129 4 C150 34 180 48 172 84 C168 108 148 116 129 116 C108 116 88 106 86 82 C84 60 102 56 100 32 C112 38 116 46 117 54 C126 44 132 24 129 4Z', 'M130 40 C142 58 158 66 153 88 C150 104 140 110 129 110 C116 110 104 102 105 86 C106 74 116 72 117 62 C126 66 131 54 130 40Z', 'M130 72 C138 82 142 86 139 96 C137 103 133 106 128 106 C121 106 117 101 118 94 C119 86 127 84 130 72Z')}`,
  banner: `<rect x="120" y="26" width="16" height="226" rx="7" fill="url(#wood)" ${line}/><path d="M128 2 L142 26 L128 40 L114 26Z" fill="url(#gold)" ${line}/>
    <rect x="42" y="40" width="172" height="15" rx="7" fill="url(#gold)" ${line}/>
    <path d="M56 54 H200 V170 L164 148 L128 178 L92 148 L56 170Z" fill="url(#cloth)" ${line}/><path d="M68 62 H188 V148 L164 133 L128 162 L92 133 L68 148Z" fill="none" stroke="url(#gold)" stroke-width="5"/>${paw(128, 100, 1.05)}`,
  elixir: `<path d="M104 60 H152 V108 C192 122 214 152 214 182 C214 222 176 246 128 246 C80 246 42 222 42 182 C42 152 64 122 104 108Z" fill="url(#glass)" ${line}/>
    <path d="M54 170 C82 158 104 182 132 172 C160 162 180 164 202 172 C206 214 172 235 128 235 C84 235 50 214 54 170Z" fill="url(#brew)"/>
    <g fill="#dff6ff"><circle cx="96" cy="200" r="8"/><circle cx="142" cy="212" r="6"/><circle cx="162" cy="190" r="9"/><circle cx="120" cy="188" r="4"/></g>
    <path d="M70 148 C78 134 90 126 102 122" stroke="#fff" stroke-width="9" stroke-linecap="round" fill="none"/><rect x="96" y="54" width="64" height="18" rx="8" fill="url(#gold)" ${line}/>`,
  staff: `<path d="M128 250 C120 190 136 150 124 112 C112 74 146 50 164 66 C182 82 160 106 146 92" fill="none" stroke="${INK}" stroke-width="32" stroke-linecap="round"/>
    <path d="M128 250 C120 190 136 150 124 112 C112 74 146 50 164 66 C182 82 160 106 146 92" fill="none" stroke="#9a6231" stroke-width="19" stroke-linecap="round"/><path d="M124 240 C117 190 131 150 119 112 C113 86 126 66 142 60" fill="none" stroke="#d39a5c" stroke-width="5" stroke-linecap="round"/>
    <circle cx="150" cy="30" r="17" fill="url(#brew)" ${line}/><circle cx="145" cy="25" r="5" fill="#fff"/>`,
  flame1: flame('M126 6 C150 50 206 82 204 158 C202 216 170 250 128 250 C82 250 50 218 52 166 C54 124 86 112 82 62 C102 74 110 92 112 108 C128 82 134 44 126 6Z', 'M130 78 C146 112 178 134 172 184 C168 222 150 242 128 242 C102 242 80 222 82 188 C84 160 104 154 106 124 C122 132 134 108 130 78Z', 'M130 146 C142 168 152 178 148 206 C146 226 138 236 127 236 C112 236 104 224 106 206 C108 190 126 180 130 146Z'),
  flame2: flame('M150 4 C140 54 192 76 202 134 C214 206 176 250 128 250 C84 250 48 222 54 170 C58 138 78 130 80 96 C92 104 98 112 100 124 C122 100 118 46 150 4Z', 'M138 86 C132 122 172 136 172 186 C172 224 150 242 126 242 C100 242 80 220 86 190 C90 170 104 164 106 146 C120 142 124 112 138 86Z', 'M134 150 C132 172 152 182 148 210 C145 228 136 236 126 236 C112 236 104 224 107 208 C110 192 128 180 134 150Z'),
  // Волны стихий по собранному ряду: низ картинки — низ клетки.
  wave: `<path d="M8 248 C14 150 60 52 150 44 C206 40 240 82 230 124 C222 154 184 158 176 132 C172 114 188 106 196 114 C190 88 156 90 148 124 C138 170 186 214 250 220 V248Z" fill="url(#brew)" stroke="#e9fbff" stroke-width="7" stroke-linejoin="round"/>
    <path d="M36 240 C44 166 78 96 134 78 M66 240 C70 190 88 142 120 116 M98 240 C98 212 106 190 120 176" fill="none" stroke="#9fe0ff" stroke-width="9" stroke-linecap="round"/><g fill="#fff"><circle cx="150" cy="44" r="13"/><circle cx="184" cy="48" r="16"/><circle cx="214" cy="68" r="14"/><circle cx="230" cy="98" r="12"/><circle cx="228" cy="124" r="9"/><circle cx="120" cy="22" r="7"/><circle cx="222" cy="26" r="8"/><circle cx="246" cy="60" r="5"/></g>`,
  spikes: `${[['30 250 62 118 104 250', 0], ['150 250 204 96 232 250', 0], ['74 250 130 12 180 250', 1]].map(([p, big]) => { const [a, b, x, y, c, d] = p.split(' ').map(Number); return `<path d="M${a} ${b} L${x - 12} ${y + 44} L${x} ${y} L${x + 14} ${y + 38} L${c} ${d}Z" fill="url(#steel)" ${line}/><path d="M${x} ${y} L${x + 14} ${y + 38} L${c} ${d} H${x + 6}Z" fill="#3d444c" fill-opacity=".55"/><path d="M${x - 8} ${y + 40} L${a + 22} ${b - 14}" stroke="#fff" stroke-opacity=".8" stroke-width="${big ? 8 : 5}" stroke-linecap="round"/>`; }).join('')}`,
  vine: `<g stroke="${INK}" stroke-width="16" fill="none" stroke-linecap="round"><path d="M128 250 C120 190 146 150 124 84"/><path d="M126 200 C90 184 66 164 60 128 M130 176 C166 164 190 140 198 104"/></g><g stroke="#5fae3a" stroke-width="8" fill="none" stroke-linecap="round"><path d="M128 250 C120 190 146 150 124 84"/><path d="M126 200 C90 184 66 164 60 128 M130 176 C166 164 190 140 198 104"/></g>
    ${[[124, 90, 0, 1.25], [60, 132, -32, 1], [198, 108, 30, 1.05], [92, 188, -72, .75], [166, 160, 74, .75], [118, 222, -60, .7], [136, 214, 62, .7]].map(([x, y, a, k]) => `<g transform="translate(${x} ${y}) rotate(${a}) scale(${k})"><path d="M0 6 C-36 -14 -32 -52 0 -80 C32 -52 36 -14 0 6Z" fill="url(#leaf)" ${line}/><path d="M0 0 V-58 M0 -18 L-14 -32 M0 -18 L14 -32" stroke="#e6ffb0" stroke-width="5" stroke-linecap="round" fill="none"/></g>`).join('')}`,
  nova: `<path d="M128 2 L146 96 L216 40 L160 110 L254 128 L160 146 L216 216 L146 160 L128 254 L110 160 L40 216 L96 146 L2 128 L96 110 L40 40 L110 96Z" fill="url(#gold)" stroke="#fff3c0" stroke-width="6" stroke-linejoin="round"/><path d="M128 60 L139 117 L196 128 L139 139 L128 196 L117 139 L60 128 L117 117Z" fill="#fffbe0"/>`,
  cracks: (() => { let s = 5; const r = () => (s = (s * 16807) % 2147483647) / 2147483647; let d = '';
    for (let i = 0; i < 9; i++) { let a = i / 9 * 6.283 + r() * .4, x = 128, y = 128; d += `M${x} ${y}`; for (let k = 0; k < 4; k++) { a += (r() - .5) * .9; const l = 18 + r() * 16; x += Math.cos(a) * l; y += Math.sin(a) * l; d += `L${x.toFixed(1)} ${y.toFixed(1)}`; if (k === 1) d += `l${(Math.cos(a + .9) * 20).toFixed(1)} ${(Math.sin(a + .9) * 20).toFixed(1)}M${x.toFixed(1)} ${y.toFixed(1)}`; } }
    return `<g fill="none" stroke-linejoin="round" stroke-linecap="round"><path d="${d}" stroke="#fff4d0" stroke-opacity=".55" stroke-width="10"/><path d="${d}" stroke="${INK}" stroke-width="6"/></g>`; })(),
};
(async () => {
  const b = await chromium.launch(), p = await b.newPage({ viewport: { width: 256, height: 256 } });
  for (const [name, body] of Object.entries(ART)) {
    await p.setContent(`<style>*{margin:0}svg{display:block}</style><svg width="256" height="256" viewBox="0 0 256 256" xmlns="http://www.w3.org/2000/svg"><defs>${DEFS}</defs>${body}</svg>`);
    await p.screenshot({ path: path.join(OUT, name + '.png'), omitBackground: true });
  }
  await b.close();
})();
