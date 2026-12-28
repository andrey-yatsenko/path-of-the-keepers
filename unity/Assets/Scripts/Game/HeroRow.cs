using System;
using System.Collections.Generic;
using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;
using static Keepers.Game.Palette;
using static Keepers.Game.Widgets;

namespace Keepers.Game
{
    /// <summary>Карточка героя: портрет с кольцом заряда, сила умения, «Нажми!» или «Ранен».</summary>
    sealed class HeroCard
    {
        public RectTransform card; public Button button; public Image face, ring, glow, frame, pill; public Text name, act, info, pillText, tag; public Image icon, tagBg;
        public Image por, panel; public string who; public bool hurt; public Color color; public float charge, shown, pulse = 1; public bool ready, hint, pair; // pair — вместе с уже сработавшим умением выйдет парный приём
        /// <summary>Звёзды открытых навыков своей строкой внизу карточки, чтобы не закрывали имя; skill — сколько их горит сейчас.</summary>
        public readonly Image[] stars = new Image[SkillStars]; public int skill = -1;
        public const int SkillStars = 3;

        public void Pulse() => pulse = 0;

        public void Tick(float dt, float now)
        {
            shown = Mathf.MoveTowards(shown, charge, dt * 1.6f); ring.fillAmount = shown;
            ring.color = Color.Lerp(color, hurt ? new Color(0.2f, 0.18f, 0.18f) : Color.white, hurt ? 0.7f : 0.15f);
            pulse = Mathf.Min(1, pulse + dt / 0.25f);
            hint &= ready; bool call = hint || pair;
            float beat = ready ? 0.5f + 0.5f * Mathf.Sin(now * (call ? 9 : 5)) : 0;
            // Подсказка: карточка мигает заметно сильнее обычной готовности.
            ((RectTransform)face.transform.parent).localScale = Vector3.one * (1 + 0.1f * Mathf.Sin(pulse * Mathf.PI) + (call ? 0.12f : 0.03f) * beat);
            glow.color = Vfx.Fade(call ? Color.Lerp(color, Color.white, 0.35f) : color, call ? 0.55f + 0.45f * beat : ready ? 0.45f + 0.35f * beat : 0.35f * (1 - pulse));
            frame.color = new Color(1, 1, 1, ready ? 0.8f + 0.2f * beat : 0); info.color = Ink;
            pill.rectTransform.localScale = Vector3.one * (1 + 0.05f * beat);
        }
    }

    /// <summary>Ряд героев отряда внизу экрана боя: строит карточки и показывает заряд, раны и слабость врага.</summary>
    sealed class HeroRow
    {
        static readonly string[] Icons = { "arrow", "shield", "spark", "heart", "hourglass" };
        static readonly Color HurtPill = new Color(0.5f, 0.16f, 0.12f), PillInk = new Color(0.13f, 0.09f, 0.02f);

        const int SmallText = 36; // строки под лентой: крупнее они сольются
        const float MaxStep = 0.235f, Gap = 0.004f; // шире карточка растянула бы рисунок рамки
        int placed; // кто уже расставлен, по биту на героя

        public readonly List<HeroCard> Cards = new List<HeroCard>();
        public readonly RectTransform Root;

        public HeroRow(Transform parent, Action<int> use)
        {
            Root = Ui.Rect("Heroes", parent).Alone(true);
            for (int i = 0; i < Hero.Count; i++) Cards.Add(Card(i, use));
        }

