using System;
using System.Collections.Generic;
using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;
using static Keepers.Game.Palette;
using static Keepers.Game.Widgets;

namespace Keepers.Game
{
    /// <summary>Плашка врага внизу сцены: имя, таймер удара, слабости или цель, полоска здоровья или цели.</summary>
    sealed class FoePanel
    {
        const int ChipCount = 2; const float ChipIcon = 58;
        const float LineH = 60, GoalH = 48, BarH = 50, Pad = 10; // высота строк плашки; строка цели есть не всегда
        static readonly Color HpFill = new Color(0.8f, 0.24f, 0.15f), ShieldFill = new Color(0.36f, 0.6f, 0.82f), HpLag = new Color(1, 0.85f, 0.6f), ShieldLag = new Color(0.75f, 0.9f, 1);
        static readonly Color Danger = new Color(1, 0.5f, 0.35f), Glass = new Color(0.05f, 0.04f, 0.035f, 0.72f);

        public readonly Bar Bar;
        /// <summary>Высота плашки: у уровня с целью строк больше.</summary>
        public float Height => plate.sizeDelta.y;
        readonly RectTransform plate; int left;
        int shownValue = -1; double shownMax; string shownGoal, shownLang;
        readonly Text name, goal, timer, hpText;
        readonly List<(RectTransform rt, Image icon, Text text, LayoutElement size)> chips = new List<(RectTransform, Image, Text, LayoutElement)>();

        public FoePanel(Transform stage, Action tap)
        {
            var back = Ui.Img("FoePlate", stage, Glass, Ui.Rounded).Alone(true); plate = back.rectTransform; Clickable(back, tap);
            plate.anchorMin = new Vector2(0.015f, 0); plate.anchorMax = new Vector2(0.985f, 0); plate.pivot = new Vector2(0.5f, 0); plate.anchoredPosition = new Vector2(0, 4);
            name = Ui.Label("Name", plate, "", 44, Cream, TextAnchor.MiddleLeft).Shade(); name.Bold();
            Line(name, 0.022f, 0.44f, Pad, LineH); name.resizeTextMinSize = 24; // длинные имена вроде «Нетопырь у старого колодца»
            timer = Ui.Label("Timer", plate, "", 32, Soft, TextAnchor.MiddleRight).Shade(); timer.Bold();
            Line(timer, 0.71f, 0.978f, Pad, LineH); timer.resizeTextMinSize = 20; // «Ударит после хода!» длиннее, чем «Удар через 4»
            goal = Ui.Label("Goal", plate, "", 30, Soft, TextAnchor.MiddleLeft); goal.supportRichText = true; Line(goal, 0.022f, 0.978f, Pad + LineH, GoalH);
            var row = Ui.Rect("Chips", plate); Line(row, 0.45f, 0.71f, Pad, LineH);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 20; hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childForceExpandWidth = hl.childForceExpandHeight = false; hl.childControlWidth = hl.childControlHeight = true;
            for (int i = 0; i < ChipCount; i++) chips.Add(Chip(row, i));
            Bar = new Bar("Hp", plate, HpFill, HpLag, BarH); var br = Bar.root.rectTransform; // полоска прижата к низу плашки
            br.anchorMin = new Vector2(0.015f, 0); br.anchorMax = new Vector2(0.985f, 0); br.pivot = new Vector2(0.5f, 0); br.sizeDelta = new Vector2(0, BarH); br.anchoredPosition = new Vector2(0, Pad);
            hpText = Ui.Label("HpText", Bar.root.transform, "", 30, Color.white).Shade(); hpText.Bold(); hpText.rectTransform.Place(0, 0, 1, 1);
        }

        /// <summary>Место строки: доли ширины плашки, отступ от её верха и высота.</summary>
        static void Line(Component c, float x0, float x1, float top, float height)
        {
            var r = (RectTransform)c.transform; r.anchorMin = new Vector2(x0, 1); r.anchorMax = new Vector2(x1, 1);
            r.offsetMin = new Vector2(0, -top - height); r.offsetMax = new Vector2(0, -top);
        }

        static (RectTransform, Image, Text, LayoutElement) Chip(Transform row, int i)
        {
            var c = Ui.Rect("Chip" + i, row); var le = c.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = ChipIcon;
            var im = Ui.Img("I", c, Color.white); im.preserveAspect = true; var ir = im.rectTransform;
            ir.anchorMin = ir.anchorMax = new Vector2(0, 0.5f); ir.pivot = new Vector2(0, 0.5f); ir.sizeDelta = Vector2.one * ChipIcon; ir.anchoredPosition = Vector2.zero;
            var t = Ui.Label("T", c, "", 44, Cream, TextAnchor.MiddleLeft).Shade(); t.Bold(); t.resizeTextForBestFit = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.rectTransform.Place(0, 0, 1, 1); t.rectTransform.offsetMin = new Vector2(ChipIcon + 10, 0);
            return (c, im, t, le);
        }

