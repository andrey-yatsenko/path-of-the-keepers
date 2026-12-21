using System.IO;
using System.Linq;
using Keepers.Core;
using NUnit.Framework;
using UnityEngine;

namespace Keepers.Tests
{
    /// <summary>
    /// Тот же сид — тот же бой: правка кода, которая не должна менять правила, не меняет ни одного боя.
    /// Эталоны: Tools~/parity/goldens.txt. После осознанной правки правил или уровней: Tools~/CoreSim, «dotnet run -c Release -- golden».
    /// </summary>
    public class ParityTests
    {
        [OneTimeSetUp]
        public void Load() => Db.D = GameData.FromJson(Resources.Load<TextAsset>("Data/game-data").text);

        [Test]
        public void BattlesMatchGoldens()
        {
            var expected = File.ReadAllLines(Path.Combine(Application.dataPath, "../Tools~/parity/goldens.txt"));
            var actual = Goldens.PlayAll();
            Assert.AreEqual(expected.Length, actual.Count);
            var different = expected.Zip(actual, (e, a) => e == a ? null : $"было  {e}\nстало {a}").Where(d => d != null).ToList();
            Assert.IsEmpty(different, $"{different.Count} из {actual.Count} боёв изменились, первые:\n{string.Join("\n", different.Take(5))}");
        }
    }
}
