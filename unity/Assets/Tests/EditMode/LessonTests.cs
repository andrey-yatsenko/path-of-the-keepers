using System.Linq;
using Keepers.Core;
using NUnit.Framework;
using UnityEngine;

namespace Keepers.Tests
{
    /// <summary>Обучение первой главы: на доске всегда есть ход, который показывает лапа.</summary>
    public class LessonTests
    {
        const int Deals = 40;

        [SetUp] public void Init() => Db.D = GameData.FromJson(Resources.Load<TextAsset>("Data/game-data").text);

        [Test]
        public void EveryLessonHasMoveToShow()
        {
            var track = Db.D.Track("chapter1"); int lessons = 0;
            for (int level = 0; level < track.Count; level++)
            {
                if (!((string)track[level].teach["hand"] is string kind)) continue;
                lessons++;
                for (int seed = 1; seed <= Deals; seed++)
                {
                    var rand = new Rng(seed); var run = Meta.New().StartLevel("chapter1", level);
                    var b = Lesson.Prepare(() => new Battle(run, null, rand), kind);
                    var before = b.board.Cast<Tile>().Select(t => t?.id).ToList();
                    var move = Lesson.Move(b, kind); Assert.IsNotNull(move, $"уровень {level + 1}, доска {seed}");
                    CollectionAssert.AreEqual(before, b.board.Cast<Tile>().Select(t => t?.id).ToList(), "подсказка не трогает доску");
                    int specials = Specials(b); Assert.IsTrue(b.Swap(move.Value.from, move.Value.to).ok);
                    if (kind == Lesson.Special) Assert.AreEqual(1, specials, "на доске одна готовая спецруна");
                }
            }
            Assert.AreEqual(5, lessons);
        }

        [Test]
        public void ChapterOneTeachesWithShortPhrases() =>
            Assert.IsTrue(Db.D.Track("chapter1").All(level => !string.IsNullOrEmpty((string)level.teach["short"])));

        static int Specials(Battle b) => b.board.Cast<Tile>().Count(t => t?.sp != null);
    }
}
