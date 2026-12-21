// Эталоны паритета: прогоняет бои прототипа (prototype/core.js) с фиксированными сидами
// и сохраняет итог каждого боя. CoreSim повторяет те же бои на C# и сверяет числа.
// Запуск: node make-goldens.js > goldens.json
const path = require('path');
const proto = path.resolve(__dirname, '../../../prototype');
global.DATA = require(path.join(proto, 'data.js'));
const Core = require(path.join(proto, 'core.js'));
const N = +(process.argv[2] || 6);
const variants = [
  {name: 'greedy', novice: false, help: false, sk: [0, 0, 0, 0, 0]},
  {name: 'novice', novice: true, help: false, sk: [0, 0, 0, 0, 0]},
  {name: 'help', novice: true, help: true, sk: [0, 0, 0, 0, 0]},
  {name: 'skills', novice: false, help: false, sk: [3, 2, 3, 3, 3]},
];
const out = [];
for (const track of Object.keys(DATA).filter(k => k === 'levels' || /^chapter\d+$/.test(k)))
  DATA[track].forEach((L, level) => {
    for (const v of variants) for (let k = 0; k < N; k++) {
      const seed = 1000 + level * 100 + k;
      const run = Core.newRun({}); run.track = track === 'levels' ? undefined : track; run.level = level;
      const b = new Core.Battle({cfg: {}, run, up: {sk: v.sk}, rand: Core.Rng(seed)});
      const board0 = b.board.map(r => r.map(t => t ? t.c : -9).join('')).join('/');
      if (v.help) b.giveHelp();
      Core.Bot.playBattle(b, {novice: v.novice});
      out.push({track, level, v: v.name, seed, novice: v.novice, help: v.help, sk: v.sk, board0,
        status: b.status, foeHp: b.foeHp, moves: b.moves, party: b.party, fliesGot: b.fliesGot, relic: b.relic, whisper: run.whisper,
        shadow: b.shadowCount(), board: b.board.map(r => r.map(t => t ? t.c + (t.sp ? t.sp[0] : '') : '_').join(',')).join('/')});
    }
  });
process.stdout.write(JSON.stringify(out));
