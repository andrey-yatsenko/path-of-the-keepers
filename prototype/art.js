// Портреты героев и врагов: векторные ориентиры в духе «Балто» — живая анатомия зверей,
// мягкие градиенты, выразительные глаза, тёплый свет. Не финальный арт.
(function (root) {
  const G = (id, stops, r) => `<radialGradient id="${id}" cx="45%" cy="35%" r="${r || 75}%">${stops.map(([o, c]) => `<stop offset="${o}" stop-color="${c}"/>`).join('')}</radialGradient>`;
  const L = (id, a, b) => `<linearGradient id="${id}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${a}"/><stop offset="1" stop-color="${b}"/></linearGradient>`;
  // Глаз: белок, радужка, зрачок, два блика.
  const eye = (x, y, r, iris, look = 0, lid) => `<g><ellipse cx="${x}" cy="${y}" rx="${r}" ry="${r * .92}" fill="#f6efe2"/><circle cx="${x + look}" cy="${y + .3}" r="${r * .72}" fill="${iris}"/><circle cx="${x + look}" cy="${y + .3}" r="${r * .38}" fill="#120c08"/><circle cx="${x + look - r * .28}" cy="${y - r * .3}" r="${r * .22}" fill="#fff"/><circle cx="${x + look + r * .25}" cy="${y + r * .25}" r="${r * .1}" fill="#fff" opacity=".8"/>${lid ? `<path d="M${x - r - .5} ${y - r * .15}Q${x} ${y - r * 1.25} ${x + r + .5} ${y - r * .15}L${x + r + .5} ${y - r - 1}L${x - r - .5} ${y - r - 1}z" fill="${lid}"/>` : ''}<ellipse cx="${x}" cy="${y}" rx="${r}" ry="${r * .92}" fill="none" stroke="#1a120c" stroke-width=".9" opacity=".6"/></g>`;
  const nose = (x, y, w) => `<path d="M${x - w} ${y - w * .3}Q${x} ${y - w * .9} ${x + w} ${y - w * .3}Q${x + w * .7} ${y + w * .6} ${x} ${y + w * .7}Q${x - w * .7} ${y + w * .6} ${x - w} ${y - w * .3}z" fill="#1b1512"/><ellipse cx="${x - w * .35}" cy="${y - w * .25}" rx="${w * .3}" ry="${w * .14}" fill="#fff" opacity=".45"/>`;
  let bgN = 0;
  const bg = (a, b) => { const id = 'pbg' + (bgN++); return `<rect width="100" height="100" fill="url(#${id})"/><defs>${G(id, [[0, a], [1, b]], 90)}</defs><circle cx="70" cy="22" r="26" fill="#fff" opacity=".07"/>`; };
  const svg = (defs, body) => `<svg viewBox="0 0 100 100" xmlns="http://www.w3.org/2000/svg" aria-hidden="true"><defs>${defs}</defs>${body}</svg>`;

  const ART = {
    // Джеф: йорк-следопыт. Стальная шерсть сверху, рыжая морда, зелёный капюшон, колчан.
    jeff: svg(G('jf', [[0, '#e7b47a'], [.6, '#c4844a'], [1, '#8a5428']]) + G('js', [[0, '#8fa2b6'], [1, '#3d4b5c']]) + L('jc', '#4f9a46', '#1f4a1c'),
      bg('#2d4a2a', '#0e1a0d') +
      `<path d="M14 100c2-20 16-30 36-30s34 10 36 30z" fill="url(#jc)"/><path d="M30 76l30 24" stroke="#6b4423" stroke-width="5"/><path d="M70 66l6-20 4 2-6 20" fill="#8a5a2c"/><path d="M74 44l4-8 3 9z" fill="#d9d2c0"/>
       <path d="M24 30L30 6l14 20z" fill="url(#js)"/><path d="M29 26l3-14 8 12z" fill="#d79a62"/><path d="M76 30L70 6 56 26z" fill="url(#js)"/><path d="M71 26l-3-14-8 12z" fill="#d79a62"/>
       <path d="M24 40c0-16 12-24 26-24s26 8 26 24c0 6-2 12-5 17l4 14-12-6c-4 3-8 4-13 4s-9-1-13-4l-12 6 4-14c-3-5-5-11-5-17z" fill="url(#jf)"/>
       <path d="M26 34c4-12 14-18 24-18s20 6 24 18c-6-6-14-8-24-8s-18 2-24 8z" fill="url(#js)"/><path d="M50 16c-3 6-2 12 0 16 2-4 3-10 0-16z" fill="#5b6b7c"/>
       <path d="M30 56c-4 6-6 12-4 18M70 56c4 6 6 12 4 18M38 62c-2 6-2 10 0 14M62 62c2 6 2 10 0 14" stroke="#9c6334" stroke-width="2.5" fill="none" stroke-linecap="round" opacity=".7"/>
       ${eye(39, 42, 5.2, '#4a2a14', .6)}${eye(61, 42, 5.2, '#4a2a14', .6)}
       <ellipse cx="50" cy="56" rx="9" ry="6" fill="#f0c896"/>${nose(50, 53, 4)}<path d="M46 59q4 3 8 0" stroke="#3a2214" stroke-width="1.3" fill="none" stroke-linecap="round"/>`),
    // Джессика: йорк-целительница. Розовый бант на хохолке, синий плащ, кулон-сердце.
    jessica: svg(G('jsf', [[0, '#efc08a'], [.6, '#cf9058'], [1, '#93602e']]) + G('jss', [[0, '#a3b3c4'], [1, '#4a5868']]) + L('jsc', '#5fb6ff', '#16457a'),
      bg('#22405e', '#0b1522') +
      `<path d="M14 100c2-20 16-30 36-30s34 10 36 30z" fill="url(#jsc)"/><path d="M42 72q8 6 16 0" stroke="#e2b23a" stroke-width="1.5" fill="none"/><path d="M50 84c-4-4-8-1-6 3l6 6 6-6c2-4-2-7-6-3z" fill="#ff7a9a" stroke="#fff" stroke-width=".8"/>
       <path d="M26 30L31 8l13 18z" fill="url(#jss)"/><path d="M30 26l3-12 7 11z" fill="#dfa46c"/><path d="M74 30L69 8 56 26z" fill="url(#jss)"/><path d="M70 26l-3-12-7 11z" fill="#dfa46c"/>
       <path d="M24 40c0-16 12-24 26-24s26 8 26 24c0 8-3 14-6 19l6 18c-6-1-10-4-13-7-4 2-8 3-13 3s-9-1-13-3c-3 3-7 6-13 7l6-18c-3-5-6-11-6-19z" fill="url(#jsf)"/>
       <path d="M27 34c4-12 13-18 23-18s19 6 23 18c-6-6-13-8-23-8s-17 2-23 8z" fill="url(#jss)"/>
       <path d="M50 18c-8-8-16-6-14 0 2 4 10 3 14 0zM50 18c8-8 16-6 14 0-2 4-10 3-14 0z" fill="#ff6f91" stroke="#b8345a" stroke-width=".8"/><circle cx="50" cy="18" r="3" fill="#e2456f"/>
       ${eye(39, 43, 5.6, '#3a2010', .3, null)}${eye(61, 43, 5.6, '#3a2010', .3, null)}
       <path d="M33 37l-3-2M35 36l-1.5-2.5M65 36l1.5-2.5M67 37l3-2" stroke="#2a1a10" stroke-width="1" stroke-linecap="round"/>
       <ellipse cx="50" cy="57" rx="8.5" ry="5.5" fill="#f5d2a6"/>${nose(50, 54, 3.6)}<path d="M46 59q4 4 8 0" stroke="#3a2214" stroke-width="1.3" fill="none" stroke-linecap="round"/><ellipse cx="38" cy="53" rx="3" ry="1.6" fill="#ff8f8f" opacity=".35"/><ellipse cx="62" cy="53" rx="3" ry="1.6" fill="#ff8f8f" opacity=".35"/>`),
    // Ник: овчарка-страж. Чёпрак, рыжая морда, большие уши, стальной горжет со щитом.
    nick: svg(G('nf', [[0, '#d89a58'], [.6, '#b0702f'], [1, '#6e3f16']]) + G('nb', [[0, '#4a3e34'], [1, '#14100c']]) + L('na', '#c9d0d8', '#5d6772'),
      bg('#3c3f46', '#121418') +
      `<path d="M8 100c2-18 18-28 42-28s40 10 42 28z" fill="url(#na)"/><path d="M30 78h40l-4 10H34z" fill="#8a929c"/><path d="M50 80l7 3v5c0 4-3 6-7 7-4-1-7-3-7-7v-5z" fill="#a3281a" stroke="#e2b23a" stroke-width="1.2"/>
       <path d="M22 34L20 2l22 22z" fill="url(#nb)"/><path d="M25 28l-1-18 12 13z" fill="#7a5034"/><path d="M78 34L80 2 58 24z" fill="url(#nb)"/><path d="M75 28l1-18-12 13z" fill="#7a5034"/>
       <path d="M22 44c0-18 12-28 28-28s28 10 28 28c0 6-2 10-4 14l-8 18c-4 4-10 6-16 6s-12-2-16-6l-8-18c-2-4-4-8-4-14z" fill="url(#nf)"/>
       <path d="M26 38c2-14 12-22 24-22s22 8 24 22c-4-4-8-6-12-6l-8 10-4-2-4 2-8-10c-4 0-8 2-12 6z" fill="url(#nb)"/>
       <path d="M38 52c0 14 4 24 12 28 8-4 12-14 12-28" fill="#c78a4a"/><path d="M41 60c2 10 5 16 9 18 4-2 7-8 9-18-3 2-6 3-9 3s-6-1-9-3z" fill="#3a2a1e"/>
       ${eye(37, 44, 4.8, '#6b3c12', 0, '#3a2a1e')}${eye(63, 44, 4.8, '#6b3c12', 0, '#3a2a1e')}
       ${nose(50, 62, 5)}<path d="M44 72q6 3 12 0" stroke="#1b1512" stroke-width="1.4" fill="none" stroke-linecap="round"/>`),
    // Сем: британский кот-волшебник. Круглый, сизый, медные глаза, красная шляпа со звездой.
    sem: svg(G('sf', [[0, '#b8c2cf'], [.6, '#8692a2'], [1, '#4c5664']]) + L('sh', '#e8562c', '#7d1a0c') + L('sr', '#c43c22', '#5a120a'),
      bg('#4a2418', '#140806') +
      `<path d="M10 100c2-20 18-30 40-30s38 10 40 30z" fill="url(#sr)"/><path d="M40 72l10 14 10-14" stroke="#e2b23a" stroke-width="2" fill="none"/>
       <path d="M22 40l2-18 14 10zM78 40l-2-18-14 10z" fill="#7a8696"/><path d="M25 36l1-10 7 6zM75 36l-1-10-7 6z" fill="#d9a0a6"/>
       <ellipse cx="50" cy="50" rx="30" ry="25" fill="url(#sf)"/><ellipse cx="34" cy="58" rx="11" ry="8" fill="#9aa5b4"/><ellipse cx="66" cy="58" rx="11" ry="8" fill="#9aa5b4"/>
       <path d="M18 30c10-3 54-3 64 0-4 4-60 4-64 0z" fill="#8a1e0e"/><path d="M28 29c6-16 14-26 30-28-4 6-8 14-8 28z" fill="url(#sh)"/><path d="M44 14l2 4 4 .5-3 3 1 4-4-2-4 2 1-4-3-3 4-.5z" fill="#ffd35a"/>
       ${eye(39, 47, 6, '#e3902c', 0, '#7a8696')}${eye(61, 47, 6, '#e3902c', 0, '#7a8696')}
       <path d="M47 56h6l-3 3z" fill="#8a5a62"/><path d="M50 59v2M50 61q-4 3-7 0M50 61q4 3 7 0" stroke="#3a3440" stroke-width="1.1" fill="none" stroke-linecap="round"/>
       <path d="M30 58l-14-2M30 61l-13 2M70 58l14-2M70 61l13 2" stroke="#e8e8e8" stroke-width=".7" opacity=".8"/>`),
    // Чарльз: шотландский вислоухий кот-плут. Серебристый табби, прижатые уши, хитрая ухмылка, капюшон.
    charles: svg(G('cf', [[0, '#e4ddd0'], [.6, '#b8ae9e'], [1, '#76695a']]) + L('ch', '#5a3a7a', '#1e1030'),
      bg('#2a1c3c', '#0c0814') +
      `<path d="M14 100c2-26 16-40 36-40s34 14 36 40z" fill="url(#ch)"/><path d="M14 100c0-30 8-60 36-66 28 6 36 36 36 66-6-26-16-40-36-40S20 74 14 100z" fill="#3a2452"/>
       <ellipse cx="50" cy="52" rx="24" ry="21" fill="url(#cf)"/>
       <path d="M30 36q4-6 10-6-2 5-8 8zM70 36q-4-6-10-6 2 5 8 8z" fill="#9a8e7e"/>
       <path d="M42 33l2 8M50 31v9M58 33l-2 8M30 50l7 1M30 55l7-1M70 50l-7 1M70 55l-7-1" stroke="#6e604f" stroke-width="2" stroke-linecap="round"/>
       ${eye(41, 48, 5, '#7fd06a', 1, '#b8ae9e')}${eye(59, 48, 5, '#7fd06a', 1, '#b8ae9e')}
       <path d="M47 57h6l-3 3z" fill="#c98a8a"/><path d="M50 60q-3 3-7 1M50 60q5 4 10-1" stroke="#3a3028" stroke-width="1.2" fill="none" stroke-linecap="round"/>
       <path d="M34 58l-14 0M34 61l-13 3M66 58l14 0M66 61l13 3" stroke="#f4f0e8" stroke-width=".6" opacity=".8"/>
       <path d="M50 76l2.5 5 5.5.6-4 3.8 1 5.4L50 88l-5 2.8 1-5.4-4-3.8 5.5-.6z" fill="#ffd35a" stroke="#8a6a10" stroke-width=".8"/>`),

    // Враги
    rat: svg(G('rf', [[0, '#a8a39a'], [.6, '#7d7870'], [1, '#45413c']]),
      bg('#3a2a20', '#100a08') +
      `<path d="M16 100c2-18 14-26 34-26s32 8 34 26z" fill="#5a4a3a"/><path d="M30 74l20 8 20-8-4 8H34z" fill="#a3281a"/>
       <circle cx="26" cy="30" r="14" fill="#7d7870"/><circle cx="26" cy="30" r="9" fill="#d99a9a"/><circle cx="74" cy="30" r="14" fill="#7d7870"/><circle cx="74" cy="30" r="9" fill="#d99a9a"/>
       <path d="M28 44c0-14 10-20 22-20s22 6 22 20c0 10-10 24-22 34-12-10-22-24-22-34z" fill="url(#rf)"/>
       <path d="M30 36c6-8 34-8 40 0-4-2-10-3-20-3s-16 1-20 3z" fill="#a3281a"/><path d="M68 34l8-4-2 8z" fill="#a3281a"/>
       ${eye(41, 46, 4, '#d9502e', .5, '#6a655e')}<path d="M54 40l14 12M56 46a5 5 0 1 0 8 0" stroke="#1a120c" stroke-width="1.6" fill="#1a120c"/>
       ${nose(50, 74, 3)}<path d="M44 70l-16-2M44 72l-15 3M56 70l16-2M56 72l15 3" stroke="#ddd" stroke-width=".6"/><path d="M47 78h6v3h-6z" fill="#f4ecd8"/>`),
    ratking: svg(G('kf', [[0, '#8a8094'], [.6, '#5a5064'], [1, '#2a2430']]) + L('kc', '#5a2a7a', '#14061e'),
      bg('#2a0f3a', '#08020c') +
      `<path d="M8 100c2-22 16-30 42-30s40 8 42 30z" fill="url(#kc)"/><path d="M20 76c10 6 50 6 60 0" stroke="#e2b23a" stroke-width="2" fill="none"/>
       <circle cx="24" cy="34" r="14" fill="#5a5064"/><circle cx="24" cy="34" r="8" fill="#9a6a8a"/><circle cx="76" cy="34" r="14" fill="#5a5064"/><circle cx="76" cy="34" r="8" fill="#9a6a8a"/>
       <path d="M28 48c0-14 10-20 22-20s22 6 22 20c0 10-10 22-22 30-12-8-22-20-22-30z" fill="url(#kf)"/>
       <path d="M32 26l4-16 7 9 7-12 7 12 7-9 4 16z" fill="#e2b23a" stroke="#8a6a10" stroke-width="1"/><circle cx="50" cy="18" r="2.5" fill="#b07ae0"/>
       <ellipse cx="41" cy="48" rx="4.5" ry="3.5" fill="#d58aff"/><ellipse cx="59" cy="48" rx="4.5" ry="3.5" fill="#d58aff"/><circle cx="41" cy="48" r="1.5" fill="#fff"/><circle cx="59" cy="48" r="1.5" fill="#fff"/>
       <path d="M36 43l10 3M64 43l-10 3" stroke="#1a0c20" stroke-width="2" stroke-linecap="round"/>${nose(50, 72, 3)}<path d="M46 76l2 4 2-3 2 3 2-4" fill="#f4ecd8"/>`),
    shaman: svg(G('shf', [[0, '#9a9a84'], [1, '#4a4a3a']]),
      bg('#243a1e', '#0a1208') +
      `<circle cx="30" cy="38" r="9" fill="#6a6a56"/><circle cx="30" cy="38" r="5" fill="#b88a8a"/><circle cx="70" cy="38" r="9" fill="#6a6a56"/><circle cx="70" cy="38" r="5" fill="#b88a8a"/><path d="M12 100c2-26 16-42 38-46 22 4 36 20 38 46z" fill="#3a5a2a"/><path d="M14 100c0-34 10-62 36-70 26 8 36 36 36 70-6-24-18-40-36-44-18 4-30 20-36 44z" fill="#2a4220"/>
       <path d="M32 48c0-12 8-18 18-18s18 6 18 18c0 9-8 20-18 28-10-8-18-19-18-28z" fill="url(#shf)"/>
       ${eye(42, 48, 3.6, '#8fd16a', 0, '#6a6a56')}${eye(58, 48, 3.6, '#8fd16a', 0, '#6a6a56')}${nose(50, 72, 2.6)}
       <path d="M32 80q18 10 36 0" stroke="#e8dcc0" stroke-width="2.5" stroke-dasharray="3 3" fill="none"/><circle cx="50" cy="86" r="3.5" fill="#e8dcc0"/>`),
    necro: svg(L('nc', '#2a1e3a', '#08040e'),
      bg('#1e1630', '#050308') +
      `<path d="M10 100c0-40 14-74 40-80 26 6 40 40 40 80z" fill="url(#nc)"/><path d="M28 56c0-14 10-24 22-24s22 10 22 24c0 8-8 18-22 24-14-6-22-16-22-24z" fill="#0a0612"/>
       <ellipse cx="42" cy="54" rx="4" ry="3" fill="#b07ae0"/><ellipse cx="58" cy="54" rx="4" ry="3" fill="#b07ae0"/><circle cx="42" cy="54" r="1.4" fill="#fff"/><circle cx="58" cy="54" r="1.4" fill="#fff"/>
       <path d="M47 70h6l-3 4z" fill="#6a5a7a"/><path d="M80 30v70" stroke="#5a4a3a" stroke-width="3"/><circle cx="80" cy="26" r="7" fill="#e8dcc0"/><circle cx="78" cy="25" r="1.5" fill="#1e1630"/><circle cx="82" cy="25" r="1.5" fill="#1e1630"/><circle cx="80" cy="26" r="12" fill="#b07ae0" opacity=".18"/>`),
    badger: svg(G('bf', [[0, '#9a968e'], [.6, '#6e6a62'], [1, '#34302c']]),
      bg('#3a3a34', '#101010') +
      `<path d="M4 100c4-24 20-34 46-34s42 10 46 34z" fill="#4a4640"/>
       <ellipse cx="22" cy="34" rx="7" ry="6" fill="#2a2622"/><ellipse cx="78" cy="34" rx="7" ry="6" fill="#2a2622"/>
       <path d="M18 50c0-18 14-28 32-28s32 10 32 28c0 14-14 28-32 32-18-4-32-18-32-32z" fill="url(#bf)"/>
       <path d="M30 28c4 10 8 30 10 52-6-4-14-14-16-24 0-12 2-22 6-28zM70 28c-4 10-8 30-10 52 6-4 14-14 16-24 0-12-2-22-6-28z" fill="#1a1714"/><path d="M46 24c-2 16-2 34 4 56 6-22 6-40 4-56-2-1-6-1-8 0z" fill="#f2eee6"/>
       ${eye(38, 50, 3.4, '#e2b23a', 0, '#1a1714')}${eye(62, 50, 3.4, '#e2b23a', 0, '#1a1714')}${nose(50, 74, 4.5)}<path d="M40 80l3 6 2-5M60 80l-3 6-2-5" fill="#f4ecd8"/>`),
    bat: svg(G('btf', [[0, '#8a6a5a'], [1, '#3a2620']]),
      bg('#1e1630', '#060410') +
      `<path d="M50 50L4 30c6 10 4 18 0 26 8-4 14-2 18 4 2-8 8-10 14-6zM50 50l46-20c-6 10-4 18 0 26-8-4-14-2-18 4-2-8-8-10-14-6z" fill="#2a1e2a" stroke="#4a3a4a"/>
       <path d="M36 34L32 12l12 14zM64 34l4-22-12 14z" fill="#5a4038"/><path d="M37 30l-2-12 6 8zM63 30l2-12-6 8z" fill="#c98a8a"/>
       <ellipse cx="50" cy="48" rx="16" ry="18" fill="url(#btf)"/>${eye(43, 45, 4.4, '#ff6a4a', 0)}${eye(57, 45, 4.4, '#ff6a4a', 0)}
       <path d="M46 54h8l-4 3z" fill="#2a1a14"/><path d="M45 60l2 4 1-4M55 60l-2 4-1-4" fill="#fff"/><path d="M44 59q6 3 12 0" stroke="#1a0c08" stroke-width="1.2" fill="none"/>`),
    wolf: svg(G('wf', [[0, '#c4c8cc'], [.6, '#8a9098'], [1, '#3e444c']]),
      bg('#2c3440', '#0a0c10') +
      `<path d="M8 100c2-20 18-30 42-30s40 10 42 30z" fill="#4a5058"/>
       <path d="M24 36L20 6l20 20zM76 36L80 6 60 26z" fill="#5a6068"/><path d="M26 30l-2-16 10 11zM74 30l2-16-10 11z" fill="#c98a8a"/>
       <path d="M22 46c0-18 12-28 28-28s28 10 28 28c0 8-4 14-8 18l-6 14c-4 4-9 6-14 6s-10-2-14-6l-6-14c-4-4-8-10-8-18z" fill="url(#wf)"/>
       <path d="M40 56c0 12 4 20 10 24 6-4 10-12 10-24" fill="#d8dce0"/>${eye(37, 46, 4.6, '#f0c020', 0, '#4a5058')}${eye(63, 46, 4.6, '#f0c020', 0, '#4a5058')}
       <path d="M30 40l12 4M70 40l-12 4" stroke="#2a2e34" stroke-width="2" stroke-linecap="round"/>${nose(50, 64, 4.4)}<path d="M43 74l2 5 2-4M57 74l-2 5-2-4" fill="#fff"/>`),
    wolfboss: null,
    boar: svg(G('bof', [[0, '#9a6a4a'], [.6, '#6e4428'], [1, '#341e10']]),
      bg('#3a2a1a', '#100a04') +
      `<path d="M6 100c4-22 20-32 44-32s40 10 44 32z" fill="#4a3020"/><path d="M26 30l-6-14 14 8zM74 30l6-14-14 8z" fill="#5a3820"/>
       <path d="M22 48c0-16 12-26 28-26s28 10 28 26c0 14-12 28-28 30-16-2-28-16-28-30z" fill="url(#bof)"/><path d="M40 22l4 10 6-12 6 12 4-10" stroke="#2a180c" stroke-width="2" fill="none"/>
       ${eye(38, 44, 3.6, '#d9502e', 0, '#4a2a14')}${eye(62, 44, 3.6, '#d9502e', 0, '#4a2a14')}<ellipse cx="50" cy="64" rx="12" ry="9" fill="#c98a7a"/><ellipse cx="45" cy="64" rx="2.2" ry="3" fill="#3a1e14"/><ellipse cx="55" cy="64" rx="2.2" ry="3" fill="#3a1e14"/>
       <path d="M36 70q-6-2-6-12 4 6 8 8zM64 70q6-2 6-12-4 6-8 8z" fill="#f4ecd8"/>`),
    crow: svg(G('crf', [[0, '#4a4a5a'], [1, '#0e0e14']]),
      bg('#2c2c38', '#08080c') +
      `<path d="M12 100c4-24 18-36 38-36s34 12 38 36z" fill="#1a1a22"/><path d="M30 70l-14 30M70 70l14 30" stroke="#2a2a36" stroke-width="4"/>
       <ellipse cx="50" cy="46" rx="22" ry="22" fill="url(#crf)"/>${eye(42, 42, 4.6, '#e2b23a', 1)}${eye(60, 42, 4, '#e2b23a', 1)}
       <path d="M44 52l6-2 22 8-22 6-6-4z" fill="#3a3220"/><path d="M50 56l22 2-22 6z" fill="#221c12"/><path d="M36 26l6 6M44 22l2 8" stroke="#2a2a36" stroke-width="3" stroke-linecap="round"/>`),
    scarecrow: svg(G('scf', [[0, '#e8d4a0'], [1, '#a88a50']]),
      bg('#3a3a1e', '#101008') +
      `<path d="M10 100c4-20 18-28 40-28s36 8 40 28z" fill="#6a5a8a"/><path d="M30 76l-10 8M70 76l10 8M40 78l-4 10M60 78l4 10" stroke="#e8c870" stroke-width="2"/>
       <ellipse cx="50" cy="50" rx="22" ry="24" fill="url(#scf)"/><path d="M28 34q22-10 44 0-6-18-22-20-16 2-22 20z" fill="#8a6a2a"/><path d="M14 36q36-8 72 0-36 6-72 0z" fill="#a88a3a"/>
       <path d="M38 46l6 6M44 46l-6 6M56 46l6 6M62 46l-6 6" stroke="#3a2a14" stroke-width="2.4" stroke-linecap="round"/><path d="M38 64q12 6 24 0" stroke="#3a2a14" stroke-width="1.6" fill="none" stroke-dasharray="2 2"/>`),
    frost: svg(G('ff', [[0, '#ffffff'], [.5, '#bfe6ff'], [1, '#4a8ab0']]),
      bg('#1e3a50', '#060e16') +
      `<path d="M50 14c-20 10-30 30-26 50 4 16 14 26 26 36 12-10 22-20 26-36 4-20-6-40-26-50z" fill="url(#ff)" opacity=".85"/><path d="M50 22v60M30 52h40M36 36l28 32M64 36L36 68" stroke="#fff" stroke-width="1" opacity=".5"/>
       ${eye(42, 50, 4.4, '#2a6a9a', 0)}${eye(58, 50, 4.4, '#2a6a9a', 0)}<path d="M44 64q6 3 12 0" stroke="#2a5a7a" stroke-width="1.4" fill="none"/>`),
    // Паучиха-ткачиха: восемь глаз, мохнатые лапы, паутина фоном.
    spider: svg(G('spf', [[0, '#7a5a8a'], [.6, '#4a2e5a'], [1, '#1a0e24']]),
      bg('#22182e', '#06040a') +
      `<g stroke="#ffffff22" stroke-width=".7" fill="none"><path d="M50 0V100M0 50H100M10 10L90 90M90 10L10 90"/><circle cx="50" cy="50" r="18"/><circle cx="50" cy="50" r="32"/><circle cx="50" cy="50" r="46"/></g>
       <g stroke="#2a1a34" stroke-width="5" stroke-linecap="round" fill="none"><path d="M38 56L18 44 8 60M36 62L16 66 10 84M62 56l20-12 10 16M64 62l20 4 6 18M40 50L24 30 14 34M60 50l16-20 10 4"/></g>
       <ellipse cx="50" cy="74" rx="20" ry="18" fill="url(#spf)"/><path d="M42 70l8 10 8-10" stroke="#c43c22" stroke-width="2.4" fill="none"/>
       <ellipse cx="50" cy="52" rx="15" ry="13" fill="url(#spf)"/>
       ${eye(44, 48, 3.4, '#e03a3a', 0)}${eye(56, 48, 3.4, '#e03a3a', 0)}<g fill="#e03a3a"><circle cx="40" cy="42" r="1.6"/><circle cx="60" cy="42" r="1.6"/><circle cx="46" cy="40" r="1.3"/><circle cx="54" cy="40" r="1.3"/><circle cx="37" cy="49" r="1.2"/><circle cx="63" cy="49" r="1.2"/></g>
       <path d="M45 58l-2 6M55 58l2 6" stroke="#e8e2d0" stroke-width="2" stroke-linecap="round"/>`),
    // Древень-корень: старый дуб с лицом в коре, светящиеся янтарные глаза.
    oak: svg(L('okb', '#6a4a2c', '#2a1a0c') + G('okl', [[0, '#7fbf5a'], [1, '#2a4a1c']]),
      bg('#1e2a16', '#060a04') +
      `<circle cx="20" cy="22" r="18" fill="url(#okl)"/><circle cx="50" cy="14" r="20" fill="url(#okl)"/><circle cx="80" cy="22" r="18" fill="url(#okl)"/>
       <path d="M26 100c4-18 4-40 6-58 8-6 28-6 36 0 2 18 2 40 6 58z" fill="url(#okb)"/>
       <path d="M30 100c-8-4-16-2-24 0M70 100c8-4 16-2 24 0M34 86c-6 2-12 8-16 14" stroke="#4a3018" stroke-width="5" fill="none" stroke-linecap="round"/>
       <g stroke="#1a0e04" stroke-width="1.4" fill="none" opacity=".7"><path d="M38 46v20M62 48v18M50 70v24M42 80l-4 12"/></g>
       <path d="M38 54q6-6 10 0M52 54q6-6 10 0" stroke="#1a0e04" stroke-width="3" fill="none"/>
       <circle cx="43" cy="56" r="3.2" fill="#ffb347"/><circle cx="57" cy="56" r="3.2" fill="#ffb347"/><circle cx="43" cy="56" r="1.2" fill="#fff6c0"/><circle cx="57" cy="56" r="1.2" fill="#fff6c0"/>
       <path d="M42 68q8 5 16 0" stroke="#1a0e04" stroke-width="2.6" fill="none"/>`),
  };
  ART.wolfboss = ART.wolf.replace('#f0c020', '#ff5a2a').replace(/#c4c8cc/g, '#a8acb4').replace('<path d="M30 40l12 4M70 40l-12 4"', '<path d="M30 60l10-10M36 64l6-12" stroke="#a3281a" stroke-width="2"/><path d="M30 40l12 4M70 40l-12 4"');
  root.ART = ART;
  if (typeof module !== 'undefined') module.exports = ART;
})(typeof window !== 'undefined' ? window : globalThis);
