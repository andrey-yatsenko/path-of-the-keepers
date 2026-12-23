using System.Collections.Generic;
using System.Linq;
using Keepers.Core;
using NUnit.Framework;
using UnityEngine;

namespace Keepers.Tests
{
    /// <summary>Правила глав 4–8: туман, темнота, призраки, обвалы, пепел, жара, зеркало, пары, трофеи и перенос старого прогресса.</summary>
    public class HazardTests
    {
        Meta m;
        [SetUp] public void Init() { Db.D = GameData.FromJson(Resources.Load<TextAsset>("Data/game-data").text); m = Meta.New(); }

        Battle Fight(string track, int level, int seed = 3) { m.PassUntil(track, level); return m.NewBattle(m.StartLevel(track, level), new Rng(seed)); }

        static IEnumerable<Cell> Cells(Battle b) => Enumerable.Range(0, b.H).SelectMany(y => Enumerable.Range(0, b.W).Select(x => new Cell(x, y))).Where(c => b.Inside(c.x, c.y));
        static int Veiled(Battle b) => Cells(b).Count(b.Veiled);

        static bool Step(Battle b)
        {
            if (b.status != "play" || !(Bot.BestMove(b) is (Cell, Cell) move)) return false;
            return b.Swap(move.Item1, move.Item2).ok;
        }

        [Test]
        public void RoadHas108LevelsAndBossesAreLast()
        {
            Assert.AreEqual(108, Db.D.Chapters.Sum(c => Meta.Count(c.id)));
            foreach (var c in Db.D.Chapters)
            {
                var levels = Db.D.Track(c.id); Assert.IsTrue(levels.Last().boss, c.id); Assert.AreEqual(1, levels.Count(l => l.boss), c.id);
                Assert.LessOrEqual(c.bossStars, (levels.Count - 1) * 3); Assert.Greater(c.bossStars, 0);
                Assert.AreEqual(1, Db.D.BossTrophies.Count(t => t.track == c.id), c.id);
            }
        }

        [Test]
        public void FogHidesRunesAndNeverComesBack()
        {
            var b = Fight("chapter4", 0); int fog = Veiled(b); Assert.AreEqual(b.L.fog, fog);
            var hidden = Cells(b).First(b.Veiled); var near = Cells(b).First(c => System.Math.Abs(c.x - hidden.x) + System.Math.Abs(c.y - hidden.y) == 1);
            Assert.IsFalse(b.Swap(hidden, near).ok);
            while (Step(b)) { Assert.LessOrEqual(Veiled(b), fog); fog = Veiled(b); }
            Assert.Less(fog, b.L.fog);
        }

        [Test]
        public void DarknessComesBackAndAnyHeroLightsTheCave()
        {
            var b = Fight("chapter5", 0); Assert.Greater(Veiled(b), 0);
            b.charge[Hero.Jessica] = b.Need(Hero.Jessica); b.UseHero(Hero.Jessica); Assert.AreEqual(0, Veiled(b));
            for (int i = 0; i <= b.L.relight; i++) Step(b);
            Assert.Greater(Veiled(b), 0);
        }

        [Test]
        public void GhostsAreCaughtOneByOne()
        {
            int wins = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                var b = Fight("chapter4", 5, seed);
                do Assert.LessOrEqual(Cells(b).Count(c => b.board[c.y, c.x].ghost), b.L.ghostsAt); while (Step(b));
                Assert.AreEqual(b.status == "win", b.ghostsGot >= b.L.ghosts); if (b.status == "win") wins++;
            }
            Assert.Greater(wins, 0);
        }

        [Test]
        public void SpecialHoldsTheVault()
        {
            var b = Fight("chapter5", 2); while (b.cave == null && Step(b)) { }
            Assert.IsNotNull(b.cave); int hp = b.party; var column = b.cave;
            var at = column.First(c => b.board[c.y, c.x].bone == 0); b.board[at.y, at.x].sp = Sp.Bomb; b.UseBooster("hammer", at);
            Assert.IsNull(b.cave); Assert.AreEqual(1, b.propped); Assert.GreaterOrEqual(b.party, hp);
        }

