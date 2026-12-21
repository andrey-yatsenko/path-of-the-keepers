// Пошаговый след одного боя: node trace.js track level seed novice help sk
const path = require('path');
const proto = path.resolve(__dirname, '../../../prototype');
global.DATA = require(path.join(proto, 'data.js'));
const Core = require(path.join(proto, 'core.js'));
const [track, level, seed, novice, help, sk] = process.argv.slice(2);
const run = Core.newRun({}); run.track = track === 'levels' ? undefined : track; run.level = +level;
const b = new Core.Battle({cfg: {}, run, up: {sk: (sk || '00000').split('').map(Number)}, rand: Core.Rng(+seed)});
const bd = () => b.board.map(r => r.map(t => t ? t.c + (t.sp ? t.sp[0] : '') + (t.ice ? 'i' : '') : '_').join(',')).join('/') + ' sh' + b.shadowCount();
const P = Core.Battle.prototype;
for (const f of ['swap', 'useHero', 'useRelic']) { const o = P[f]; P[f] = function (...a) { const r = o.apply(this, a); console.log(f, JSON.stringify(a), this.foeHp, this.moves, this.party, this.timer, bd()); return r; }; }
console.log('init', bd());
if (help === '1') b.giveHelp();
Core.Bot.playBattle(b, {novice: novice === '1'});
