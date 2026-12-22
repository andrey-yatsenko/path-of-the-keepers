using System;
using System.Collections.Generic;
using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;
using static Keepers.Game.Palette;
using static Keepers.Game.Widgets;

namespace Keepers.Game
{
    /// <summary>Плашка врага: портрет, имя, таймер удара, щит, цель или слабости, полоска здоровья или цели.</summary>
    sealed class FoePanel
    {
        const int ChipCount = 2; const float ChipIcon = 66;
        static readonly Color HpFill = new Color(0.8f, 0.24f, 0.15f), ShieldFill = new Color(0.36f, 0.6f, 0.82f), HpLag = new Color(1, 0.85f, 0.6f), ShieldLag = new Color(0.75f, 0.9f, 1);
        const float HurtTime = 0.45f;
        static readonly Color Danger = new Color(1, 0.5f, 0.35f), BossRing = new Color(1, 0.55f, 0.42f);

        public readonly Image Face, White, Ring, Glow;
        public readonly RectTransform Body;
        public readonly Bar Bar;
        public readonly FoeShield Shield;
        /// <summary>Вспышка после удара по врагу: 1 — только что, гаснет сама.</summary>
        public float Flash;
        string art; bool rage; float hurt; int left;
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
            Shield = new FoeShield(Body);
            name = Ui.Label("Name", foe.transform, "", 44, Cream, TextAnchor.MiddleLeft).Shade(); name.fontStyle = FontStyle.Bold;
            name.rectTransform.Place(0.25f, 0.66f, 0.62f, 0.95f); name.resizeTextMinSize = 24; // длинные имена вроде «Нетопырь у старого колодца»
            timer = Ui.Label("Timer", foe.transform, "", 30, Soft, TextAnchor.MiddleRight);
            timer.rectTransform.Place(0.63f, 0.66f, 0.965f, 0.95f); timer.resizeTextMinSize = 20; // «Ударит после хода!» длиннее, чем «Удар через 4»
            goal = Ui.Label("Goal", foe.transform, "", 29, Soft, TextAnchor.MiddleLeft); goal.supportRichText = true; goal.rectTransform.Place(0.25f, 0.41f, 0.965f, 0.66f);
            var row = Ui.Rect("Chips", foe.transform); row.Place(0.25f, 0.4f, 0.965f, 0.67f);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 26; hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childForceExpandWidth = hl.childForceExpandHeight = false; hl.childControlWidth = hl.childControlHeight = true;
            for (int i = 0; i < ChipCount; i++) chips.Add(Chip(row, i));
            Bar = new Bar("Hp", foe.transform, HpFill, HpLag, 55); Bar.root.rectTransform.Place(0.25f, 0.12f, 0.965f, 0.37f);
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
            art = "Portraits/" + L.art; rage = false; hurt = 0;
            Art.Set(Face, art, Ui.Circle, Ui.Hex(L.body ?? "#6b5a33"));
            Shield.Show(L); Bar.fill.color = L.goal != null ? ShieldFill : HpFill; Bar.lag.color = L.goal != null ? ShieldLag : HpLag;
            Face.rectTransform.localScale = Vector3.one; Face.color = Color.white;
            Ring.color = L.boss ? BossRing : Color.white;
            Bar.Reset(); Body.localRotation = Quaternion.identity;
        }

        /// <summary>Перелом боя: дальше враг злой. false — злого портрета у него нет.</summary>
        public bool Enrage()
        {
            if (Art.Get(art + "_rage") == null) return false;
            rage = true; Mood(); return true;
        }

        /// <summary>Враг получил удар: морщится и отшатывается.</summary>
        public void Hurt() { bool calm = hurt <= 0; hurt = HurtTime; if (calm) Mood(); }

        /// <summary>Лицо по состоянию: больно, злой, спокойный. Пока нет портрета «_hurt», спокойного на миг заменяет злой.</summary>
        void Mood()
        {
            var s = hurt > 0 ? Art.Get(art + "_hurt") : null;
            if (s == null && (rage || hurt > 0)) s = Art.Get(art + "_rage");
            if (s == null) s = Art.Get(art);
            if (s != null) Face.sprite = s;
        }

        /// <param name="shownLeft">Сколько цели осталось на экране: осколки ещё летят к щиту.</param>
        public void Refresh(Battle b, double shownHp, int shownLeft)
        {
            left = shownLeft; float share = shownLeft / Mathf.Max(1f, (float)b.goalMax); Shield.Wear(share);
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
            goal.gameObject.SetActive(n == 0);
            goal.text = line != "" ? line : Loc.T("ui.goal.default"); goal.color = b.Shielded ? Cream : Soft;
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

        /// <summary>Каждый кадр: полоска, число на ней, дыхание портрета, вспышка, тревога перед ударом и качание оглушённого босса.</summary>
        public void Tick(Battle b, float dt, float now)
        {
            Bar.Tick(dt); Shield.Tick(dt, now);
            if (hurt > 0 && (hurt -= dt) <= 0) Mood();
            // Строку собираем, только когда число изменилось: каждый кадр она давала бы мусор для сборщика.
            int shown = b.L.goal != null ? left : Mathf.Max(0, Mathf.CeilToInt(Bar.v * (float)b.foeMax));
            if (shown != shownValue || b.foeMax != shownMax || b.L.goal != shownGoal || Loc.Lang != shownLang)
            {
                shownValue = shown; shownMax = b.foeMax; shownGoal = b.L.goal; shownLang = Loc.Lang;
                hpText.text = b.L.goal != null ? GoalLeftText(b, left) : $"{shown} / {b.foeMax}";
            }
            Flash = Mathf.MoveTowards(Flash, 0, dt * 5); White.color = new Color(1, 1, 1, 0.75f * Flash);
            if (b.status == "play")
            {
                // Дышит, а от удара сплющивается.
                float size = 1.03f + 0.02f * Mathf.Sin(now * 1.8f), squash = 0.16f * Mathf.Max(0, hurt / HurtTime);
                Face.rectTransform.localScale = new Vector3(size * (1 + squash), size * (1 - squash), 1);
            }
            // Оглушённый босс качается в золотом свете: самое время бить.
            bool stun = b.status == "play" && b.vulnT > 0, danger = stun || b.status == "play" && b.L.dmg > 0 && (b.timer <= 1 || b.tele != null);
            Body.localRotation = Quaternion.Slerp(Body.localRotation, Quaternion.Euler(0, 0, stun ? 9 * Mathf.Sin(now * 3.2f) : hurt > 0 ? -12 : 0), dt * 8);
            Glow.rectTransform.localScale = Vector3.one * (stun ? 1.5f + 0.08f * Mathf.Sin(now * 6) : 1);
            Ring.color = stun ? Color.Lerp(new Color(1, 0.82f, 0.3f), Color.white, 0.3f + 0.3f * Mathf.Sin(now * 6)) : b.L.boss ? BossRing : Color.white;
            Glow.color = new Color(1, stun ? 0.8f : 0.25f, stun ? 0.3f : 0.1f, Mathf.MoveTowards(Glow.color.a, danger ? (stun ? 0.75f : 0.55f) + 0.25f * Mathf.Sin(now * 6) : 0, dt * 3));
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
