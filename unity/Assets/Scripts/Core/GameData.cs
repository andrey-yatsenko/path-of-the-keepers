using System.Collections.Generic;
using System.Linq;

namespace Keepers.Core
{
    /// <summary>
    /// Все таблицы баланса: тот же JSON, что DATA в prototype/data.js (Resources/Data/game-data.json).
    /// Поля, которых нет в уровне, остаются null — как undefined в JS.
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

        public List<Level> Track(string track) => Tracks[string.IsNullOrEmpty(track) ? "levels" : track];
    }

    public sealed class Rules
    {
        public int livesMax, lifeRefillMin, partyHp;
        public double cascadeBonus, relicPerCascade, relicPerSpecialMade, relicPerSpecialFired;
        public double weakMul, resistMul;
        public int weakHeroHit;
        public double noviceRandom;
        public SpElem spElem;
        public double finalePerMove; public int finaleMax, finaleShots;
        public double nearWinPct; public int nearWinMoves;
        public int helpAfter; public double helpCharge;
        public int nickCounter, semSpecials, campHeal, minStartHp, helpHp, avgFinale, avgStartHp, relicPerFight;
        public int[] woundOrder;                       // кто выбывает от ран, по порядку
        public double bigDmg, vulnMul, bigAt, rageAt;  // большой удар босса
        public int vulnBreak, vulnHit;
        public double shadowBite;                      // урон отряду за ход с каждой клетки Тени
        public string falconTarget;
        public int relicDamage, relicHealthCost, runConsolationEmbers, logMax;
        public double[] starMoves;
    }

    public sealed class SpElem { public int leafCharge; public double fireMul; public int waterHeal, starTimer; }

    public sealed class HeroDef { public string id, art, name, role, desc, @short, icon; public int color, need; }
    public sealed class BoosterDef { public string id, name, desc; public bool pre; }
    public sealed class BoonDef { public string id, name, desc; }
    public sealed class ChapterDef { public string id, title; public int bossStars, allStarsEmbers; }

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

    /// <summary>Уровень (бой). Числа, которых нет в JSON, — null/0, как в прототипе.</summary>
    public sealed class Level
    {
        public string name, art, goal, eye, body;
        public int target, hp, moves, every, dmg, shadow, embers;
        public bool? spread, heroes, relic, boosters, boss;
        public int? weak, resist;
        public int ice, iceLayers, freeze, relicStart;
        public List<string> specials, preset;
        public int pots, potHp, potHeal, mines, mineT, mineDmg, mineOnStrike;
        public int bonesStart, bones, webs, webOnStrike, hearts, heartHp, rootsStart, rootEvery;
        public int rocks, rocksAt, armor;   // камни, которые надо сбросить вниз: всего и сколько лежит на доске сразу
        public List<string> map;       // форма доски и помехи, расставленные руками ('#' — дыра)
        public int shadowOnStrike;
        public BigStrike big;
        public JObject teach;
        public JObject phase2;
        // Поля фазы босса (приходят из phase2).
        public double at; public string msg;

        public Level Clone() => (Level)MemberwiseClone();

        /// <summary>Поворот босса: L = {...L, ...phase2, phase2: null}.</summary>
        public Level WithPhase(JObject p)
        {
            var c = Clone();
            Json.Populate(p, c);
            c.phase2 = null;
            return c;
        }
    }
}
