using System.IO;
using Keepers.Core;
using NUnit.Framework;
using UnityEngine;

namespace Keepers.Tests
{
    /// <summary>
    /// Тот же сид — тот же бой: правка кода, которая не должна менять правила, не меняет исход ни одного боя.
    /// Эталоны: Tools~/parity/goldens.json. После осознанной правки правил или уровней: Tools~/CoreSim, «dotnet run -- golden».
    /// </summary>
    public class ParityTests
    {
        [OneTimeSetUp]
        public void Load() => Db.D = GameData.FromJson(Resources.Load<TextAsset>("Data/game-data").text);

        [Test]
        public void BattlesMatchGoldens()
        {
            var path = Path.Combine(Application.dataPath, "../Tools~/parity/goldens.json");
            var g = JArray.Parse(File.ReadAllText(path));
            int bad = 0;
            foreach (var e in g)
            {
                string track = (string)e["track"];
                var run = Battle.NewRun(null, track == "levels" ? null : track, (int)e["level"]);
                var b = new Battle(run, new Upgrades { sk = e["sk"].ToObject<int[]>() }, new Rng((long)e["seed"]));
                if ((bool)e["help"]) b.GiveHelp();
                Bot.PlayBattle(b, true, (bool)e["novice"]);
                if (b.status != (string)e["status"] || b.moves != (int)e["moves"] || b.party != (int)e["party"]
                    || System.Math.Abs(b.foeHp - (double)e["foeHp"]) > 1e-6) bad++;
            }
            Assert.AreEqual(0, bad, $"{bad} из {g.Count} боёв расходятся с эталонами");
        }
    }
}
