// Предметы бустеров: объёмные модели с настоящим светом → Assets/Resources/Art/Fx/prop_*.png (512×512).
// Запуск: NODE_PATH=<папка с three и playwright> node props.js
const { chromium } = require('playwright'), http = require('http'), fs = require('fs'), path = require('path');
const OUT = path.join(__dirname, '../../Assets/Resources/Art/Fx'), THREE_DIR = path.dirname(path.dirname(require.resolve('three')));

async function scene() {
  const T = await import('/three/build/three.module.js'), { RoomEnvironment } = await import('/three/examples/jsm/environments/RoomEnvironment.js'), { RoundedBoxGeometry } = await import('/three/examples/jsm/geometries/RoundedBoxGeometry.js');
  const gl = new T.WebGLRenderer({ alpha: true, antialias: true, preserveDrawingBuffer: true }); gl.setSize(1024, 1024); gl.toneMapping = T.ACESFilmicToneMapping; gl.toneMappingExposure = .72;
  document.body.append(gl.domElement);
  const env = new T.PMREMGenerator(gl).fromScene(new RoomEnvironment(), 0.04).texture;
  let seed = 9; const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
  // Рисованная кистью поверхность: пятна и прожилки, из неё же рельеф.
  const paint = (base, spots, streaks, rx = 1, ry = 1) => {
    const c = document.createElement('canvas'); c.width = c.height = 512; const g = c.getContext('2d'); g.fillStyle = base; g.fillRect(0, 0, 512, 512);
    for (let i = 0; i < 420; i++) { g.globalAlpha = .05 + rnd() * .13; g.fillStyle = spots[i % spots.length]; const s = 8 + rnd() * 60; g.beginPath(); g.ellipse(rnd() * 512, rnd() * 512, streaks ? 2 + rnd() * 7 : s, streaks ? 60 + rnd() * 190 : s * (.5 + rnd()), streaks ? 0 : rnd() * 3, 0, 7); g.fill(); }
    if (!streaks) for (let i = 0; i < 46; i++) { g.globalAlpha = .1 + rnd() * .25; g.strokeStyle = spots[i % spots.length]; g.lineWidth = 1 + rnd() * 2; g.beginPath(); const x = rnd() * 512, y = rnd() * 512; g.moveTo(x, y); g.lineTo(x + rnd() * 90 - 45, y + rnd() * 90 - 45); g.stroke(); }
    const t = new T.CanvasTexture(c); t.wrapS = t.wrapT = T.RepeatWrapping; t.repeat.set(rx, ry); t.colorSpace = T.SRGBColorSpace; return t;
  };
  const mat = (map, rough, metal, bump = 2, more = {}) => new T.MeshPhysicalMaterial({ map, bumpMap: map, bumpScale: bump, roughness: rough, metalness: metal, ...more });
  const wood = mat(paint('#8a5227', ['#5b3115', '#b97a40', '#3d2110', '#a4652f'], true), .72, 0, 5), dark = mat(paint('#5a3a22', ['#3a2414', '#7c5533'], true), .8, 0, 5);
  const steel = mat(paint('#aab2bd', ['#6d7681', '#e3e9ef', '#87909c', '#c9d1d9']), .34, .85, 1.5), gold = mat(paint('#e2a93a', ['#a86f1b', '#ffdf86', '#c88a26']), .3, .95, 1.2), cloth = mat(paint('#a01d18', ['#7c1515', '#d8493a', '#961d1a']), .82, 0, 2, { side: T.DoubleSide, sheen: .6, sheenColor: new T.Color('#ff8a70') });
  const add = (g, geo, m, x = 0, y = 0, z = 0, rx = 0, ry = 0, rz = 0) => { const o = new T.Mesh(geo, m); o.position.set(x, y, z); o.rotation.set(rx, ry, rz); g.add(o); return o; };
  const lathe = pts => new T.LatheGeometry(pts.map(p => new T.Vector2(...p)), 64);
  const paw = (g, x, y, z, k) => [[0, -.1, .17, .13], [-.2, .08, .06, .085], [-.075, .19, .065, .095], [.075, .19, .065, .095], [.2, .08, .06, .085]].forEach(([a, b, w, h]) => { const o = add(g, new T.SphereGeometry(1, 32, 24), gold, x + a * k, y + b * k, z); o.scale.set(w * k, h * k, .035); });
  const make = {
    // Рукоять внизу, голова вверху: код вращает молот вокруг конца рукояти.
    hammer(g) {
      add(g, new T.CylinderGeometry(.095, .115, 1.95, 32), wood, 0, -.35); [-1.0, -.86, -.72].forEach(y => add(g, new T.TorusGeometry(.115, .028, 12, 40), dark, 0, y, 0, Math.PI / 2)); add(g, new T.SphereGeometry(.15, 32, 24), gold, 0, -1.33).scale.y = .7;
      add(g, new RoundedBoxGeometry(1.12, .66, .66, 5, .06), steel, 0, .72); [-1, 1].forEach(s => { add(g, new RoundedBoxGeometry(.24, .82, .82, 5, .09), steel, s * .62, .72); add(g, new RoundedBoxGeometry(.07, .74, .74, 4, .03), gold, s * .455, .72); });
      add(g, new RoundedBoxGeometry(.34, .72, .72, 4, .05), gold, 0, .72); paw(g, 0, .7, .37, .62); add(g, new T.CylinderGeometry(.15, .13, .16, 32), gold, 0, .33); g.rotation.set(.16, -.42, 0);
    },
    torch(g) {
      add(g, new T.CylinderGeometry(.15, .09, 1.75, 28), wood, 0, -.5); add(g, lathe([[.13, 0], [.2, .06], [.25, .26], [.31, .44], [.27, .47], [.2, .4], [0, .36]]), gold, 0, .2); [.02, -.12, -1.0].forEach((y, i) => add(g, new T.TorusGeometry(i < 2 ? .16 : .115, .035, 12, 40), i < 2 ? dark : gold, 0, y, 0, Math.PI / 2));
      for (let i = 0; i < 9; i++) add(g, new T.SphereGeometry(.13, 16, 12), new T.MeshStandardMaterial({ color: '#2a1408', emissive: '#ff5a10', emissiveIntensity: .5 + rnd() * 1.6, roughness: .9 }), (rnd() - .5) * .34, .6 + rnd() * .1, (rnd() - .5) * .34); g.rotation.set(.2, 0, 0);
    },
    banner(g) {
      add(g, new T.CylinderGeometry(.05, .055, 2.7, 24), wood, 0, -.08, -.06); add(g, new T.ConeGeometry(.1, .3, 4), gold, 0, 1.36, -.06, 0, .6); add(g, new T.CylinderGeometry(.045, .045, 1.62, 24), gold, 0, 1.02, -.02, 0, 0, Math.PI / 2); [-1, 1].forEach(s => add(g, new T.SphereGeometry(.085, 24, 16), gold, s * .83, 1.02, -.02));
      const f = new T.PlaneGeometry(1.42, 1.5, 60, 60), p = f.attributes.position; for (let i = 0; i < p.count; i++) { const x = p.getX(i), v = (p.getY(i) + .75) / 1.5; p.setY(i, p.getY(i) + (1 - v) * .34 * (Math.abs(((x + .71) / 1.42 * 3) % 1 - .5) * 2 - .5) * (v < .5 ? 1 - v * 2 : 0)); p.setZ(i, .06 * Math.sin(x * 9 + (1 - v) * 2.4) * (1.15 - v)); } f.computeVertexNormals(); add(g, f, cloth, 0, .24, .05);
      [-1, 1].forEach(s => add(g, new T.BoxGeometry(.05, 1.12, .02), gold, s * .62, .4, .12)); paw(g, 0, .38, .14, 1.35); g.rotation.set(.05, -.28, 0);
    },
    elixir(g) {
      const glass = new T.MeshPhysicalMaterial({ color: '#dff4ff', roughness: .04, metalness: 0, transparent: true, opacity: .32, side: T.DoubleSide, clearcoat: 1, envMapIntensity: 2 }), brew = new T.MeshPhysicalMaterial({ color: '#1668e8', emissive: '#0b4bd0', emissiveIntensity: .9, roughness: .12, clearcoat: 1 });
      const r = .84, c = -.42, arc = (k, from, to) => Array.from({ length: 30 }, (_, i) => { const a = from + (to - from) * i / 29; return [Math.sin(a) * r * k, c - Math.cos(a) * r * k]; });
      add(g, lathe([...arc(.93, 0, 1.75), [0, c + .15]]), brew); for (let i = 0; i < 16; i++) { const a = rnd() * 6.3, q = .3 + rnd() * .4; add(g, new T.SphereGeometry(.022 + rnd() * .035, 16, 12), new T.MeshStandardMaterial({ color: '#d8f3ff', emissive: '#8fd8ff', emissiveIntensity: 1.4 }), Math.cos(a) * q, c - .4 + rnd() * .5, .72 - q * .25); }
      const shell = add(g, lathe([...arc(1, 0, 2.82), [.27, .62], [.27, .82], [.34, .86], [.34, .93], [.26, .94]]), glass); shell.renderOrder = 2; add(g, new T.TorusGeometry(.29, .055, 16, 48), gold, 0, .55, 0, Math.PI / 2); add(g, new T.CylinderGeometry(.25, .22, .42, 28), mat(paint('#c08a52', ['#8a5a2c', '#e0b27c']), .9, 0, 5), 0, 1.06); g.rotation.set(.22, 0, 0);
    },
    staff(g) {
      const V = (x, y, z) => new T.Vector3(x, y, z), pts = [V(.05, -1.4, 0), V(-.05, -.8, .05), V(.07, -.2, -.04), V(-.06, .3, .02)]; for (let i = 0; i <= 14; i++) { const a = Math.PI * 1.05 - i / 14 * Math.PI * 2.1, q = .5 - i / 14 * .27; pts.push(V(.36 + Math.cos(a) * q, .74 + Math.sin(a) * q, .02)); }
      const curve = new T.CatmullRomCurve3(pts), geo = new T.TubeGeometry(curve, 260, .105, 24), p = geo.attributes.position, n = geo.attributes.normal; for (let i = 0; i < p.count; i++) { const ring = Math.floor(i / 25) / 260, k = (.35 * (1 - ring) - .32 * ring) * .1 + .013 * Math.sin(ring * 90 + (i % 25) * .75); p.setXYZ(i, p.getX(i) + n.getX(i) * k, p.getY(i) + n.getY(i) * k, p.getZ(i) + n.getZ(i) * k); } geo.computeVertexNormals(); add(g, geo, wood);
      [-.62, -.46].forEach(y => add(g, new T.TorusGeometry(.14, .03, 12, 40), gold, -.02, y, 0, Math.PI / 2)); add(g, new T.IcosahedronGeometry(.17, 1), new T.MeshPhysicalMaterial({ color: '#8fe6ff', emissive: '#38b8ff', emissiveIntensity: 1.1, roughness: .1, clearcoat: 1, flatShading: true }), .36, .74, .06); g.rotation.set(0, -.2, 0);
    },
    // Наконечник вверху: код поворачивает стрелу по полёту. Оперение зелёное, как руна Джефа.
    arrow(g) {
      add(g, new T.CylinderGeometry(.055, .055, 2.1, 24), wood, 0, -.1); const head = add(g, new T.ConeGeometry(.24, .62, 4), steel, 0, 1.18, 0, 0, Math.PI / 4); head.scale.z = .45;
      [.86, -.42, -1.12].forEach(y => add(g, new T.TorusGeometry(.066, .03, 12, 32), gold, 0, y, 0, Math.PI / 2));
      const vane = new T.Shape([[0, .3], [.2, .16], [.3, -.1], [.3, -.42], [.16, -.3], [0, -.34]].map(p => new T.Vector2(...p))), feather = mat(paint('#4f9a46', ['#2f6b2b', '#8fd070', '#3f8536'], true), .8, 0, 3);
      for (let i = 0; i < 3; i++) add(g, new T.ExtrudeGeometry(vane, { depth: .025, bevelEnabled: false }), feather, 0, -.78, 0, 0, .35 + i * Math.PI * 2 / 3);
      g.rotation.set(.1, -.3, 0);
    },
  };
  window.shoot = name => {
    const s = new T.Scene(); s.environment = env; s.environmentIntensity = .75; const g = new T.Group(); make[name](g); s.add(g);
    const key = new T.DirectionalLight('#fff0d4', 3.2); key.position.set(-3, 4, 5); const rim = new T.DirectionalLight('#7fb4ff', 2.6); rim.position.set(4, 1, -3); s.add(key, rim);
    const cam = new T.OrthographicCamera(-1.55, 1.55, 1.55, -1.55, .1, 20); cam.position.z = 8; gl.render(s, cam); return gl.domElement.toDataURL('image/png');
  };
}

