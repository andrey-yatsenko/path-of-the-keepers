using System.Linq;
using Keepers.Core;
using UnityEngine;

namespace Keepers.Game
{
    /// <summary>Что звучит: тема под экран и бой, слои звука под взрыв рун.</summary>
    public sealed partial class BattleView
    {
        const string HomeTheme = "home", RoadTheme = "road", BattleTheme = "battle", BossTheme = "boss", FarewellTheme = "farewell";
        /// <summary>Ступени гаммы в полутонах: каждый каскад на ступень выше, в тон музыке.</summary>
        static readonly int[] Scale = { 0, 3, 5, 7, 10, 12, 15, 17, 19 };
        static readonly string[] ElementSound = { "el_leaf", "el_stone", "el_flame", "el_water", "el_star" };

        Music music; string levelTheme; bool storyEnd; // storyEnd — последний бой всей истории

        /// <summary>Тема под то, что сейчас на экране; null — тишина (итог боя, там звучит свой сигнал).</summary>
        string Theme()
        {
            if (screen == "title") return HomeTheme;
            if (screen == "map") return RoadTheme;
            if (screen == StoryScreen) return storyEnd && b.status == "win" ? FarewellTheme : RoadTheme;
            if (b == null) return null;
            if (b.status != "play" && ModalOpen) return b.status == "win" && storyEnd ? FarewellTheme : null;
            return levelTheme;
        }

        /// <summary>Музыка боя выбирается один раз, при входе на уровень.</summary>
        void PickTheme()
        {
            levelTheme = b.L.boss ? BossTheme : run.track != null ? Meta.Info(run.track).music ?? BattleTheme : BattleTheme;
            storyEnd = run.track != null && b.L.boss && Meta.NextChapter(run.track) == null;
        }

        /// <summary>Руны лопнули: общий хлопок, шорох своей стихии и нота, которая растёт с каскадом.</summary>
        void PopSound(Step st)
        {
            int step = Mathf.Clamp(st.cascade - 1, 0, Scale.Length - 1);
            sfx.Play("pop", 1 + 0.05f * Mathf.Min(step, 6)); sfx.Play("note", Pitch(step));
            int main = MainColor(st); if (main >= 0) sfx.Play(ElementSound[main]);
            if (st.cascade >= 3 || st.pop.Count >= 9) Haptics.Medium(); else Haptics.Light();
        }

        static float Pitch(int step) => Mathf.Pow(2, Scale[Mathf.Min(step, Scale.Length - 1)] / 12f);

        /// <summary>Каких рун лопнуло больше всего; −1 — цветных не было.</summary>
        int MainColor(Step st)
        {
            var by = new int[Hero.Count];
            foreach (int id in st.pop) if (board.TryFind(id, out _, out _, out int c) && c >= 0) by[c]++;
            int most = by.Max(); return most == 0 ? -1 : System.Array.IndexOf(by, most);
        }

        /// <summary>Спецруна сработала: свист луча или тяжёлый взрыв под её собственный звук. Стрелы Джефа звучат сами, в залпе.</summary>
        void SpecialSound(Step st)
        {
            foreach (string sp in st.fx.Where(f => f.sp != Sp.Jeff).Select(f => f.sp == Sp.Row || f.sp == Sp.Col ? "arrow" : f.sp).Distinct()) sfx.Play(sp);
            if (st.fx.Any(f => f.sp == Sp.Row || f.sp == Sp.Col || f.sp == Sp.Falcon)) sfx.Play("whoosh");
            if (st.fx.Any(Blast)) { sfx.Play("boom"); Haptics.Heavy(); }
        }

        /// <summary>Голос героя с его характером. У врагов таких записей нет, они молчат, у спутников голос один на все случаи.</summary>
        void Voice(string who, bool hurt = false) => sfx.Play("voice_" + who + (hurt ? "_hurt" : ""));
        void Voice(int hero, bool hurt = false) { if (b.Guest(hero) is GuestDef guest) Voice(guest.art); else Voice(Db.D.Heroes[hero].art, hurt); }

        static bool Blast(Fx f) => f.sp == Sp.Bomb || f.sp == Sp.Star;
    }
}
