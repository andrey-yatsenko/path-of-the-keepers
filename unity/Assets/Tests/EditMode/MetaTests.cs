using System.Linq;
using Keepers.Core;
using NUnit.Framework;
using UnityEngine;

namespace Keepers.Tests
{
    /// <summary>Прогресс между боями: жизни, звёзды, босс, деньги, достижения, сохранение.</summary>
    public class MetaTests
    {
        long now; Meta m;
        [SetUp] public void Init() { Db.D = GameData.FromJson(Resources.Load<TextAsset>("Data/game-data").text); now = 1_000_000; m = Meta.New(); m.Now = () => now; }

        Battle Won(Run r, int moves) { var b = m.NewBattle(r, new Rng(5)); b.status = "win"; b.moves = moves; return b; }
        Meta.WinInfo Pass(string t, int i, int moves = 99) { var r = m.StartLevel(t, i); return m.Win(r, Won(r, moves), 30); }

        [Test]
        public void LivesComeBackWithTime()
        {
            m.LoseLife(); m.LoseLife(); Assert.AreEqual(3, m.lives);
            now += 29 * 60000; Assert.IsFalse(m.Refill()); Assert.AreEqual("1:00", m.NextLife());
            now += 60000; Assert.IsTrue(m.Refill()); Assert.AreEqual(4, m.lives);
            now += 1000L * 60 * 60 * 24; m.Refill(); Assert.AreEqual(5, m.lives); Assert.AreEqual(0, m.lifeTs);
            for (int i = 0; i < 9; i++) m.LoseLife(); Assert.AreEqual(0, m.lives);
            now -= 5_000_000; m.Refill(); Assert.AreEqual(0, m.lives); Assert.AreEqual("30:00", m.NextLife()); // часы перевели назад
        }

        [Test]
        public void ChapterOpensStepByStep()
        {
            string t = "chapter1"; int n = Meta.Count(t);
            Assert.IsFalse(m.LevelOpen(t, 1)); Assert.IsFalse(m.ChapterOpen("chapter2")); Assert.IsFalse(m.Unlocked("run"));
            for (int i = 0; i < n - 1; i++) { Assert.IsTrue(m.LevelOpen(t, i)); Pass(t, i, 0); }
            Assert.IsFalse(m.BossOpen(t), "по одной звезде босс закрыт");
            for (int i = 0; i < n - 1; i++) Pass(t, i);
            Assert.IsTrue(m.BossOpen(t)); Assert.AreEqual((t, n - 1), m.Current());
            var w = Pass(t, n - 1); Assert.IsTrue(w.last); Assert.AreEqual(Meta.Info(t).allStarsEmbers, w.bonus);
            Assert.IsTrue(m.ChapterOpen("chapter2")); Assert.AreEqual(("chapter2", 0), m.Current()); Assert.IsFalse(m.party.ContainsKey(t));
            int gems = m.gems; var ids = m.CheckAch().Select(a => a.id).ToList();
            CollectionAssert.IsSubsetOf(new[] { "first", "ch1", "stars", "pure" }, ids); Assert.IsTrue(m.Unlocked("run")); Assert.Greater(m.gems, gems); Assert.IsEmpty(m.CheckAch());
        }

        [Test]
        public void PartyHealthCarriesOnlyToNewLevel()
        {
            var r = m.StartLevel("chapter1", 0); var b = Won(r, 5); b.party = 40; var w = m.Win(r, b, 10);
            Assert.AreEqual(40 + Db.R.campHeal, w.partyHp); Assert.AreEqual(w.partyHp, m.StartLevel("chapter1", 1).partyHp);
            Assert.IsNull(m.StartLevel("chapter1", 0).partyHp);
        }

        [Test]
        public void HelpAfterTwoLossesAndUnlose()
        {
            var r = m.StartLevel("chapter1", 4);
            for (int i = 0; i < 2; i++) { var b = m.NewBattle(r, new Rng(1)); Assert.IsFalse(b.helped); b.status = "lose"; m.Lose(r, b, 5); }
            Assert.IsTrue(m.NewBattle(r, new Rng(1)).helped); m.Unlose(r); Assert.IsFalse(m.NewBattle(r, new Rng(1)).helped); Assert.AreEqual(1, m.log.Count);
        }

        [Test]
        public void MoneyAndSkills()
        {
            Assert.IsFalse(m.BuySkill(0)); m.embers = 1000; for (int i = 0; i < 3; i++) Assert.IsTrue(m.BuySkill(1)); Assert.IsFalse(m.BuySkill(1));
            Assert.AreEqual(1000 - Db.D.SkillCost.Sum(), m.embers);
            Assert.AreEqual(Db.R.partyHp + 20, m.NewBattle(m.StartLevel("chapter1", 4), new Rng(1)).maxP);
            int g = m.gems; Assert.IsFalse(m.Pay(g + 1)); Assert.AreEqual(g, m.gems);
            Assert.AreEqual(3, Meta.BoonChoices(m.StartRun(), m, new Rng(1)).Count); Assert.IsTrue(m.BuyUpgrade("lib")); Assert.AreEqual(4, Meta.BoonChoices(m.StartRun(), m, new Rng(1)).Count); Assert.IsFalse(m.BuyUpgrade("lib"));
        }

        [Test]
        public void SaveAndLoad()
        {
            Pass("chapter1", 0); m.LoseLife(); var r = m.StartLevel("chapter1", 1); m.Track(r, m.NewBattle(r, new Rng(2)), 12);
            var x = Meta.Load(m.Save());
            Assert.AreEqual(1, x.Passed("chapter1")); Assert.AreEqual(3, x.StarsAt("chapter1", 0)); Assert.AreEqual(4, x.lives); Assert.AreEqual(m.embers, x.embers);
            Assert.AreEqual("quit", x.log.Last().r); Assert.IsNull(x.pending); Assert.AreEqual(5, x.skills.Length); Assert.AreEqual(2, x.LogStats().Count);
            Assert.AreEqual(5, Meta.Load("{broken").lives); Assert.AreEqual(5, Meta.Load("").lives);
        }

        [Test]
        public void WholeRun()
        {
            var r = m.StartRun(); int n = Meta.Count(null);
            for (int i = 0; i < n; i++) { var w = m.Win(r, Won(r, 3), 9); Assert.AreEqual(i == n - 1, w.last); r.level++; }
            Assert.AreEqual(1, m.Stat("runsWon")); Assert.AreEqual(n, m.Stat("best")); Assert.AreEqual(m.embers, r.runEmbers);
        }
    }
}
