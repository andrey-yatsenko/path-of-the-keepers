using System.Collections.Generic;
using System.Linq;

namespace Keepers.Core
{
    /// <summary>
    /// Все таблицы баланса из Resources/Data/game-data.json.
    /// </summary>
    public sealed class GameData
    {
        public Rules Rules;
        public List<HeroDef> Heroes;
        public List<BoosterDef> Boosters;
        public Dictionary<string, int> StartBoosters;
        public List<BoonDef> Boons;
        public List<ChapterDef> Chapters;
        public Economy Economy;
        public List<AchievementDef> Achievements;
        public List<UpgradeDef> Upgrades;
        public int[] UpgradeCost, SkillCost;
        public List<List<SkillDef>> HeroSkills;
        public Dictionary<string, List<Level>> Tracks = new Dictionary<string, List<Level>>();
        public List<JoinDef> Joins; public List<GuestDef> Guests;
        public List<PairDef> Pairs; public List<BossTrophyDef> BossTrophies;
        public JObject Raw;

        public static GameData FromJson(string json)
        {
            var o = JObject.Parse(json);
            Loc.Localize(o);
            var d = new GameData
            {
                Raw = o,
                Rules = o["rules"].ToObject<Rules>(),
                Heroes = o["heroes"].ToObject<List<HeroDef>>(),
                Boosters = o["boosters"].ToObject<List<BoosterDef>>(),
                Joins = o["joins"].ToObject<List<JoinDef>>(),
                Guests = o["guests"].ToObject<List<GuestDef>>(),
                Pairs = o["pairs"].ToObject<List<PairDef>>(),
                BossTrophies = o["bossTrophies"].ToObject<List<BossTrophyDef>>(),
                StartBoosters = o["startBoosters"].ToObject<Dictionary<string, int>>(),
                Boons = o["boons"].ToObject<List<BoonDef>>(),
                Chapters = o["chapters"]?.ToObject<List<ChapterDef>>() ?? new List<ChapterDef>(),
                Economy = o["economy"].ToObject<Economy>(),
                Achievements = o["achievements"].ToObject<List<AchievementDef>>(),
                Upgrades = o["upgrades"].ToObject<List<UpgradeDef>>(),
                UpgradeCost = o["upgradeCost"].ToObject<int[]>(),
                SkillCost = o["skillCost"].ToObject<int[]>(),
                HeroSkills = o["heroSkills"].ToObject<List<List<SkillDef>>>(),
            };
            foreach (var p in o.Properties())
                if (p.Name == "levels" || IsChapter(p.Name))
                    d.Tracks[p.Name] = p.Value.ToObject<List<Level>>();
            return d;
        }

        static bool IsChapter(string k) => k.StartsWith("chapter") && int.TryParse(k.Substring(7), out _);

        /// <summary>Имя по картинке портрета: герой, попутчик или враг этой главы.</summary>
        public string NameOf(string art, string track) =>
            Heroes.Find(h => h.art == art)?.name ?? Guests.Find(g => g.art == art)?.name ?? Track(track).Find(l => l.art == art)?.name;

        public List<Level> Track(string track) => Tracks[string.IsNullOrEmpty(track) ? "levels" : track];
    }

    public sealed class Rules
    {
        public int livesMax, lifeRefillMin, partyHp;
        public double cascadeBonus, relicPerCascade, relicPerSpecialMade, relicPerSpecialFired;
        public double relicPerStar;                    // пока в отряде нет героя Звезды, её руны заряжают Реликвию
        public double weakMul, resistMul;
        public int weakHeroHit;
        public double noviceRandom;
        public SpElem spElem;
        public double finalePerMove; public int finaleMax, finaleShots;
        public double nearWinPct; public int nearWinMoves;
        public int helpAfter; public double helpCharge;
        public int nickCounter, semSpecials, campHeal, minStartHp, helpHp, avgFinale, relicPerFight;
        public int[] woundOrder;                       // кто выбывает от ран, по порядку
        public double bigDmg, vulnMul, bigAt, rageAt;  // большой удар босса
        public int vulnBreak, vulnHit;
        public double shadowBite;                      // урон отряду за ход с каждой клетки Тени
        public int relicDamage, runConsolationEmbers, logMax;
        public double[] starMoves;
    }

    public sealed class SpElem { public int leafCharge; public double fireMul; public int waterHeal, starTimer; }