(async () => {
  const files = http.createServer((q, r) => { if (q.url === '/') { r.setHeader('content-type', 'text/html'); return r.end('<body>'); } r.setHeader('content-type', 'text/javascript'); fs.createReadStream(path.join(THREE_DIR, q.url.replace('/three/', ''))).on('error', () => r.end()).pipe(r); }).listen(8399);
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] }), p = await b.newPage(); p.on('pageerror', e => console.log(String(e)));
  await p.route('**/*.js', async r => { const x = await r.fetch(), t = (await x.text()).replace(/from 'three'/g, "from '/three/build/three.module.js'"); r.fulfill({ response: x, body: t }); });
  await p.goto('http://localhost:8399/'); await p.evaluate(scene);
  for (const name of ['hammer', 'torch', 'banner', 'elixir', 'staff', 'arrow']) {
    // Тёмный контур в тон рунам и героям, затем вдвое меньше: края получаются мягкими.
    const url = await p.evaluate(async n => { const im = new Image(); im.src = window.shoot(n); await im.decode(); const c = document.createElement('canvas'); c.width = c.height = 1024; const g = c.getContext('2d'); for (let i = 0; i < 24; i++) g.drawImage(im, Math.cos(i / 24 * 6.283) * 9, Math.sin(i / 24 * 6.283) * 9); g.globalCompositeOperation = 'source-in'; g.fillStyle = '#23140c'; g.fillRect(0, 0, 1024, 1024); g.globalCompositeOperation = 'source-over'; g.drawImage(im, 0, 0); const o = document.createElement('canvas'); o.width = o.height = 512; const q = o.getContext('2d'); q.imageSmoothingQuality = 'high'; q.drawImage(c, 0, 0, 512, 512); return o.toDataURL('image/png'); }, name);
    fs.writeFileSync(path.join(OUT, `prop_${name}.png`), Buffer.from(url.split(',')[1], 'base64'));
  }
  await b.close(); files.close();
})();
