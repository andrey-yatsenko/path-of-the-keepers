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

    /// <summary>Реликвия и бустеры: по бокам от героев, пока отряд мал, иначе тонким рядом над ними.</summary>
    sealed class BoostRow
    {
        static readonly string[] Ids = { "torch", "banner", "elixir", "hammer", "staff" };
        const int AsideHeroes = 3, AsideBoosts = 2; // больше по бокам не помещается
        const float RelicW = 0.27f, MaxStep = 0.145f, SideW = 0.14f, SlotH = 0.5f, Caption = 0.13f; // доли ряда; Caption — подпись под бустером сбоку

        public readonly RectTransform Root;
        public readonly Button RelicButton;
        public readonly Image RelicIcon, RelicGlow;
        public readonly Bar RelicBar;
        public readonly Dictionary<string, BoostBtn> Boosts = new Dictionary<string, BoostBtn>();
        readonly Text relicText; bool? aside;

        public BoostRow(Transform parent, Action useRelic, Action<string> useBoost)
        {
            Root = Ui.Rect("Boosts", parent).Alone(true);
            var relic = Ui.Kit("Relic", Root, "btn_blue", 100); RelicButton = Clickable(relic, useRelic);
            RelicGlow = Ui.Img("Glow", relic.transform, Color.clear, Ui.Glow); RelicGlow.rectTransform.Place(-0.1f, -0.5f, 1.1f, 1.5f);
            RelicIcon = Ui.Kit("Icon", relic.transform, "ember_lamp");
            relicText = Ui.Label("T", relic.transform, "", 29, Cream).Shade(); relicText.Bold(); relicText.resizeTextMinSize = 18;
            RelicBar = new Bar("Bar", relic.transform, Gold, new Color(1, 0.95f, 0.7f), 26);
            foreach (var id in Ids) if (Db.D.Boosters.Any(x => x.id == id)) Boosts[id] = Booster(id, useBoost);
        }

        BoostBtn Booster(string id, Action<string> use)
        {
            var p = Ui.Kit("Boost_" + id, Root, "btn_blue", 100);
            var x = new BoostBtn { button = Clickable(p, () => use(id)), frame = p.Frame(Line), rt = p.rectTransform };
            x.icon = Ui.Img("Icon", p.transform, Gold); Art.Set(x.icon, "Icons/" + id, Ui.Spark, Gold); Square(x.icon.rectTransform, 0.5f, 0.5f, 100);
            // Под плашкой — что бустер делает, если там есть место; имя и подробности видны в его окне. На самой плашке слову тесно: оно задевало бы рамку.
            x.name = Ui.Label("Name", p.transform, Loc.T("boost.tag." + id), 26, Cream).Shade(); x.name.Bold(); x.name.rectTransform.Place(-0.04f, -Caption / (SlotH - Caption), 1.04f, 0);
            var c = Ui.Kit("N", p.transform, "round_dark"); Square(c.rectTransform, 0.84f, 0.86f, 52);
            x.count = Ui.Label("T", c.transform, "", 27, Gold); x.count.Bold(); x.count.Shade(); x.count.rectTransform.Place(0, 0, 1, 1);
            return x;
        }

        /// <param name="party">Сколько героев в ряду.</param>
        /// <returns>true — всё поместилось по бокам от героев, свой ряд не нужен.</returns>
        public bool Refresh(Battle b, Run run, int party)
        {
            var L = b.L; int open = 0;
            RelicButton.gameObject.SetActive(L.relic);
            RelicBar.Set((float)(b.relic / 100));
            relicText.text = b.RelicSpent() ? Loc.T("ui.relic.spent") : b.relic >= 100 ? Loc.T("ui.relic.ready") : Loc.T("ui.relic", (int)b.relic);
            foreach (var kv in Boosts)
            {
                bool on = L.boosters && b.BoostOpen(kv.Key); kv.Value.button.gameObject.SetActive(on); if (on) open++;
                int n = run.Boost(kv.Key); kv.Value.count.text = n > 0 ? n.ToString() : "+";
            }
            bool fits = party > 0 && party <= AsideHeroes && open <= AsideBoosts;
            if (fits != aside) { aside = fits; PlaceRelic(fits); foreach (var x in Boosts.Values) x.name.gameObject.SetActive(fits); }
            if (fits) PlaceAside(); else PlaceRow(L.relic ? RelicW : 0, open);
            return fits;
        }

        /// <summary>Сбоку Реликвия — такой же квадрат с подписью, как бустер, в ряду — полоска с фонарём слева.</summary>
        void PlaceRelic(bool side)
        {
            var r = (RectTransform)RelicButton.transform;
            if (side) { r.Place(0, Caption, SideW, SlotH); Square(RelicIcon.rectTransform, 0.5f, 0.56f, 96); }
            else { r.Place(0, 0, RelicW - 0.006f, 1); Square(RelicIcon.rectTransform, 0.18f, 0.55f, 92); }
            relicText.alignment = side ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            if (side) relicText.rectTransform.Place(-0.04f, -Caption / (SlotH - Caption), 1.04f, 0); else relicText.rectTransform.Place(0.335f, 0.37f, 0.93f, 0.87f);
            if (side) RelicBar.root.rectTransform.Place(0.08f, 0.03f, 0.92f, 0.2f); else RelicBar.root.rectTransform.Place(0.07f, 0.12f, 0.93f, 0.34f);
        }

        /// <summary>Бустеры столбиком справа от героев, первый внизу: ближе к пальцу.</summary>
        void PlaceAside()
        {
            int k = 0;
            foreach (var x in Boosts.Values)
            {
                if (!x.button.gameObject.activeSelf) continue;
                float y = SlotH * k++; x.rt.Place(1 - SideW, y + Caption, 1, y + SlotH);
            }
        }

        /// <summary>Бустеры по центру места, что осталось от Реликвии.</summary>
        void PlaceRow(float from, int open)
        {
            float step = Mathf.Min(MaxStep, (1 - from) / Boosts.Count); from += (1 - from - open * step) / 2;
            foreach (var x in Boosts.Values)
            {
                if (!x.button.gameObject.activeSelf) continue;
                x.rt.Place(from + 0.003f, 0, from + step - 0.003f, 1); from += step;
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