    public sealed class HeroDef { public string id, art, name, role, desc, @short, icon; public int color, need; }
    /// <summary>Бустер открывается вместе с героем hero или после главы after; без них он есть сразу.</summary>
    /// <summary>aim — бустер наводят на клетку: радиус квадрата, который он задевает. null — срабатывает сразу.</summary>
    /// <summary>track и level — с какого уровня главы бустер открыт; без track — всегда. aim — радиус, если бустеру нужен прицел.</summary>
    public sealed class BoosterDef { public string id, name, desc, track; public int level; public int? aim; }
    /// <summary>heroes — чьи умения нужны Дару: без них его не предлагаем.</summary>
    public sealed class BoonDef { public string id, name, desc; public int[] heroes = new int[0]; }
    /// <summary>Картинки главы: карта Bg/map_id и фон боя Bg/id_art. trail — середина тропы на карте от начала главы: доли картинки, x слева, y снизу.</summary>
    /// <summary>goal — зачем отряд идёт через главу. intro и outro — кадры истории до первого боя и после босса. outroDark — концовка для тех, кто победил с Угольком.</summary>
    public sealed class ChapterDef
    {
        public string id, title, goal, music; public float[][] trail; public int bossStars, allStarsEmbers;
        public List<StoryFrame> intro, outro, outroDark;
    }

    /// <summary>Кадр истории: картинка Story/art, на ней не больше одной фразы. Точки и размеры — доли картинки, x слева, y снизу.</summary>
    public sealed class StoryFrame
    {
        public string art, text, voice;             // voice — чей голос звучит, когда кадр появился
        public string note; public float[] noteAt;  // записка на стене: x, y, ширина, наклон в градусах
        public float[] from, to;                    // путь камеры: x, y, увеличение
        public float[][] moves = new float[0][];    // что шевелится: x, y, радиусы по x и y, сдвиг по x и y, скорость
        public float[][] fires = new float[0][];    // огонь: x, y, радиус света
        public float[] mist;                        // туман: y середины, половина высоты, густота
    }

    /// <summary>Парный приём: умения heroes подряд в один ход. Открыт после главы after. n — его сила.</summary>
    public sealed class PairDef { public string id, name, desc, after; public int[] heroes; public int n; }

    /// <summary>Трофей с босса главы track. Носить можно один, n — сила его эффекта.</summary>
    public sealed class BossTrophyDef { public string id, track, name, desc; public int n; }

    public sealed class SkillDef { public string name, desc; }
    public sealed class UpgradeDef { public string id, name, desc; public int max; }
    public sealed class AchievementDef { public string id, name, desc, stat; public int need, gems; public Reward reward; }
    public sealed class Reward { public string kind, id, text; public int n; }
    public sealed class Economy { public int startGems; public Price price; public List<Pack> packs; public List<Exchange> exchange; }
    public sealed class Price { public int lives, life, moves, breath, boosterCu; }
    public sealed class Pack { public int gems; public string usd, tag; }
    public sealed class Exchange { public int gems, embers; }

    /// <summary>Большой удар босса: что остаётся на отмеченной линии (ice, web, bone).</summary>
    public sealed class BigStrike { public string kind; }

    /// <summary>Уровень (бой). Поля, которых нет в JSON, берут значения отсюда.</summary>
    public sealed class Level
    {
        public string name, art, goal, eye, body;
        public int target, hp, moves, every, dmg, shadow, embers;
        public int gift;               // медь за первую победу сверх обычной: на неё игрок открывает первый навык
        public bool spread = true, heroes = true, relic = true, boosters = true, boss;
        public int? weak, resist;
        public int ice, iceLayers = 1, freeze, relicStart;
        public List<string> specials, preset;
        public int pots, potHp = 3, potHeal = 6, mines, mineT = 5, mineDmg = 12, mineOnStrike;
        public int bonesStart, bones, webs, webOnStrike, hearts, heartHp = 3, rootsStart, rootEvery;
        public int rocks, rocksAt = 2, armor;   // камни, которые надо сбросить вниз: всего и сколько лежит на доске сразу
        public List<string> map;       // форма доски и помехи, расставленные руками ('#' — дыра)
        public int shadowOnStrike;
        public int fog, fogOnStrike;   // туман: сколько клеток закрыто сразу и сколько закрывает удар врага
        public int relight;            // темнота: через сколько ходов освещённая клетка снова гаснет. 0 — это туман, он не возвращается
        public int ghosts, ghostsAt = 1; public bool ghostFog;   // призраки: всего, сколько на доске сразу, оставляют ли туман
        public int caveEvery, caveDmg = 10;   // обвал: раз во сколько ходов и урон отряду
        public int fadeEvery, fadeT = 4;      // пепел: раз во сколько ходов гаснет руна и сколько ходов её можно спасти
        public int heat;               // жара: урон за ход, в котором не собрали Воду
        public int collect, collectN;  // цвет рун и сколько их собрать
        public string junk = Kind.Bone;   // чем выглядят обломки на этом уровне: bone, rubble, cinder
        public bool mirror;            // босс-зеркало повторяет последнее умение героя
        public BigStrike big;
        public JObject teach;
        public JObject phase2;
        // Поля фазы босса (приходят из phase2).
        public double at; public string msg; public int? join; // join — герой, который приходит посреди боя

        public Level Clone() => (Level)MemberwiseClone();

        /// <summary>Поворот босса: копия уровня с полями из phase2.</summary>
        public Level WithPhase(JObject p)
        {
            var c = Clone();
            Json.Populate(p, c);
            c.phase2 = null;
            return c;
        }
    }
}