        /// <summary>Новый враг: полоска с нуля.</summary>
        public void Show(Level L)
        {
            Bar.fill.color = L.goal != null ? ShieldFill : HpFill; Bar.lag.color = L.goal != null ? ShieldLag : HpLag;
            Bar.Reset();
        }

        /// <param name="shownLeft">Сколько цели осталось на экране: осколки ещё летят к щиту.</param>
        public void Refresh(Battle b, double shownHp, int shownLeft)
        {
            left = shownLeft; float share = shownLeft / Mathf.Max(1f, (float)b.goalMax);
            var L = b.L;
            name.text = L.name;
            string line = GoalText(b);
            // На уровне с целью враг под щитом: строка только о цели.
            if (L.goal == null)
            {
                if (L.weak is int w) line += (line != "" ? "   " : "") + Loc.T("ui.weak", $"<color=#{Elem.Hex(w)}><b>{Elem.Name(w)}</b></color>");
                if (L.resist is int rs) line += (line != "" ? "   " : "") + Loc.T("ui.resist", $"<color=#{Elem.Hex(rs)}><b>{Elem.Name(rs)}</b></color>");
            }
            if (b.armorT > 0) line = Loc.T("ui.armor", b.armorT) + " " + line;
            // Во время замаха и оглушения строка говорит только о них.
            if (b.status == "play" && b.tele != null) line = $"<color=#ff9a70><b>{Loc.T("ui.big.tip")}</b></color>";
            else if (b.status == "play" && b.vulnT > 0) line = $"<color=#ffd76a><b>{Loc.T("ui.stun", Db.R.vulnMul, b.vulnT)}</b></color>";
            // Слабость и стойкость — значками: руна ×2 и руна ×½. На уровне с целью вместо них сама цель словами: удары щит не пробьют.
            int n = 0; bool special = b.status == "play" && (b.tele != null || b.vulnT > 0) || b.armorT > 0;
            if (!special && !b.Shielded)
            {
                if (L.weak is int w2) Chip(n++, "×2", new Color(0.56f, 0.88f, 0.54f), w2);
                if (L.resist is int r2) Chip(n++, "×½", new Color(1, 0.6f, 0.44f), r2);
            }
            for (int k = n; k < chips.Count; k++) chips[k].rt.gameObject.SetActive(false);
            // Строка цели нужна, когда ей есть что сказать; без неё плашка ниже и врага видно лучше.
            bool told = n == 0 && line != ""; goal.gameObject.SetActive(told); plate.sizeDelta = new Vector2(0, Pad * 2.6f + LineH + BarH + (told ? GoalH : 0));
            goal.text = line; goal.color = b.Shielded ? Cream : Soft;
            Bar.Set(L.goal != null ? share : (float)(shownHp / b.foeMax));
            timer.text = L.dmg <= 0 ? Loc.T("ui.timer.none") : b.tele != null ? Loc.T("ui.timer.big", b.timer) : b.timer <= 1 ? Loc.T("ui.timer.now") : Loc.T("ui.timer", b.timer);
            timer.color = L.dmg > 0 && (b.timer <= 1 || b.tele != null) ? Danger : Soft;
        }

        void Chip(int i, string text, Color c, int gem)
        {
            var x = chips[i]; x.rt.gameObject.SetActive(true);
            Art.Gem(x.icon, gem);
            x.text.text = text; x.text.color = c;
            x.size.preferredWidth = ChipIcon + 10 + x.text.preferredWidth;
        }

        /// <summary>Каждый кадр: полоска и число на ней.</summary>
        public void Tick(Battle b, float dt)
        {
            Bar.Tick(dt);
            // Строку собираем, только когда число изменилось: каждый кадр она давала бы мусор для сборщика.
            int shown = b.L.goal != null ? left : Mathf.Max(0, Mathf.CeilToInt(Bar.v * (float)b.foeMax));
            if (shown == shownValue && b.foeMax == shownMax && b.L.goal == shownGoal && Loc.Lang == shownLang) return;
            shownValue = shown; shownMax = b.foeMax; shownGoal = b.L.goal; shownLang = Loc.Lang;
            hpText.text = b.L.goal != null ? GoalLeftText(b, left) : $"{shown} / {b.foeMax}";
        }

        /// <summary>Цель уровня словами. Пусто — обычный бой.</summary>
        public static string GoalText(Battle b)
        {
            var L = b.L;
            switch (L.goal)
            {
                case null: return "";
                case Goal.Rocks: return Loc.T("ui.goal.rocks", L.rocks);
                case Goal.Ghosts: return Loc.T("ui.goal.ghosts", L.ghosts);
                case Goal.Collect: return Loc.T("ui.goal.collect", L.collectN, $"<color=#{Elem.Hex(L.collect)}><b>{Elem.Name(L.collect)}</b></color>");
                default: return Loc.T("ui.goal." + L.goal);
            }
        }

        public static string GoalLeftText(Battle b) => GoalLeftText(b, (int)b.GoalLeft());

        static string GoalLeftText(Battle b, int left) => Loc.T("ui.left." + b.L.goal, left);
    }
}
