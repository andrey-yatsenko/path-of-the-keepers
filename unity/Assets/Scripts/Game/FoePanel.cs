using System;
using System.Collections.Generic;
using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;
using static Keepers.Game.Palette;
using static Keepers.Game.Widgets;

namespace Keepers.Game
{
    /// <summary>Плашка врага: портрет, имя, таймер удара, значки цели и слабостей, полоска здоровья или цели.</summary>
    sealed class FoePanel
    {
        const int ChipCount = 3; const float ChipIcon = 66;
        static readonly Color Danger = new Color(1, 0.5f, 0.35f), BossRing = new Color(1, 0.55f, 0.42f);

        public readonly Image Face, White, Ring, Glow;
        public readonly RectTransform Body;
        public readonly Bar Bar;
        /// <summary>Вспышка после удара по врагу: 1 — только что, гаснет сама.</summary>
        public float Flash;
        int shownValue = -1; double shownMax; string shownGoal, shownLang;
        readonly Text name, goal, timer, hpText;
        readonly List<(RectTransform rt, Image icon, Text text, LayoutElement size)> chips = new List<(RectTransform, Image, Text, LayoutElement)>();

        public FoePanel(Transform parent, Action tap)
        {
            var foe = Ui.Kit("Foe", parent, "btn_wood_dark", 110); foe.rectTransform.Place(0.03f, 0.832f, 0.97f, 0.947f); Clickable(foe, tap);
            Glow = Ui.Img("Danger", foe.transform, Color.clear, Ui.Glow); Square(Glow.rectTransform, 0.115f, 0.5f, 330);
            Face = Portrait(foe.transform, out Body); Square(Body, 0.115f, 0.5f, 208);
            White = Ui.Img("White", Face.transform.parent, Color.clear); White.rectTransform.Place(0, 0, 1, 1);
            Ring = Ui.Kit("Ring", Body, "portrait_ring"); Ring.rectTransform.Place(-0.13f, -0.13f, 1.13f, 1.13f);
            name = Ui.Label("Name", foe.transform, "", 44, Cream, TextAnchor.MiddleLeft).Shade(); name.fontStyle = FontStyle.Bold;
            name.rectTransform.Place(0.25f, 0.66f, 0.62f, 0.95f); name.resizeTextMinSize = 24; // длинные имена вроде «Нетопырь у старого колодца»
            timer = Ui.Label("Timer", foe.transform, "", 30, Soft, TextAnchor.MiddleRight);
            timer.rectTransform.Place(0.63f, 0.66f, 0.965f, 0.95f); timer.resizeTextMinSize = 20; // «Ударит после хода!» длиннее, чем «Удар через 4»
            goal = Ui.Label("Goal", foe.transform, "", 29, Soft, TextAnchor.MiddleLeft); goal.supportRichText = true; goal.rectTransform.Place(0.25f, 0.41f, 0.965f, 0.66f);
            var row = Ui.Rect("Chips", foe.transform); row.Place(0.25f, 0.4f, 0.965f, 0.67f);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 26; hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childForceExpandWidth = hl.childForceExpandHeight = false; hl.childControlWidth = hl.childControlHeight = true;
            for (int i = 0; i < ChipCount; i++) chips.Add(Chip(row, i));
            Bar = new Bar("Hp", foe.transform, new Color(0.8f, 0.24f, 0.15f), new Color(1, 0.85f, 0.6f), 55); Bar.root.rectTransform.Place(0.25f, 0.12f, 0.965f, 0.37f);
            hpText = Ui.Label("HpText", Bar.root.transform, "", 30, Color.white).Shade(); hpText.fontStyle = FontStyle.Bold; hpText.rectTransform.Place(0, 0, 1, 1);
        }

        static (RectTransform, Image, Text, LayoutElement) Chip(Transform row, int i)
        {
            var c = Ui.Rect("Chip" + i, row); var le = c.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = ChipIcon;
            var im = Ui.Img("I", c, Color.white); im.preserveAspect = true; var ir = im.rectTransform;
            ir.anchorMin = ir.anchorMax = new Vector2(0, 0.5f); ir.pivot = new Vector2(0, 0.5f); ir.sizeDelta = Vector2.one * ChipIcon; ir.anchoredPosition = Vector2.zero;
            var t = Ui.Label("T", c, "", 44, Cream, TextAnchor.MiddleLeft).Shade(); t.fontStyle = FontStyle.Bold; t.resizeTextForBestFit = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.rectTransform.Place(0, 0, 1, 1); t.rectTransform.offsetMin = new Vector2(ChipIcon + 10, 0);
            return (c, im, t, le);
        }

        /// <summary>Новый враг: портрет, кольцо босса, полоски с нуля.</summary>
        public void Show(Level L)
        {
            Art.Set(Face, "Portraits/" + L.art, Ui.Circle, Ui.Hex(L.body ?? "#6b5a33"));
            Face.rectTransform.localScale = Vector3.one; Face.color = Color.white;
            Ring.color = L.boss ? BossRing : Color.white;
            Bar.Reset(); Body.localRotation = Quaternion.identity;
        }