        HeroCard Card(int i, Action<int> use)
        {
            var h = new HeroCard { color = Elem.Bright(i) };
            var slot = Ui.Rect("Hero" + i, Root); h.card = slot; // место задаёт Arrange
            h.glow = Ui.Img("Glow", slot, Color.clear, Ui.Glow); h.glow.rectTransform.Place(-0.3f, -0.15f, 1.3f, 1.25f);
            var p = Ui.Kit("Panel", slot, "card_wood"); p.rectTransform.Place(0, 0, 1, 1); h.button = Clickable(p, () => use(i));
            h.frame = Ui.Kit("Ready", p.transform, "card_gold"); h.frame.rectTransform.Place(-0.05f, -0.035f, 1.05f, 1.035f); h.frame.color = Color.clear;
            h.face = Portrait(p.transform, out var holder); Square(holder, 0.5f, 0.795f, 150); 
            h.panel = p; h.por = h.face; h.face = Wrap(holder);
            var track = Ui.Img("Track", holder, new Color(0.03f, 0.06f, 0.05f), Ui.Ring); track.rectTransform.Place(-0.03f, -0.03f, 1.03f, 1.03f);
            h.ring = Ui.Img("Ring", holder, Color.Lerp(Elem.Main(i), Color.white, 0.15f), Ui.Ring); h.ring.rectTransform.Place(-0.03f, -0.03f, 1.03f, 1.03f);
            h.ring.type = Image.Type.Filled; h.ring.fillMethod = Image.FillMethod.Radial360; h.ring.fillOrigin = (int)Image.Origin360.Top; h.ring.fillAmount = 0;
            var gem = Ui.Img("Gem", holder, Color.white); Art.Gem(gem, i); Square(gem.rectTransform, 0.95f, 0.84f, 52);
            for (int k = 0; k < HeroCard.SkillStars; k++) { h.stars[k] = Ui.Img("Star" + k, p.transform, Color.white); h.stars[k].preserveAspect = true; Square(h.stars[k].rectTransform, 0.5f + (k - 1) * 0.2f, 0.072f, 32); }
            h.name = Ui.Label("Name", p.transform, "", 32, Ink); h.name.Bold(); h.name.rectTransform.Place(0.1f, 0.35f, 0.9f, 0.53f); h.name.resizeTextMinSize = 24; // ровная часть ленты, без завитков
            h.act = Ui.Label("Act", p.transform, "", 26, Ink); h.act.rectTransform.Place(0.17f, 0.215f, 0.83f, 0.365f); h.act.resizeTextMinSize = 24; h.act.resizeTextMaxSize = SmallText;
            h.icon = Ui.Img("Icon", p.transform, h.color); Art.Set(h.icon, "Icons/" + Icons[i], Ui.Circle, h.color);
            h.icon.preserveAspect = true; Square(h.icon.rectTransform, 0.3f, 0.19f, 42);
            h.info = Ui.Label("Info", p.transform, "", 28, Cream, TextAnchor.MiddleLeft); h.info.Bold(); h.info.rectTransform.Place(0.44f, 0.115f, 0.9f, 0.265f); h.info.resizeTextMaxSize = SmallText;
            h.pill = Ui.Img("Pill", p.transform, Gold, Ui.Rounded); h.pill.pixelsPerUnitMultiplier = 1.6f; h.pill.rectTransform.Place(0.1f, 0.125f, 0.9f, 0.245f);
            h.pillText = Ui.Label("T", h.pill.transform, Loc.T("ui.tap"), 27, PillInk); h.pillText.Bold(); h.pillText.resizeTextMinSize = 20; h.pillText.rectTransform.Place(0.05f, 0, 0.95f, 1);
            h.tagBg = Ui.Img("Tag", p.transform, Color.green, Ui.Rounded); h.tagBg.pixelsPerUnitMultiplier = 1.8f; h.tagBg.rectTransform.Place(-0.03f, 0.87f, 0.3f, 1.02f);
            h.tag = Ui.Label("T", h.tagBg.transform, "", 26, Color.white); h.tag.Bold(); h.tag.rectTransform.Place(0, 0, 1, 1);
            return h;
        }

