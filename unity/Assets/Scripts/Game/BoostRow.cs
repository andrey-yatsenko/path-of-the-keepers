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
        const float RelicW = 0.33f, Step = 0.134f;

        public readonly RectTransform Root;
        public readonly Button RelicButton;
        public readonly Image RelicIcon, RelicGlow;
        public readonly Bar RelicBar;
        public readonly Dictionary<string, BoostBtn> Boosts = new Dictionary<string, BoostBtn>();
        readonly Text relicText;

        public BoostRow(Transform parent, Action useRelic, Action<string> useBoost)
        {
            Root = Ui.Rect("Boosts", parent);
            var relic = Ui.Kit("Relic", Root, "btn_wood", 100); relic.rectTransform.Place(0, 0, RelicW - 0.006f, 1); RelicButton = Clickable(relic, useRelic);
            RelicGlow = Ui.Img("Glow", relic.transform, Color.clear, Ui.Glow); RelicGlow.rectTransform.Place(-0.1f, -0.5f, 1.1f, 1.5f);
            // На картинке под камнем нарисована своя полоска: показываем только камень.
            var stone = Ui.Rect("Stone", relic.transform); stone.anchorMin = stone.anchorMax = new Vector2(0.16f, 0.62f); stone.sizeDelta = new Vector2(82, 74);
            stone.gameObject.AddComponent<RectMask2D>();
            RelicIcon = Ui.Kit("Icon", stone, "relic_stone"); RelicIcon.rectTransform.Place(0, -0.24f, 1, 1);
            relicText = Ui.Label("T", relic.transform, "", 29, Cream, TextAnchor.MiddleLeft).Shade(); relicText.fontStyle = FontStyle.Bold; relicText.rectTransform.Place(0.28f, 0.38f, 0.97f, 0.9f);
            RelicBar = new Bar("Bar", relic.transform, Gold, new Color(1, 0.95f, 0.7f), 32); RelicBar.root.rectTransform.Place(0.07f, 0.11f, 0.93f, 0.345f);
            foreach (var id in Ids)
            {
                var def = Db.D.Boosters.FirstOrDefault(x => x.id == id); if (def == null) continue;
                Boosts[id] = Booster(id, def.name, useBoost);
            }
        }

        BoostBtn Booster(string id, string name, Action<string> use)
        {
            var p = Ui.Kit("Boost_" + id, Root, "btn_wood", 100);
            var x = new BoostBtn { button = Clickable(p, () => use(id)), frame = p.Frame(Line), rt = p.rectTransform };
            x.icon = Ui.Img("Icon", p.transform, Gold); Art.Set(x.icon, "Icons/" + id, Ui.Spark, Gold); Square(x.icon.rectTransform, 0.5f, 0.5f, 130);
            // Название не влезало крупным шрифтом: остался только значок, имя видно в окне бустера.
            x.name = Ui.Label("Name", p.transform, name, 23, Cream); x.name.gameObject.SetActive(false);
            var c = Ui.Kit("N", p.transform, "round_dark"); Square(c.rectTransform, 0.84f, 0.84f, 52);
            x.count = Ui.Label("T", c.transform, "", 27, Gold); x.count.fontStyle = FontStyle.Bold; x.count.Shade(); x.count.rectTransform.Place(0, 0, 1, 1);
            return x;
        }

        public void Refresh(Battle b, Run run)
        {
            var L = b.L;
            RelicButton.gameObject.SetActive(L.relic);
            RelicBar.Set((float)(b.relic / 100));
            relicText.text = b.RelicSpent() ? Loc.T("ui.relic.spent") : b.relic >= 100 ? Loc.T("ui.relic.ready") : Loc.T("ui.relic", (int)b.relic);
            // Без реликвии бустеры стоят по центру ряда, а не жмутся вправо.
            float bx = L.relic ? RelicW + (1 - RelicW - Boosts.Count * Step) / 2 : (1 - Boosts.Count * Step) / 2; int bi = 0;
            foreach (var x in Boosts.Values) { float x0 = bx + bi++ * Step; x.rt.Place(x0 + 0.003f, 0, x0 + Step - 0.003f, 1); }
            foreach (var kv in Boosts)
            {
                kv.Value.button.gameObject.SetActive(L.boosters);
                int n = run.Boost(kv.Key); kv.Value.count.text = n > 0 ? n.ToString() : "+";
            }
        }

        /// <summary>Пока идёт ход, кнопки не нажимаются; бустер, который сейчас нельзя применить, бледнее; выбранный молот в рамке.</summary>
        public void Buttons(Battle b, bool busy, bool hammerMode)
        {
            RelicButton.interactable = !busy;
            foreach (var kv in Boosts)
            {
                bool ok = b.CanBoost(kv.Key); var x = kv.Value; bool on = hammerMode && kv.Key == "hammer";
                x.button.interactable = !busy;
                x.icon.color = Vfx.Fade(Color.white, ok ? 1 : 0.4f); x.name.color = Vfx.Fade(Cream, ok ? 1 : 0.4f); x.frame.color = on ? Gold : Color.clear;
            }
        }

        public void Tick(Battle b, float now)
        {
            bool ready = b.relic >= 100 && b.L.relic && !b.RelicSpent();
            RelicGlow.color = Vfx.Fade(Gold, ready ? 0.45f + 0.25f * Mathf.Sin(now * 5) : 0);
        }
    }
}
