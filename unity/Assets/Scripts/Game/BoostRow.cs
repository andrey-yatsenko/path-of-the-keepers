using System;
using System.Collections.Generic;
using System.Linq;
using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;
using static Keepers.Game.Palette;
using static Keepers.Game.Widgets;

namespace Keepers.Game
{
    sealed class BoostBtn { public Button button; public Image icon, frame; public Text count, name; public RectTransform rt; }

    /// <summary>Ряд под полем: Реликвия слева, за ней пять бустеров.</summary>
    sealed class BoostRow
    {
        static readonly string[] Ids = { "torch", "banner", "elixir", "hammer", "staff" };
        const float RelicW = 0.27f, MaxStep = 0.185f, Caption = 0.25f; // нижняя часть ряда — подписи под плашками

        public readonly RectTransform Root;
        public readonly Button RelicButton;
        public readonly Image RelicIcon, RelicGlow;
        public readonly Bar RelicBar;
        public readonly Dictionary<string, BoostBtn> Boosts = new Dictionary<string, BoostBtn>();
        readonly Text relicText; float captionRoom;

        public BoostRow(Transform parent, Action useRelic, Action<string> useBoost)
        {
            Root = Ui.Rect("Boosts", parent).Alone(true);
            var relic = Ui.Kit("Relic", Root, "btn_wood", 100); relic.rectTransform.Place(0, 0, RelicW - 0.006f, 1); RelicButton = Clickable(relic, useRelic);
            RelicGlow = Ui.Img("Glow", relic.transform, Color.clear, Ui.Glow); RelicGlow.rectTransform.Place(-0.1f, -0.5f, 1.1f, 1.5f);
            // На картинке под камнем нарисована своя полоска: показываем только камень.
            var stone = Ui.Rect("Stone", relic.transform); stone.anchorMin = stone.anchorMax = new Vector2(0.2f, 0.62f); stone.sizeDelta = new Vector2(74, 68);
            stone.gameObject.AddComponent<RectMask2D>();
            RelicIcon = Ui.Kit("Icon", stone, "relic_stone"); RelicIcon.rectTransform.Place(0, -0.24f, 1, 1);
            relicText = Ui.Label("T", relic.transform, "", 29, Cream, TextAnchor.MiddleLeft).Shade(); relicText.Bold(); relicText.rectTransform.Place(0.345f, 0.37f, 0.93f, 0.85f);
            RelicBar = new Bar("Bar", relic.transform, Gold, new Color(1, 0.95f, 0.7f), 32); RelicBar.root.rectTransform.Place(0.07f, 0.11f, 0.93f, 0.345f);
            foreach (var id in Ids) if (Db.D.Boosters.Any(x => x.id == id)) Boosts[id] = Booster(id, useBoost);
        }

        BoostBtn Booster(string id, Action<string> use)
        {
            var p = Ui.Kit("Boost_" + id, Root, "btn_wood", 100);
            var x = new BoostBtn { button = Clickable(p, () => use(id)), frame = p.Frame(Line), rt = p.rectTransform };
            x.icon = Ui.Img("Icon", p.transform, Gold); Art.Set(x.icon, "Icons/" + id, Ui.Spark, Gold); Square(x.icon.rectTransform, 0.5f, 0.5f, 112);
            // Под плашкой — что бустер делает; имя и подробности видны в его окне. На самой плашке слову тесно: оно задевало бы рамку.
            x.name = Ui.Label("Name", p.transform, Loc.T("boost.tag." + id), 26, Cream).Shade(); x.name.Bold(); x.name.rectTransform.Place(0.02f, -Caption / (1 - Caption), 0.98f, 0); // подпись не шире своей плашки
            var c = Ui.Kit("N", p.transform, "round_dark"); Square(c.rectTransform, 0.84f, 0.86f, 52);
            x.count = Ui.Label("T", c.transform, "", 27, Gold); x.count.Bold(); x.count.Shade(); x.count.rectTransform.Place(0, 0, 1, 1);
            return x;
        }

        public void Refresh(Battle b, Run run)
        {
            var L = b.L;
            RelicButton.gameObject.SetActive(L.relic);
            RelicBar.Set((float)(b.relic / 100));
            relicText.text = b.RelicSpent() ? Loc.T("ui.relic.spent") : b.relic >= 100 ? Loc.T("ui.relic.ready") : Loc.T("ui.relic", (int)b.relic);
            // Без реликвии бустеры стоят по центру ряда, а не жмутся вправо.
            float from = L.relic ? RelicW : 0, step; int bi = 0, open = 0;
            foreach (var kv in Boosts) { bool on = L.boosters && b.BoostOpen(kv.Key); kv.Value.button.gameObject.SetActive(on); if (on) open++; }
            step = Mathf.Min(MaxStep, (1 - from) / Boosts.Count);
            from += (1 - from - open * step) / 2;
            float room = Root.rect.width * (step - 0.006f) * 0.94f;
            if (!Mathf.Approximately(room, captionRoom)) { captionRoom = room; Ui.SameSize(Boosts.Values.Select(x => x.name), room, 34); }
            foreach (var x in Boosts.Values) if (x.button.gameObject.activeSelf) { float x0 = from + bi++ * step; x.rt.Place(x0 + 0.003f, Caption, x0 + step - 0.003f, 1); }
            foreach (var kv in Boosts)
            {
                int n = run.Boost(kv.Key); kv.Value.count.text = n > 0 ? n.ToString() : "+";
            }
        }

        /// <summary>Пока идёт ход, кнопки не нажимаются; бустер, который наводят, в рамке.</summary>
        public void Buttons(bool busy, string aiming)
        {
            RelicButton.interactable = !busy;
            foreach (var kv in Boosts)
            {
                var x = kv.Value; bool on = kv.Key == aiming;
                x.button.interactable = !busy; x.frame.color = on ? Gold : Color.clear;
            }
        }

        public void Tick(Battle b, float now)
        {
            bool ready = b.relic >= 100 && b.L.relic && !b.RelicSpent();
            RelicGlow.color = Vfx.Fade(Gold, ready ? 0.45f + 0.25f * Mathf.Sin(now * 5) : 0);
        }
    }
}