        /// <summary>Показывает заряд, раны и метки ×2 / ×½. ready — вызывается для героя, который только что зарядился.</summary>
        public void Refresh(Battle b, int shownParty, Action ready)
        {
            var L = b.L; Arrange(b);
            for (int i = 0; i < Hero.Count; i++)
            {
                var h = Cards[i]; int need = b.Need(i);
                bool here = Shows(b, i); h.card.gameObject.SetActive(here); if (!here) { h.ready = false; continue; }
                bool hurt = b.Wounded(i, shownParty), was = h.ready; h.ready = !hurt && b.charge[i] >= need && b.status == "play";
                if (h.ready && !was) ready();
                h.pair = h.ready && b.PairWith(i) != null;
                h.charge = Mathf.Clamp01((float)b.charge[i] / need);
                Identity(b, i, h);
                bool number = !h.ready && !hurt;
                h.pill.gameObject.SetActive(h.ready || hurt); h.info.gameObject.SetActive(number); h.icon.gameObject.SetActive(number);
                h.pill.color = hurt ? HurtPill : Gold; h.pillText.text = Loc.T(hurt ? "ui.wounded" : "ui.tap"); h.pillText.color = hurt ? Cream : PillInk;
                h.hurt = hurt; h.panel.color = hurt ? new Color(0.6f, 0.58f, 0.6f) : Color.white; h.por.color = hurt ? new Color(0.36f, 0.34f, 0.36f) : Color.white;
                h.info.text = Power(b, i);
                Stars(h, b.Sk(i));
                bool open = !b.Shielded, weak = open && L.weak == i, res = open && L.resist == i;
                h.tagBg.gameObject.SetActive(weak || res); h.tag.text = weak ? "×2" : "×½"; h.tagBg.color = weak ? new Color(0.2f, 0.5f, 0.2f) : new Color(0.4f, 0.32f, 0.25f);
            }
        }

        /// <summary>Видна ли карточка: герой в отряде, и если он только что пришёл посреди хода — его уже встретили (Meet), а не раньше, посреди каскада.</summary>
        public static bool Shows(Battle b, int i) => b.InParty(i) && b.newcomer != i;

        /// <summary>Сколько карточек в ряду.</summary>
        public static int Count(Battle b)
        {
            int count = 0;
            for (int i = 0; i < Hero.Count; i++) if (Shows(b, i)) count++;
            return count;
        }

        /// <summary>Карточки тех, кто в отряде, стоят по центру ряда. Кого ещё не встретили, игрок не видит.</summary>
        void Arrange(Battle b)
        {
            int count = 0, who = 0;
            for (int i = 0; i < Hero.Count; i++) if (Shows(b, i)) { count++; who |= 1 << i; }
            if (count == 0 || who == placed) return;
            placed = who;
            float step = Mathf.Min(MaxStep, 1f / count), x = (1 - step * count) / 2;
            for (int i = 0; i < Hero.Count; i++)
            {
                if (!Shows(b, i)) continue;
                Cards[i].card.Place(x + Gap, 0, x + step - Gap, 1); x += step;
            }
        }

        /// <summary>Кто стоит на этом месте: герой или попутчик.</summary>
        static void Identity(Battle b, int i, HeroCard h)
        {
            var guest = b.Guest(i); string who = guest?.id ?? "hero";
            if (who == h.who) return;
            h.who = who;
            Art.Set(h.por, "Portraits/" + (guest?.art ?? Db.D.Heroes[i].art), Ui.Circle, Elem.Main(i));
            string name = b.NameOf(i); h.name.text = name.Substring(name.LastIndexOf(' ') + 1); // «Старый Пёс» на ленте — просто «Пёс»: целиком вышло бы слишком мелко
            h.act.text = b.HeroTag(i);
            foreach (var star in h.stars) star.gameObject.SetActive(guest == null);
        }

        /// <summary>Сила умения числом; у лечения и времени с плюсом.</summary>
        static string Power(Battle b, int i) => (i == Hero.Jessica || i == Hero.Charles && b.Guest(i) == null ? "+" : "×") + b.HeroPower(i);

        static void Stars(HeroCard h, int skill)
        {
            if (skill == h.skill) return;
            h.skill = skill;
            for (int k = 0; k < HeroCard.SkillStars; k++) Art.Set(h.stars[k], k < skill ? "Kit/star_on2" : "Kit/star_off2", Ui.Star, Gold);
        }

        public void Interactable(bool on) { foreach (var h in Cards) h.button.interactable = on; }

        public void Tick(float dt, float now) { foreach (var h in Cards) h.Tick(dt, now); }
    }
}