        [Test]
        public void CaveInHurtsAndLeavesRubble()
        {
            int falls = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                var b = Fight("chapter5", 2, seed);
                while (Step(b)) if (b.burn >= b.L.caveDmg) { falls++; Assert.Greater(Cells(b).Count(c => b.board[c.y, c.x].bone > 0), 0); }
            }
            Assert.Greater(falls, 0);
        }

        [Test]
        public void HeatBurnsOnlyWithoutWater()
        {
            var b = Fight("chapter7", 0); int burnt = 0, cool = 0;
            while (Step(b)) if (b.burn > 0) { burnt++; Assert.AreEqual(b.L.heat, b.burn); } else cool++;
            Assert.Greater(burnt, 0); Assert.Greater(cool, 0);
        }

        [Test]
        public void AshTurnsForgottenRunesIntoCinders()
        {
            bool faded = false, cinder = false;
            for (int seed = 1; seed <= 10; seed++)
            {
                var b = Fight("chapter7", 2, seed);
                do { faded |= Cells(b).Any(c => b.board[c.y, c.x].fade > 0); cinder |= Cells(b).Any(c => b.board[c.y, c.x].bone > 0); } while (Step(b));
            }
            Assert.IsTrue(faded); Assert.IsTrue(cinder);
        }

        [Test]
        public void MirrorRepeatsTheLastHeroOnce()
        {
            var b = Fight("chapter8", 0); b.party = b.maxP; b.charge[Hero.Nick] = b.Need(Hero.Nick); b.UseHero(Hero.Nick);
            while (b.armorT == 0 && Step(b)) { }
            Assert.Greater(b.armorT, 0);
        }

        [Test]
        public void PairWorksOnlyInOneTurnAndAfterChapterFive()
        {
            var early = Fight("chapter5", 3); Assert.IsFalse(Db.D.Pairs.Any(early.PairOpen));
            var b = Fight("chapter6", 1);
            foreach (int hero in new[] { Hero.Jeff, Hero.Sem }) b.charge[hero] = b.Need(hero);
            Assert.IsNull(b.PairWith(Hero.Sem)); Assert.IsNull(b.UseHero(Hero.Jeff).pair);
            Assert.AreEqual("burning", b.PairWith(Hero.Sem)?.id); Assert.AreEqual("burning", b.UseHero(Hero.Sem).pair?.id);
            Step(b); Assert.IsNull(b.PairWith(Hero.Jeff), "новый ход — новая пара");
        }

        [Test]
        public void CharlesIsFoundAtTheDeepBoss()
        {
            m.PassUntil("chapter5", 13); Assert.IsFalse(m.HasHero(Hero.Charles));
            var run = m.StartLevel("chapter5", 13); var b = m.NewBattle(run, new Rng(1)); Assert.AreEqual("dachshund", b.Guest(Hero.Charles)?.id);
            b.status = "win"; var w = m.Win(run, b, 1); Assert.AreEqual(Hero.Charles, w.found); Assert.AreEqual("pick", w.trophy.id);
            var next = m.NewBattle(m.StartLevel("chapter6", 0), new Rng(1)); Assert.IsNull(next.Guest(Hero.Charles)); Assert.IsTrue(next.InParty(Hero.Charles));
        }

        [Test]
        public void WebHoldsItsRune()
        {
            var b = Fight("chapter3", 0); var held = Cells(b).Where(c => b.Caught(c.x, c.y)).ToDictionary(c => c, c => b.board[c.y, c.x].id);
            Assert.IsNotEmpty(held);
            foreach (var c in held.Keys) foreach (var d in Battle.Dirs) if (b.Inside(c.Step(d).x, c.Step(d).y)) Assert.IsNotNull(b.CanSwap(c, c.Step(d)));
            while (Step(b))
                foreach (var (c, id) in held.Select(h => (h.Key, h.Value)))
                    if (b.Caught(c.x, c.y) && b.shuffles == 0) Assert.AreEqual(id, b.board[c.y, c.x].id, "руна в паутине не падает");
        }

        [Test]
        public void EachObstacleHasItsOwnHero()
        {
            int Fog(Battle b) => Cells(b).Count(b.Veiled);
            for (int seed = 1; seed <= 20; seed++)
            {
                var b = Fight("chapter4", 0, seed); int fog = Fog(b); Assert.Greater(fog, 0);
                b.charge[Hero.Jeff] = b.Need(Hero.Jeff); var first = b.UseHero(Hero.Jeff).steps[0];
                Assert.IsFalse(first.cracked.Any(c => c.kind == Kind.Veil), "Джеф не стреляет в туман");
                b = Fight("chapter4", 0, seed); b.charge[Hero.Charles] = b.Need(Hero.Charles); b.UseHero(Hero.Charles);
                Assert.AreEqual(0, Fog(b), "Старый Пёс снимает весь туман");
                b = Fight("chapter1", 6, seed); int shade = b.ShadowCount(); Assert.Greater(shade, 0);
                b.charge[Hero.Jeff] = b.Need(Hero.Jeff); Assert.IsEmpty(b.UseHero(Hero.Jeff).steps[0].burned, "Тень выжигает только Джессика");
            }
        }

        [Test]
        public void OneTrophyIsWorn()
        {
            Assert.IsNull(m.Worn); m.PassUntil("chapter6", 0); Assert.AreEqual("fang", m.Worn.id);
            int moves = m.NewBattle(m.StartLevel("chapter6", 1), new Rng(1)).moves;
            m.Wear(Db.D.BossTrophies.Find(t => t.id == "pick")); Assert.AreEqual(moves + 1, m.NewBattle(m.StartLevel("chapter6", 1), new Rng(1)).moves);
            m.Wear(Db.D.BossTrophies.Find(t => t.id == "star")); Assert.AreEqual("pick", m.Worn.id, "чужой трофей не надеть"); Assert.AreEqual("pick", Meta.Load(m.Save()).Worn.id);
        }

        [Test]
        public void OldProgressMovesToLongerChapters()
        {
            m.v = 32; m.passed["chapter1"] = 12; m.passed["chapter2"] = 12; m.stars["chapter2"] = Enumerable.Repeat(3, 12).ToList();
            m.passed["chapter3"] = 4; m.stars["chapter3"] = new List<int> { 1, 2, 3, 2 };
            var x = Meta.Load(m.Save());
            Assert.IsTrue(x.Done("chapter2")); Assert.AreEqual(0, x.StarsAt("chapter2", 4)); Assert.AreEqual(3, x.StarsAt("chapter2", 13)); Assert.AreEqual(36, x.Stars("chapter2"));
            Assert.AreEqual(5, x.Passed("chapter3")); CollectionAssert.AreEqual(new[] { 1, 2, 3, 0, 2 }, x.stars["chapter3"]);
        }
    }
}
