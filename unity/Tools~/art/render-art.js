// Рендер SVG-арта прототипа в PNG для Unity (прозрачный фон).
const fs = require('fs'), path = require('path');
const { chromium } = require('playwright');
const P = '/home/user/path-of-the-keepers/prototype/';
const OUT = process.argv[2];
const ui = fs.readFileSync(P + 'ui.js', 'utf8');
const lib = ui.slice(ui.indexOf('const GEM = ['), ui.indexOf('function render(snap)'));
const html = fs.readFileSync(P + 'index.html', 'utf8');
const defs = html.match(/<svg width="0" height="0"[\s\S]*?<\/svg>/)[0];
const tbg = html.match(/<svg class="tbg"[\s\S]*?<\/svg>/)[0];
const ART = require(P + 'art.js');
(async () => {
  const br = await chromium.launch();
  const pg = await br.newPage();
  await pg.setContent(`<html><body style="margin:0;background:transparent">${defs}<div id="s" style="position:relative"></div></body></html>`);
  await pg.addScriptTag({content: 'var META={spMode:"cc"};' + lib + ';window.L={gem,OBJ_SVG,ROOT_HTML,ICO,tileHTML};'});
  const items = {};
  for (let c = 0; c < 5; c++) items[`Gems/gem${c}`] = [256, `L.gem(${c})`];
  items['Gems/gem_dim_any'] = [256, `'<svg viewBox="0 0 48 48"><circle cx="24" cy="24" r="20" fill="#000" opacity=".4"/></svg>'`];
  // Спецруны — оверлеи поверх руны (берём из tileHTML без самого камня).
  const spOnly = sp => `(()=>{const d=document.createElement('div');d.innerHTML=L.tileHTML({c:0,sp:'${sp}'});const s=d.querySelector('svg.sp');return s?s.outerHTML:''})()`;
  items['Specials/row'] = [256, spOnly('row')];
  items['Specials/col'] = [256, spOnly('col')];
  items['Specials/bomb'] = [256, spOnly('bomb')];
  items['Specials/falcon'] = [256, `(()=>{const d=document.createElement('div');d.innerHTML=L.tileHTML({c:0,sp:'falcon'});return d.querySelector('svg.bird2').outerHTML})()`];
  items['Specials/star'] = [256, `(()=>{const d=document.createElement('div');d.innerHTML=L.tileHTML({c:0,sp:'star'});return '<div style="width:100%;height:100%;border-radius:50%;background:conic-gradient(#ff6b6b,#ffd93d,#6bcb77,#4d96ff,#c77dff,#ff6b6b);box-shadow:inset 0 0 18px #fff">'+d.querySelector('svg').outerHTML+'</div>'})()`];
  items['Obj/rock'] = [256, `L.OBJ_SVG.rock(2)`]; items['Obj/rock1'] = [256, `L.OBJ_SVG.rock(1)`];
  items['Obj/pot'] = [256, `L.OBJ_SVG.pot(0)`]; items['Obj/heart'] = [256, `L.OBJ_SVG.heart(0)`];
  items['Obj/bone'] = [256, `L.OBJ_SVG.bone()`]; items['Obj/fly'] = [256, `L.OBJ_SVG.fly()`];
  items['Obj/root'] = [256, `L.ROOT_HTML.replace('<div class="root">','').replace('</div>','')`];
  items['Obj/mine'] = [256, `'<svg viewBox="0 0 20 20"><circle cx="9" cy="11" r="7" fill="#1a1a1a" stroke="#ffb347" stroke-width="1.4"/><path d="M13 5l3-3" stroke="#ffb347" stroke-width="1.6"/><circle cx="16.5" cy="1.8" r="1.4" fill="#ffd27a"/></svg>'`];
  items['Obj/ice1'] = [256, `'<svg viewBox="0 0 48 48"><rect x="2" y="2" width="44" height="44" rx="9" fill="#bfe6ff" fill-opacity=".38" stroke="#e8f7ff" stroke-width="2"/><path d="M8 12l10 8-4 12M40 10l-12 10 6 14M24 4v12" stroke="#fff" stroke-width="1.6" fill="none" opacity=".9"/><path d="M6 6h14" stroke="#fff" stroke-width="3" opacity=".6" stroke-linecap="round"/></svg>'`];
  items['Obj/ice2'] = [256, `'<svg viewBox="0 0 48 48"><rect x="2" y="2" width="44" height="44" rx="9" fill="#a8dcff" fill-opacity=".62" stroke="#ffffff" stroke-width="3"/><path d="M6 6h18M6 6v12" stroke="#fff" stroke-width="3.4" opacity=".7" stroke-linecap="round"/><path d="M14 40l8-6M30 42l6-8" stroke="#fff" stroke-width="1.4" opacity=".6"/></svg>'`];
  items['Obj/shadow'] = [256, `'<svg viewBox="0 0 48 48"><defs><radialGradient id="sh" cx="50%" cy="50%" r="60%"><stop offset="0" stop-color="#2a0f3a" stop-opacity=".92"/><stop offset=".8" stop-color="#16061f" stop-opacity=".85"/><stop offset="1" stop-color="#16061f" stop-opacity=".5"/></radialGradient></defs><rect x="1" y="1" width="46" height="46" rx="10" fill="url(#sh)"/><g fill="#7a3ea0" opacity=".55"><circle cx="14" cy="16" r="5"/><circle cx="32" cy="30" r="7"/><circle cx="30" cy="12" r="3"/></g><circle cx="18" cy="30" r="2" fill="#c78bff" opacity=".8"/><circle cx="31" cy="20" r="1.5" fill="#c78bff" opacity=".8"/></svg>'`];
  items['Obj/web'] = [256, `'<svg viewBox="0 0 48 48"><g stroke="#f4f4f4" stroke-width="1.3" fill="none" opacity=".85"><path d="M2 2L46 46M46 2L2 46M24 0v48M0 24h48"/><path d="M24 10L34 14 38 24 34 34 24 38 14 34 10 24 14 14z"/><path d="M24 17L29 19 31 24 29 29 24 31 19 29 17 24 19 19z"/><path d="M24 4L38 10 44 24 38 38 24 44 10 38 4 24 10 10z"/></g></svg>'`];
  //items['UI/slot'] = [128, `'<svg viewBox="0 0 48 48"><defs><linearGradient id="sl" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#1a1410"/><stop offset="1" stop-color="#2c241b"/></linearGradient></defs><rect x="1" y="1" width="46" height="46" rx="8" fill="url(#sl)" stroke="#4a3a26" stroke-width="1.2"/><rect x="3" y="3" width="42" height="6" rx="3" fill="#000" opacity=".35"/></svg>'`];
  //items['UI/frame'] = [512, `'<svg viewBox="0 0 120 120"><defs><linearGradient id="fr" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#d9a85a"/><stop offset=".5" stop-color="#7a5224"/><stop offset="1" stop-color="#c08a3e"/></linearGradient></defs><rect x="2" y="2" width="116" height="116" rx="14" fill="#120e0a" stroke="url(#fr)" stroke-width="5"/><rect x="7" y="7" width="106" height="106" rx="10" fill="none" stroke="#3a2a16" stroke-width="2"/><g fill="#e8c27a"><circle cx="9" cy="9" r="3"/><circle cx="111" cy="9" r="3"/><circle cx="9" cy="111" r="3"/><circle cx="111" cy="111" r="3"/></g></svg>'`];
  items['UI/panel'] = [256, `'<svg viewBox="0 0 64 64"><defs><linearGradient id="pn" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#2e241a"/><stop offset="1" stop-color="#1a140e"/></linearGradient></defs><rect x="1.5" y="1.5" width="61" height="61" rx="10" fill="url(#pn)" stroke="#8a6630" stroke-width="2"/><rect x="4" y="4" width="56" height="10" rx="5" fill="#fff" opacity=".05"/></svg>'`];
  const icoKeys = await pg.evaluate(() => Object.keys(L.ICO));
  icoKeys.push('sound');
  for (const k of icoKeys) items['Icons/' + k] = [128, `'<svg viewBox="0 0 24 24"><path d="'+(L.ICO['${k}']||'M4 9h4l5-4v14l-5-4H4zM16 8c2 2 2 6 0 8M19 5c4 4 4 10 0 14')+'" stroke="#fff" stroke-width="2" fill="none" stroke-linecap="round" stroke-linejoin="round"/></svg>'`];
  for (const k of Object.keys(ART)) items['Portraits/' + k] = [512, JSON.stringify(ART[k])];
  for (const [name, [size, expr]] of Object.entries(items)) {
    const ok = await pg.evaluate(([size, expr]) => {
      const s = document.getElementById('s'); s.style.width = s.style.height = size + 'px';
      const h = eval(expr); s.innerHTML = h;
      const svg = s.firstElementChild; if (!svg) return false;
      svg.style.width = svg.style.height = size + 'px'; svg.style.display = 'block'; svg.removeAttribute('class');
      return true;
    }, [size, expr]);
    if (!ok) { console.log('skip', name); continue; }
    const f = path.join(OUT, name + '.png'); fs.mkdirSync(path.dirname(f), {recursive: true});
    await (await pg.$('#s')).screenshot({path: f, omitBackground: true});
  }
  // Фон экрана боя (портрет 1080×1920).
  const bp = await br.newPage({viewport: {width: 1080, height: 1920}});
  await bp.setContent(`<html><body style="margin:0">${tbg.replace('class="tbg"', 'style="width:1080px;height:1920px;display:block"')}</body></html>`);
  const tints = {chapter1: 'none', chapter2: 'hue-rotate(35deg) saturate(.8) brightness(.9)', chapter3: 'hue-rotate(-70deg) saturate(.9) brightness(.8)'};
  fs.mkdirSync(path.join(OUT, 'Bg'), {recursive: true});
  for (const [k, f] of Object.entries(tints)) { await bp.evaluate(f => document.body.firstElementChild.style.filter = f, f); await bp.screenshot({path: path.join(OUT, 'Bg/' + k + '.png')}); }
  await br.close();
  console.log('done', Object.keys(items).length);
})();