        public void Refresh(Battle b, double shownHp)
        {
            var L = b.L;
            name.text = L.name;
            string line = GoalText(b);
            // Когда цель на доске, врага бить не нужно: строка только о цели, слабость видна на карточках героев.
            if (L.goal == null)
            {
                if (L.weak is int w) line += (line != "" ? "   " : "") + Loc.T("ui.weak", $"<color=#{Elem.Hex(w)}><b>{Elem.Name(w)}</b></color>");
                if (L.resist is int rs) line += (line != "" ? "   " : "") + Loc.T("ui.resist", $"<color=#{Elem.Hex(rs)}><b>{Elem.Name(rs)}</b></color>");
            }
            if (b.armorT > 0) line = Loc.T("ui.armor", b.armorT) + " " + line;
            // Во время замаха и оглушения строка говорит только о них.
            if (b.status == "play" && b.tele != null) line = $"<color=#ff9a70><b>{Loc.T("ui.big.tip")}</b></color>";
            else if (b.status == "play" && b.vulnT > 0) line = $"<color=#ffd76a><b>{Loc.T("ui.stun", Db.R.vulnMul, b.vulnT)}</b></color>";
            // Слабость, стойкость и цель — значками: руна ×2, руна ×½, предмет цели и сколько осталось.
            int n = 0; bool special = b.status == "play" && (b.tele != null || b.vulnT > 0) || b.armorT > 0;
            if (!special)
            {
                if (L.goal != null) Chip(n++, GoalIcon(L.goal), ((int)b.GoalLeft()).ToString(), Cream, null);
                if (L.weak is int w2) Chip(n++, "Gems/gem" + w2, "×2", new Color(0.56f, 0.88f, 0.54f), w2);
                if (L.resist is int r2) Chip(n++, "Gems/gem" + r2, "×½", new Color(1, 0.6f, 0.44f), r2);
            }
            for (int k = n; k < chips.Count; k++) chips[k].rt.gameObject.SetActive(false);
            goal.gameObject.SetActive(n == 0);
            goal.text = special ? line : Loc.T("ui.goal.default");
            Bar.Set(L.goal != null ? (float)(b.GoalLeft() / Math.Max(1, b.goalMax)) : (float)(shownHp / b.foeMax));
            timer.text = L.dmg <= 0 ? Loc.T("ui.timer.none") : b.tele != null ? Loc.T("ui.timer.big", b.timer) : b.timer <= 1 ? Loc.T("ui.timer.now") : Loc.T("ui.timer", b.timer);
            timer.color = L.dmg > 0 && (b.timer <= 1 || b.tele != null) ? Danger : Soft;
        }

        void Chip(int i, string icon, string text, Color c, int? gem)
        {
            var x = chips[i]; x.rt.gameObject.SetActive(true);
            if (gem is int g) Art.Gem(x.icon, g); else Art.Set(x.icon, icon, Ui.Circle, Gold);
            x.text.text = text; x.text.color = c;
            x.size.preferredWidth = ChipIcon + 10 + x.text.preferredWidth;
        }

        /// <summary>Каждый кадр: полоска, число на ней, дыхание портрета, вспышка, тревога перед ударом и качание оглушённого босса.</summary>
        public void Tick(Battle b, float dt, float now)
        {
            Bar.Tick(dt);
            // Строку собираем, только когда число изменилось: каждый кадр она давала бы мусор для сборщика.
            int shown = b.L.goal != null ? (int)b.GoalLeft() : Mathf.Max(0, Mathf.CeilToInt(Bar.v * (float)b.foeMax));
            if (shown != shownValue || b.foeMax != shownMax || b.L.goal != shownGoal || Loc.Lang != shownLang)
            {
                shownValue = shown; shownMax = b.foeMax; shownGoal = b.L.goal; shownLang = Loc.Lang;
                hpText.text = b.L.goal != null ? GoalLeftText(b) : $"{shown} / {b.foeMax}";
            }
            Flash = Mathf.MoveTowards(Flash, 0, dt * 5); White.color = new Color(1, 1, 1, 0.75f * Flash);
            if (b.status == "play") Face.rectTransform.localScale = Vector3.one * (1.03f + 0.02f * Mathf.Sin(now * 1.8f));
            // Оглушённый босс качается в золотом свете: самое время бить.
            bool stun = b.status == "play" && b.vulnT > 0, danger = stun || b.status == "play" && b.L.dmg > 0 && (b.timer <= 1 || b.tele != null);
            Body.localRotation = Quaternion.Slerp(Body.localRotation, Quaternion.Euler(0, 0, stun ? 9 * Mathf.Sin(now * 3.2f) : 0), dt * 8);
            Glow.rectTransform.localScale = Vector3.one * (stun ? 1.5f + 0.08f * Mathf.Sin(now * 6) : 1);
            Ring.color = stun ? Color.Lerp(new Color(1, 0.82f, 0.3f), Color.white, 0.3f + 0.3f * Mathf.Sin(now * 6)) : b.L.boss ? BossRing : Color.white;
            Glow.color = new Color(1, stun ? 0.8f : 0.25f, stun ? 0.3f : 0.1f, Mathf.MoveTowards(Glow.color.a, danger ? (stun ? 0.75f : 0.55f) + 0.25f * Mathf.Sin(now * 6) : 0, dt * 3));
        }

        /// <summary>Цель уровня словами: камни, лёд, Тень. Пусто — обычный бой.</summary>
        public static string GoalText(Battle b) =>
            b.L.goal == null ? "" : b.L.goal == Goal.Rocks ? Loc.T("ui.goal.rocks", b.L.rocks) : Loc.T(b.L.goal == Goal.Ice ? "ui.goal.ice" : "ui.goal.shadow");

        public static string GoalLeftText(Battle b) =>
            b.L.goal == Goal.Rocks ? Loc.T("ui.left.rocks", (int)b.GoalLeft()) : Loc.T(b.L.goal == Goal.Ice ? "ui.left.ice" : "ui.left.shadow", (int)b.GoalLeft());

        static string GoalIcon(string g) => g == Goal.Ice ? "Obj/ice1" : g == Goal.Shadow ? "Obj/shadow" : "Obj/rock";
    }
}
