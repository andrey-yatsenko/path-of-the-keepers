using System.Collections.Generic;
using Keepers.Core;
using NUnit.Framework;
using UnityEngine;
using NJ = Newtonsoft.Json;

namespace Keepers.Tests
{
    /// <summary>Свой JSON обязан читать и писать так же, как Newtonsoft: на нём таблицы баланса и сохранения игроков.</summary>
    public class JsonTests
    {
        static string Text => Resources.Load<TextAsset>("Data/game-data").text;

        [Test]
        public void ReadsGameDataLikeNewtonsoft()
        {
            var a = NJ.Linq.JToken.Parse(Text); var b = NJ.Linq.JToken.Parse(JToken.Parse(Text).ToString());
            Assert.IsTrue(NJ.Linq.JToken.DeepEquals(a, b));
            var o = JObject.Parse(Text); var n = NJ.Linq.JObject.Parse(Text);
            foreach (var k in new[] { "levels", "chapter1", "chapter2", "chapter3" })
            {
                var mine = o[k].ToObject<List<Level>>(); var theirs = n[k].ToObject<NJ.Linq.JArray>();
                Assert.AreEqual(theirs.Count, mine.Count);
                for (int i = 0; i < mine.Count; i++)
                {
                    var back = NJ.Linq.JObject.Parse(Json.Save(mine[i]));
                    foreach (var p in theirs[i].ToObject<NJ.Linq.JObject>().Properties())
                        if (typeof(Level).GetField(p.Name) != null) Assert.IsTrue(NJ.Linq.JToken.DeepEquals(p.Value, back[p.Name]), $"{k}[{i}].{p.Name}: {p.Value} ≠ {back[p.Name]}");
                }
            }
        }

        [Test]
        public void ReadsOldSaves()
        {
            // Строка записана прежней версией игры (Newtonsoft); лишнее поле и null не мешают.
            const string old = "{\"embers\":12,\"gems\":35,\"lives\":4,\"lifeTs\":1797881465271,\"mode\":\"chapter\",\"track\":\"chapter2\",\"up\":{\"hp\":2},\"skills\":[1,0,3,0,0],\"stats\":{\"row\":15},\"passed\":{\"chapter1\":12,\"chapter2\":3},\"stars\":{\"chapter1\":[3,2,1],\"chapter2\":[]},\"party\":{},\"streak\":{\"chapter2:3\":1},\"seen\":[\"chapter1:0\"],\"ach\":[\"first\"],\"trophies\":[],\"log\":[{\"k\":\"chapter1:0\",\"n\":\"Крыса «Эй»\\n\\\"\\u0041\",\"r\":\"win\",\"mv\":9,\"t\":1797881465271}],\"pending\":null,\"AnyProgress\":true}";
            var m = Json.Parse<Meta>(old);
            Assert.AreEqual(35, m.gems); Assert.AreEqual(1797881465271, m.lifeTs); Assert.AreEqual(new[] { 1, 0, 3, 0, 0 }, m.skills);
            Assert.AreEqual(12, m.passed["chapter1"]); Assert.AreEqual(new List<int> { 3, 2, 1 }, m.stars["chapter1"]); Assert.AreEqual("Крыса «Эй»\n\"A", m.log[0].n); Assert.IsNull(m.pending);
            var n = NJ.JsonConvert.DeserializeObject<Meta>(m.Save());
            Assert.AreEqual(m.Save(), n.Save());
        }

        [Test]
        public void BrokenSaveStartsAnew()
        {
            foreach (var s in new[] { "{", "{\"gems\":}", "[1,2", "{\"gems\":\"много\"}", "привет", "{\"skills\":5}" }) Assert.Throws<JsonException>(() => Json.Parse<Meta>(s), s);
        }

        [Test]
        public void BrokenSaveIsNoticed()
        {
            Assert.IsTrue(Meta.Broken("{\"embers\":12,")); Assert.IsFalse(Meta.Broken("")); Assert.IsFalse(Meta.Broken(null)); Assert.IsFalse(Meta.Broken(Meta.New().Save()));
        }
    }
}
