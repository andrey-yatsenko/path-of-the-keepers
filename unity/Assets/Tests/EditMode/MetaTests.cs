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
            var r = m.StartLevel("chapter1", 0); var b = Won(r, 5); b.party = 60; var w = m.Win(r, b, 10);
            Assert.AreEqual(60 + Db.R.campHeal, w.partyHp); Assert.AreEqual(w.partyHp, m.StartLevel("chapter1", 1).partyHp);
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
        public void FirstSkillAfterFifthLevelIsOfferedOnce()
        {
            for (int i = 0; i < 5; i++) { Assert.IsNull(m.TakeSkillOffer()); Pass("chapter1", i, 0); }
            Assert.IsTrue(m.CanLearn); int copper = m.embers;
            Assert.AreEqual(Hero.Jeff, m.TakeSkillOffer()); Assert.IsNull(m.TakeSkillOffer());
            Assert.AreEqual(0, Pass("chapter1", 4, 0).gift, "подарок только за первую победу");
            Assert.AreEqual(copper + Db.D.Track("chapter1")[4].embers, m.embers);
            Assert.IsNull(Meta.Load(m.Save()).TakeSkillOffer(), "после перезапуска не повторяется");
            Assert.IsTrue(m.BuySkill(Hero.Jeff)); Assert.IsNull(m.TakeSkillOffer());
            m.embers = 1000; Assert.AreEqual(Hero.Sem, m.TakeSkillOffer(), "Ника ещё нет в отряде");
            m.skills = new[] { 3, 3, 3, 3, 3 }; Assert.IsNull(m.NextSkillHero()); Assert.IsFalse(m.CanLearn);
        }

        [Test]
        public void MoneyAndSkills()
        {
            Assert.IsFalse(m.BuySkill(0)); m.embers = 1000; Assert.IsFalse(m.BuySkill(1), "Ника ещё нет"); m.PassUntil("chapter2", 0); Assert.AreEqual(1, m.skills[1], "первый навык Ника — подарок");
            for (int i = 0; i < 2; i++) Assert.IsTrue(m.BuySkill(1)); Assert.IsFalse(m.BuySkill(1));
            Assert.AreEqual(1000 - Db.D.SkillCost.Skip(1).Sum(), m.embers);
            Assert.AreEqual(Db.R.partyHp + 20, m.NewBattle(m.StartLevel("chapter1", 4), new Rng(1)).maxP);
            int g = m.gems; Assert.IsFalse(m.Pay(g + 1)); Assert.AreEqual(g, m.gems);
            Assert.AreEqual(3, Meta.BoonChoices(m.StartRun(), m, new Rng(1)).Count); Assert.IsTrue(m.BuyUpgrade("lib")); Assert.AreEqual(4, Meta.BoonChoices(m.StartRun(), m, new Rng(1)).Count); Assert.IsFalse(m.BuyUpgrade("lib"));
        }

        [Test]
        public void BoostersCostCopperAndCarryOver()
        {
            int cost = Db.D.Economy.price.boosterCu, gold = m.gems; var r = m.StartLevel("chapter1", 10); int had = r.Boost("hammer");
            Assert.IsFalse(m.BuyBooster(r, "hammer")); m.embers = cost; Assert.IsTrue(m.BuyBooster(r, "hammer")); Assert.AreEqual(0, m.embers); Assert.AreEqual(gold, m.gems);
            Assert.AreEqual(had + 1, m.StartLevel("chapter2", 0).Boost("hammer")); Assert.AreEqual(had + 1, Meta.Load(m.Save()).StartLevel("chapter1", 0).Boost("hammer"));
        }

        [Test]
        public void TestModeOpensAndSkips()
        {
            Assert.IsFalse(m.test); m.test = true; Assert.IsTrue(m.LevelOpen("chapter3", 5)); Assert.IsTrue(m.BossOpen("chapter1")); Assert.AreEqual(("chapter1", 0), m.Current());
            m.PassUntil("chapter2", 3); Assert.IsTrue(m.Done("chapter1")); Assert.AreEqual(3, m.Passed("chapter2")); Assert.AreEqual(9, m.Stars("chapter2"));
            var r = m.StartLevel("chapter2", 3); m.Win(r, Won(r, 9), 1, true); Assert.IsEmpty(m.log); Assert.AreEqual(4, m.Passed("chapter2"));
        }

        [Test]
        public void WoundsFollowPartyHealth()
        {
            var b = m.NewBattle(m.StartLevel("chapter1", 10), new Rng(1)); var order = b.WoundOrder; Assert.AreEqual(new[] { Hero.Sem, Hero.Jeff }, order);
            for (int n = 0; n <= order.Count; n++)
            {
                b.party = (int)System.Math.Ceiling(b.maxP * (1 - 0.2 * n)) - (n > 0 ? 1 : 0);
                Assert.AreEqual(n, b.WoundedN()); Assert.IsFalse(b.Wounded(3), "Джессика лечит всегда");
                if (n > 0) { int i = order[n - 1]; Assert.IsTrue(b.Wounded(i)); b.party = b.WoundHeal(i); Assert.IsFalse(b.Wounded(i)); }
            }
        }

        [Test]
        public void BouldersOnlyFallAndTheLastOneWins()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                var b = new Battle(m.StartLevel("chapter2", 0), null, new Rng(seed)); int left = b.L.rocks;
                Assert.AreEqual(left, b.Count("rock"));
                while (b.status == "play")
                {
                    var mv = Bot.BestMove(b); if (mv == null) break;
                    b.Swap(mv.Value.Item1, mv.Value.Item2); int now = b.L.rocks - b.rocksGot;
                    Assert.LessOrEqual(now, left); left = now; Assert.AreEqual(left, b.Count("rock"), "камень пропадает только через нижний край");
                }
                Assert.AreEqual(b.status == "win", left == 0);
            }
        }

        [Test]
        public void BoulderMovesOnlyForAMatch()
        {
            int moved = 0, stayed = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var b = new Battle(m.StartLevel("chapter2", 0), null, new Rng(seed));
                var rocks = Enumerable.Range(0, b.W * b.H).Select(i => new Cell(i % b.W, i / b.W)).Where(b.Rock).ToList();
                foreach (var at in rocks)
                    foreach (var to in Battle.Dirs.Select(d => at.Step(d)).Where(c => b.CanSwap(at, c) == null).ToList())
                    {
                        if (b.moves != b.L.moves) break; // камень уже сдвинули, доска другая
                        bool match = Bot.ScoreSwap(b, at, to) > 0; var r = b.Swap(at, to);
                        Assert.AreEqual(match, r.ok); if (!r.ok) { Assert.AreEqual("nomatch", r.reason); Assert.IsTrue(b.Rock(at)); }
                        if (match) moved++; else stayed++;
                    }
                Assert.AreEqual("far", new Battle(m.StartLevel("chapter2", 0), null, new Rng(seed)).CanSwap(rocks[0], new Cell(rocks[0].x, rocks[0].y - 2)));
            }
            Assert.Greater(moved, 0); Assert.Greater(stayed, 0);
        }

        [Test]
        public void GoalLevelsAreWonOnlyByTheGoal()
        {
            foreach (var c in Db.D.Chapters) for (int i = 0; i < Meta.Count(c.id); i++)
                {
                    if (Db.D.Track(c.id)[i].goal == null) continue;
                    var b = new Battle(m.StartLevel(c.id, i), null, new Rng(6)); double hp = b.foeHp;
                    Bot.PlayBattle(b, true, false, r => { if (r != null) { Assert.IsEmpty(r.hits); Assert.IsTrue(r.steps.All(s => s.dmg == 0)); } });
                    Assert.AreEqual(hp, b.foeHp, "враг под щитом не теряет здоровья"); Assert.AreEqual(b.status == "win", b.GoalLeft() <= 0);
                }
        }

        [Test]
        public void BoughtMovesGiveNoStars()
        {
            var b = new Battle(m.StartLevel("chapter1", 0), null, new Rng(3)); int own = (int)System.Math.Ceiling(b.L.moves * Db.R.starMoves[0]) - 1;
            b.moves = own; Assert.AreEqual(1, Meta.StarsFor(b));
            b.status = "lose"; b.SecondWind();
            Assert.Greater(b.moves, own); Assert.AreEqual(own, b.OwnMoves); Assert.AreEqual(1, Meta.StarsFor(b), "добавленные ходы звёзд не дают");
        }

        [Test]
        public void WoundedPartyGetsNoThirdStar()
        {
            var b = new Battle(m.StartLevel("chapter1", 5), null, new Rng(3)); int need = b.WoundHeal(Db.R.woundOrder[0]);
            b.moves = b.L.moves; b.party = need; Assert.AreEqual(3, Meta.StarsFor(b));
            b.party = need - 1; Assert.AreEqual(2, Meta.StarsFor(b), "есть раненый герой");
        }

        [Test]
        public void EveryBoosterWorksAfterTheFirstMove()
        {
            foreach (var booster in Db.D.Boosters.Where(x => x.id != "breath" && x.id != "elixir"))
            {
                m.PassUntil("chapter3", 6); var run = m.StartLevel("chapter3", 6); run.boost[booster.id] = 1;
                var b = new Battle(run, null, new Rng(3)); var move = Bot.BestMove(b).Value; b.Swap(move.Item1, move.Item2);
                Assert.IsFalse(b.fresh); Assert.IsTrue(b.CanBoost(booster.id), booster.id);
                var at = Enumerable.Range(0, b.W * b.H).Select(i => new Cell(i % b.W, i / b.W)).First(c => booster.aim == null || b.AimCells(booster.id, c).Count > 0);
                Assert.IsNotNull(booster.aim != null ? b.UseBooster(booster.id, at) : b.UseBooster(booster.id));
            }
        }

        [Test]
        public void HammerBreaksHardThingsAndTorchBurnsSoftOnes()
        {
            m.PassUntil("chapter3", 0); var run = m.StartLevel("chapter3", 0); run.boost["hammer"] = run.boost["torch"] = 5;
            var b = new Battle(run, null, new Rng(3)); var at = new Cell(3, 3);
            void Clear() { b.shadow[at.y, at.x] = false; b.web[at.y, at.x] = 0; b.board[at.y, at.x].ice = 0; }

            Clear(); b.board[at.y, at.x].ice = 2; int id = b.board[at.y, at.x].id;
            CollectionAssert.DoesNotContain(b.AimCells("torch", at), at, "лёд не горит"); Assert.IsNotNull(b.UseBooster("hammer", at));
            Assert.IsFalse(b.board.Cast<Tile>().Any(t => t != null && t.id == id && t.ice > 0), "молот снимает оба слоя льда"); Assert.AreEqual(4, run.Boost("hammer"));

            Clear(); b.shadow[at.y, at.x] = true; Assert.IsNull(b.UseBooster("hammer", at)); Assert.AreEqual(4, run.Boost("hammer"), "впустую бустер не тратится");
            b.web[at.y, at.x] = 1; CollectionAssert.Contains(b.AimCells("torch", at), at);
            Assert.IsNotNull(b.UseBooster("torch", at)); Assert.IsFalse(b.shadow[at.y, at.x]); Assert.AreEqual(0, b.web[at.y, at.x]); Assert.AreEqual(4, run.Boost("torch"));
        }

        [Test]
        public void BoostersOpenOneByOne()
        {
            foreach (var booster in Db.D.Boosters.Where(x => x.track != null))
            {
                var level = Db.D.Track(booster.track)[booster.level];
                Assert.IsTrue(level.boosters && level.teach != null, booster.id + ": у первого уровня бустера есть урок");
                bool Open(string t, int i) { m = Meta.New(); m.PassUntil(t, i); return m.NewBattle(m.StartLevel(t, i), new Rng(1)).BoostOpen(booster.id); }
                Assert.IsFalse(Open(booster.track, booster.level - 1)); Assert.IsTrue(Open(booster.track, booster.level));
                Assert.IsTrue(Open(Meta.NextChapter(booster.track), 0));
            }
        }

        [Test]
        public void ScenesPlayOnceAndKnowTheirSpeakers()
        {
            foreach (var chapter in Db.D.Chapters)
            {
                Assert.IsNotNull(m.TakeIntro(chapter.id, 0), chapter.id); Assert.IsNull(m.TakeIntro(chapter.id, 0)); Assert.IsNull(m.TakeIntro(chapter.id, 1));
                Assert.IsNotNull(m.TakeOutro(chapter.id, false), chapter.id); Assert.IsNull(m.TakeOutro(chapter.id, false));
                foreach (var line in new[] { chapter.intro, chapter.outro, chapter.outroDark }.Where(x => x != null).SelectMany(x => x))
                {
                    Assert.IsNotEmpty(line.text);
                    if (line.who != null) Assert.IsNotNull(Db.D.NameOf(line.who, chapter.id), line.who);
                    if (line.leaves != null) Assert.IsNotNull(Db.D.NameOf(line.leaves, chapter.id), line.leaves);
                }
            }
            string last = Db.D.Chapters.Last().id; Assert.AreSame(Meta.Info(last).outroDark, m.TakeOutro(last, true));
        }

        [Test]
        public void NobodySpeaksBeforeTheMeeting()
        {
            foreach (var chapter in Db.D.Chapters)
            {
                void Check(System.Collections.Generic.List<SceneLine> lines, int passed)
                {
                    m = Meta.New(); m.PassUntil(chapter.id, passed);
                    foreach (var line in lines)
                        for (int hero = 0; hero < Hero.Count; hero++)
                            if (line.who == Db.D.Heroes[hero].art) Assert.IsTrue(m.HasHero(hero), $"{chapter.id}: {line.who}");
                }
                Check(chapter.intro, 0); Check(chapter.outro, Meta.Count(chapter.id));
            }
        }

        [Test]
        public void NickJoinsInTheMiddleOfTheBoss()
        {
            m.PassUntil("chapter1", 11); Assert.AreEqual(new[] { Hero.Jeff, Hero.Sem, Hero.Jessica }, m.Heroes);
            var run = m.StartLevel("chapter1", 11); var b = m.NewBattle(run, new Rng(5)); Assert.IsFalse(b.InParty(Hero.Nick));
            b.foeHp = b.foeMax * 0.5; var move = Bot.BestMove(b).Value; b.Swap(move.Item1, move.Item2);
            Assert.AreEqual(Hero.Nick, b.newcomer); Assert.IsTrue(b.InParty(Hero.Nick)); Assert.IsNotNull(b.UseHero(Hero.Nick));
            b.status = "win"; m.Win(run, b, 1); Assert.IsTrue(m.HasHero(Hero.Nick)); Assert.AreEqual(1, m.skills[Hero.Nick]);
            Assert.IsTrue(m.NewBattle(m.StartLevel("chapter1", 3), new Rng(1)).InParty(Hero.Nick), "найденный друг помогает и на старых уровнях");
        }

        [Test]
        public void SquirrelTakesTheStarPlaceInChapterThree()
        {
            m.PassUntil("chapter3", 0); var b = m.NewBattle(m.StartLevel("chapter3", 0), new Rng(1));
            Assert.AreEqual("squirrel", b.Guest(Hero.Charles)?.id); Assert.IsTrue(b.InParty(Hero.Charles));
            b.charge[Hero.Charles] = b.Need(Hero.Charles); int moves = b.moves;
            var leap = b.UseHero(Hero.Charles); Assert.AreEqual(2, leap.steps[0].leap.Count); Assert.IsTrue(leap.steps.Any(s => s.pop.Count > 0), "Белка сама собирает совпадение");
            Assert.AreEqual(moves, b.moves, "прыжок не тратит ход");
            Assert.IsFalse(m.NewBattle(m.StartLevel("chapter2", 2), new Rng(1)).InParty(Hero.Charles));
        }

        [Test]
        public void SkillsOfAbsentHeroesAreRefunded()
        {
            m.PassUntil("chapter2", 0); m.embers = 5; m.skills[Hero.Charles] = 2;
            var loaded = Meta.Load(m.Save()); Assert.AreEqual(0, loaded.skills[Hero.Charles]); Assert.AreEqual(5 + Db.D.SkillCost.Take(2).Sum(), loaded.embers);
        }

        [Test]
        public void BannerNeverChargesAWoundedHero()
        {
            m.PassUntil("chapter2", 10); var run = m.StartLevel("chapter2", 10); run.boost["banner"] = 1; var b = m.NewBattle(run, new Rng(2));
            b.party = b.maxP / 2; Assert.IsTrue(b.Wounded(Hero.Jeff)); Assert.IsTrue(b.Wounded(Hero.Sem));
            b.UseBooster("banner"); int full = Enumerable.Range(0, Hero.Count).Where(b.InParty).Single(i => b.charge[i] == b.Need(i)); Assert.IsFalse(b.Wounded(full));
        }

        [Test]
        public void ShadowBitesParty()
        {
            var b = new Battle(m.StartLevel("chapter1", 6), null, new Rng(4)); int bites = 0;
            while (b.status == "play" && b.moves > 0)
            {
                int hp = b.party; var mv = Bot.BestMove(b); if (mv == null) break; b.Swap(mv.Value.Item1, mv.Value.Item2);
                if (b.bite > 0) { bites++; Assert.LessOrEqual(b.bite, (int)System.Math.Ceiling(b.W * b.H * Db.R.shadowBite)); }
            }
            Assert.Greater(bites, 0);
        }

        [Test]
        public void MapsMatchBoardAndHolesStayEmpty()
        {
            foreach (var c in Db.D.Chapters) for (int i = 0; i < Meta.Count(c.id); i++)
                {
                    var b = m.NewBattle(m.StartLevel(c.id, i), new Rng(3)); var map = b.L.map; if (map == null) continue;
                    Assert.AreEqual(b.H, map.Count); foreach (var line in map) Assert.AreEqual(b.W, line.Length);
                    Bot.PlayBattle(b);
                    for (int y = 0; y < b.H; y++) for (int x = 0; x < b.W; x++) Assert.AreEqual(b.IsHole(x, y), b.board[y, x] == null, $"{c.id} {i + 1}: {x},{y}");
                }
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
