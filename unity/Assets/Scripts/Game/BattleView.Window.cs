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
    /// <summary>Одно окно на все случаи (итог боя, магазин, навыки, настройки), всплывающие сообщения и реплики.</summary>
    public sealed partial class BattleView
    {
        static readonly Color Green = new Color(0.24f, 0.5f, 0.27f), Amber = new Color(0.72f, 0.53f, 0.15f);

        /// <summary>Строка окна: кнопка (если есть fn) или просто запись списка.</summary>
        sealed class Item
        {
            public string title, desc, icon, right, rightIcon; public Action fn; public bool off, on; public float progress = -1; public int dots = -1, dotsMax; public Color? color;
        }

        Image modalDim; RectTransform modalCard; Text modalText; ScrollRect modalScroll; Action modalOut; Func<string> modalLive;
        bool ModalOpen => modalDim != null && modalDim.gameObject.activeSelf;

        void BuildModal(Transform parent)
        {
            modalDim = Ui.Img("Window", parent, new Color(0.01f, 0.03f, 0.02f, 0.8f)); modalDim.Alone(true); modalDim.rectTransform.Place(0, 0, 1, 1);
            Clickable(modalDim, () => modalOut?.Invoke());
            modalDim.GetComponent<Button>().transition = Selectable.Transition.None;
            modalDim.gameObject.SetActive(false);
        }

        void CloseModal() { modalLive = null; modalDim.gameObject.SetActive(false); Touch(); if (screen == "" && b != null && b.status == "play" && !busy) AnnounceSkills(); }

        static RectTransform Column(Transform parent, float gap, int pad = 0)
        {
            var r = Ui.Rect("Column", parent); var g = r.gameObject.AddComponent<VerticalLayoutGroup>();
            g.spacing = gap; g.padding = new RectOffset(pad, pad, pad, pad); g.childControlWidth = g.childControlHeight = true; g.childForceExpandWidth = true; g.childForceExpandHeight = false;
            return r;
        }
        static T Sized<T>(T c, float w, float h) where T : Component { var e = c.gameObject.AddComponent<LayoutElement>(); if (w > 0) e.minWidth = e.preferredWidth = w; e.minHeight = e.preferredHeight = h; return c; }
        static Text Para(Transform parent, string s, int size, Color c, TextAnchor a = TextAnchor.MiddleLeft)
        {
            var t = Ui.Label("Text", parent, s, size, c, a); t.resizeTextForBestFit = false; t.verticalOverflow = VerticalWrapMode.Overflow; t.supportRichText = true; return t;
        }
        /// <summary>Цвета в тексте подобраны для тёмного дерева; на пергаменте берём их тёмные пары.</summary>
        static string OnPaper(string s) => Rich(s).Replace("#8fe08a", "#2f6b22").Replace("#ff9a70", "#a8321a");
        static string Rich(string s) => (s ?? "").Replace("<em>", "<b>").Replace("</em>", "</b>");

        /// <summary>На сколько звёзды победы могут вылезти за край списка, пока влетают.</summary>
        static readonly Vector4 StarRoom = new Vector4(-90, 0, -90, -140);

        /// <param name="btn">Кнопка внизу; null — без неё.</param>
        /// <param name="stars">0–3 звезды с анимацией, −1 — без звёзд.</param>
        /// <param name="tapOut">Нажатие мимо окна работает как кнопка внизу.</param>
        /// <param name="pic">Рисует картинку под заголовком (высота 170).</param>
        /// <param name="keep">Окно то же самое, обновились числа: без анимации и с той же прокруткой.</param>
        void Window(string title, string text, List<Item> items, string btn, Action fn, int stars = -1, bool tapOut = false, Action<RectTransform> pic = null, bool keep = false)
        {
            float scroll = keep && modalScroll != null ? modalScroll.content.anchoredPosition.y : 0;
            if (modalCard != null) { modalCard.gameObject.SetActive(false); Destroy(modalCard.gameObject); }
            modalLive = null; modalOut = tapOut ? fn : null;
            modalDim.gameObject.SetActive(true);
            var card = Ui.Kit("Card", modalDim.transform, "panel_parchment"); card.pixelsPerUnitMultiplier = 1 / 1.65f; card.raycastTarget = true; modalCard = card.rectTransform;
            modalCard.anchorMin = modalCard.anchorMax = new Vector2(0.5f, 0.5f); modalCard.sizeDelta = new Vector2(1000, 1000);
            const float top = 148, side = 98; float foot = btn != null ? 190 : 78;
            var view = Ui.Img("View", modalCard, Color.clear); view.raycastTarget = true; view.rectTransform.Place(0, 0, 1, 1); view.rectTransform.offsetMin = new Vector2(side, foot); view.rectTransform.offsetMax = new Vector2(-side, -top);
            var mask = view.gameObject.AddComponent<RectMask2D>();
            var body = Column(view.transform, 18); body.anchorMin = new Vector2(0, 1); body.anchorMax = Vector2.one; body.pivot = new Vector2(0.5f, 1); body.sizeDelta = Vector2.zero;
            body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            modalScroll = view.gameObject.AddComponent<ScrollRect>(); modalScroll.viewport = view.rectTransform; modalScroll.content = body; modalScroll.horizontal = false; modalScroll.scrollSensitivity = 40; modalScroll.movementType = ScrollRect.MovementType.Clamped;

            var starIm = new Image[3];
            if (stars >= 0)
            {
                var row = Sized(Ui.Rect("Stars", body), 0, 206); mask.padding = StarRoom; // звёзды влетают крупными, край окна их не режет
                for (int i = 0; i < 3; i++)
                {
                    var off = Ui.Img("Star", row, Color.white); Art.Set(off, "Kit/star_off", Ui.Star, Pit); Square(off.rectTransform, 0.5f + (i - 1) * 0.23f, i == 1 ? 0.54f : 0.44f, i == 1 ? 184 : 150);
                    starIm[i] = Ui.Img("On", off.transform, Color.white); Art.Set(starIm[i], "Kit/star_on", Ui.Star, Gold); starIm[i].rectTransform.Place(-0.04f, -0.06f, 1.04f, 1.06f); starIm[i].enabled = false;
                }
            }
            // Заголовок — на ленте панели; длинный сам уменьшается.
            // заголовок только на ровной части ленты, не на завитках
            var head = Ui.Label("Title", modalCard, title, 40, Ink); head.Bold(); var hr = head.rectTransform; hr.anchorMin = new Vector2(0.25f, 1); hr.anchorMax = new Vector2(0.75f, 1); head.resizeTextMinSize = 26; hr.offsetMin = new Vector2(0, -86); hr.offsetMax = new Vector2(0, -16);
            if (pic != null) pic(Sized(Ui.Rect("Pic", body), 0, 170));
            var words = Column(body, 0); words.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(26, 26, 0, 0); words.gameObject.SetActive(!string.IsNullOrEmpty(text)); // не на узоре пергамента
            modalText = Para(words, OnPaper(text), 36, Ink, TextAnchor.MiddleCenter);
            if (items != null) foreach (var it in items) Row(body, it);
            if (btn != null)
            {
                var b2 = Ui.Btn("Main", modalCard, btn, "btn_gold", 110, () => { sfx.Play("click"); fn(); }, 42); var r = (RectTransform)b2.transform;
                r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(1, 0); r.offsetMin = new Vector2(190, 66); r.offsetMax = new Vector2(-190, 176);
            }
            Canvas.ForceUpdateCanvases(); LayoutRebuilder.ForceRebuildLayoutImmediate(body);
            float max = ((RectTransform)canvas.transform).rect.height - 160;
            modalCard.sizeDelta = new Vector2(1000, Mathf.Min(max, body.rect.height + foot + top + 14));
            body.anchoredPosition = new Vector2(0, scroll);
            if (modalCard.sizeDelta.y >= max) mask.padding = Vector4.zero; // окно листается: под заголовком ничего не должно торчать
            if (keep) { for (int i = 0; i < stars; i++) starIm[i].enabled = true; return; }
            var c = modalCard; vfx.Tween(c, 0.3f, t => c.localScale = Vector3.one * Mathf.LerpUnclamped(0.75f, 1, Ease.Back(t)));
            for (int i = 0; i < stars; i++)
            {
                var im = starIm[i]; int k = i;
                vfx.Tween(im, 0.35f, t => { im.enabled = true; im.rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(2.2f, 1, Ease.Back(t)); }, () => { sfx.Play("ready", 1 + k * 0.15f); vfx.Burst(vfx.At(im), 4, 14); }, 0.3f + i * 0.25f);
            }
        }

        void Row(Transform body, Item it)
        {
            var bg2 = Ui.Kit("Row", body, it.off ? "btn_wood_dark" : it.color == Green ? "btn_green" : it.color == Amber ? "btn_gold" : it.color != null ? "btn_red" : it.fn != null ? "btn_blue" : "btn_wood_dark"); bg2.pixelsPerUnitMultiplier = 0.85f; if (it.on) bg2.Frame(Gold);
            var g = bg2.gameObject.AddComponent<HorizontalLayoutGroup>(); g.padding = new RectOffset(40, 46, 26, 32); g.spacing = 22; g.childAlignment = TextAnchor.MiddleLeft;
            g.childControlWidth = g.childControlHeight = true; g.childForceExpandWidth = g.childForceExpandHeight = false;
            if (it.on) bg2.transform.Find("Frame").gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            if (it.icon != null)
            {
                var slot = Sized(Ui.Rect("Icon", bg2.transform), 92, 92);
                if (it.icon.StartsWith("Portraits/")) { var f = Portrait(slot, out var h); h.Place(0, 0, 1, 1); Art.Set(f, it.icon, Ui.Circle, Gold); }
                else { var im = Ui.Img("I", slot, Color.white); im.rectTransform.Place(0.05f, 0.05f, 0.95f, 0.95f); im.preserveAspect = true; Art.Set(im, it.icon, Ui.Circle, Gold); }
            }
            var col = Column(bg2.transform, 4); var le = col.gameObject.AddComponent<LayoutElement>(); le.flexibleWidth = 1; le.minWidth = 100; le.preferredWidth = 100; le.minHeight = 70;
            col.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            bool lone = it.desc == null && it.icon == null && it.right == null;
            var t = Para(col, it.title, lone ? 42 : 37, it.off ? Cream : Color.white, lone ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft); t.Bold();
            if (it.dots >= 0)
            {
                var d = Sized(Ui.Rect("Dots", col), 0, 26);
                for (int i = 0; i < it.dotsMax; i++) { var o = Ui.Img("D", d, i < it.dots ? Gold : Pit, Ui.Circle); o.rectTransform.anchorMin = o.rectTransform.anchorMax = new Vector2(0, 0.5f); o.rectTransform.sizeDelta = Vector2.one * 22; o.rectTransform.anchoredPosition = new Vector2(12 + i * 32, 0); }
            }
            if (!string.IsNullOrEmpty(it.desc)) Para(col, Rich(it.desc), 30, Soft);
            if (it.progress >= 0)
            {
                var p = Sized(Ui.Img("Bar", col, Pit, Ui.Rounded), 0, 18); p.pixelsPerUnitMultiplier = 3;
                if (it.progress > 0) { var f = Ui.Img("F", p.transform, Gold, Ui.Rounded); f.pixelsPerUnitMultiplier = 3; f.rectTransform.Place(0, 0, Mathf.Max(0.04f, Mathf.Clamp01(it.progress)), 1); }
            }
            if (it.right != null) { var r = Para(bg2.transform, it.right, 38, it.off ? Soft : Gold, TextAnchor.MiddleRight); r.Bold(); r.horizontalOverflow = HorizontalWrapMode.Overflow; }
            if (it.rightIcon != null) { var slot = Sized(Ui.Rect("Cur", bg2.transform), 50, 50); var im = Ui.Img("I", slot, Color.white); im.rectTransform.Place(0, 0, 1, 1); im.preserveAspect = true; Art.Set(im, "Icons/" + it.rightIcon, Ui.Circle, Gold); if (it.off) im.color = new Color(1, 1, 1, 0.5f); }
            if (it.fn == null) return;
            var bt = Clickable(bg2, () => { sfx.Play("click"); it.fn(); }); bt.interactable = !it.off;
        }

        /* ---------- Всплывающие сообщения ---------- */
        RectTransform toastLayer; readonly Queue<string> toasts = new Queue<string>(); bool toasting;
        void Toast(string s) { toasts.Enqueue(Rich(s)); if (!toasting) NextToast(); }
        void NextToast()
        {
            toasting = toasts.Count > 0; if (!toasting) return;
            var im = Ui.Kit("Toast", toastLayer, "btn_wood", 110); var r = im.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1); r.sizeDelta = new Vector2(920, 156);
            var t = Ui.Label("T", r, toasts.Dequeue(), 34, Cream); t.supportRichText = true; t.rectTransform.Place(0.075f, 0.17f, 0.925f, 0.83f);
            vfx.Tween(im, 2.6f * GameBoot.AnimSpeed, k => r.anchoredPosition = new Vector2(0, Mathf.Lerp(160, -130, Ease.Out(Mathf.Clamp01(k * 9))) + (k > 0.92f ? (k - 0.92f) / 0.08f * 290 : 0)), () => { Destroy(im.gameObject); NextToast(); });
        }

        /* ---------- Реплики ---------- */
        const float BarkFace = 128;
        GameObject bark;

        /// <summary>Реплика на сцене. Герой говорит рядом со своим портретом, враг — в сторону отряда. Новая реплика сменяет прежнюю.</summary>
        /// <param name="who">−1 — враг, 0–4 — герой: он ещё и подаёт голос.</param>
        /// <param name="hurt">Голос не бодрый, а жалобный.</param>
        void Bark(int who, string text, bool hurt = false)
        {
            if (string.IsNullOrEmpty(text) || Overlay || (who >= 0 && !b.InParty(who))) return;
            if (who >= 0) Voice(who, hurt);
            if (bark != null) Destroy(bark);
            var group = Ui.Rect("Bark", root).Alone(); bark = group.gameObject; group.SetSiblingIndex(noteLayer.GetSiblingIndex());
            group.anchorMin = group.anchorMax = group.pivot = Vector2.zero; group.sizeDelta = Vector2.zero;
            group.anchoredPosition = new Vector2(root.rect.width * 0.02f, stage.Root.offsetMin.y + foe.Height + 12);
            float left = 0;
            if (who >= 0)
            {
                var face = Portrait(group, out var holder); Art.Set(face, "Portraits/" + FigureOf(who), Ui.Circle, Elem.Main(who)); left = BarkFace * 0.8f;
                holder.anchorMin = holder.anchorMax = Vector2.zero; holder.sizeDelta = Vector2.one * BarkFace; holder.anchoredPosition = Vector2.one * (BarkFace * 0.45f);
                var ring = Ui.Img("Ring", holder, Color.Lerp(Elem.Main(who), Color.white, 0.2f), Ui.Ring); ring.rectTransform.Place(0, 0, 1, 1);
            }
            Bubble(group, text, left, tailRight: who < 0);
            var cg = bark.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false; var shown = bark;
            vfx.Tween(group, 2.2f * GameBoot.AnimSpeed, k => { cg.alpha = Mathf.Min(1, k * 12, (1 - k) * 9); group.localScale = Vector3.one * Mathf.Lerp(0.7f, 1, Ease.Out(Mathf.Clamp01(k * 10))); }, () => Destroy(shown));
        }

        /// <param name="left">Отступ слева: место портрета.</param>
        /// <param name="tailRight">Хвостик справа внизу: говорит враг.</param>
        void Bubble(RectTransform parent, string text, float left, bool tailRight)
        {
            var r = Ui.Rect("Text", parent); r.anchorMin = r.anchorMax = r.pivot = Vector2.zero; r.anchoredPosition = new Vector2(left, 30);
            var back = Ui.Kit("Bubble", r, "speech_bubble"); back.rectTransform.Place(0, 0, 1, 1); back.rectTransform.offsetMin = new Vector2(-6, -26); back.rectTransform.offsetMax = new Vector2(6, 6);
            if (tailRight) back.rectTransform.localScale = new Vector3(-1, 1, 1);
            var t = Para(r, text, 32, new Color(0.13f, 0.1f, 0.05f), TextAnchor.MiddleCenter); t.Bold();
            t.rectTransform.Place(0, 0, 1, 1); t.rectTransform.offsetMin = new Vector2(20, 10); t.rectTransform.offsetMax = new Vector2(-20, -10);
            float w = Mathf.Min(root.rect.width * 0.44f, t.preferredWidth + 48); r.sizeDelta = new Vector2(w, 100); r.sizeDelta = new Vector2(w, t.preferredHeight + 30);
        }

        void FoeBark(string kind) { if (Db.D.Raw["barks"]?["foe"]?[b.L.art]?[kind] is JArray a && a.Count > 0) Bark(-1, (string)a[UnityEngine.Random.Range(0, a.Count)]); }
        /// <summary>
        /// Реплика стоящего на лапах героя. Когда часть отряда выбита, берём набор kind + «Down», когда остался один — kind + «Alone»:
        /// раненые молчат, и никто не обращается к ним, как к здоровым.
        /// </summary>
        void HeroBark(string kind)
        {
            int standing = Enumerable.Range(0, Hero.Count).Count(i => b.InParty(i) && !b.Wounded(i));
            string mood = !b.AnyWounded ? "" : standing > 1 ? "Down" : "Alone";
            var said = (BarkLines(kind + mood) ?? BarkLines(kind))?.Where(x => CanSpeak((int)x[0])).ToList();
            if (said == null || said.Count == 0) return;
            var line = said[UnityEngine.Random.Range(0, said.Count)];
            Bark((int)line[0], (string)line[1], hurt: kind == "hurt" || kind == "low");
        }

        /// <summary>Последние слова героя, который выбывает от ран.</summary>
        void WoundBark(int hero)
        {
            if (b.Guest(hero) != null) return;
            var line = BarkLines("wound")?.FirstOrDefault(x => (int)x[0] == hero);
            if (line != null) Bark(hero, (string)line[1], hurt: true);
        }

        static JArray BarkLines(string kind) => Db.D.Raw["barks"]?["heroes"]?[kind] as JArray;
        bool CanSpeak(int hero) => b.InParty(hero) && b.Guest(hero) == null && !b.Wounded(hero);

        void Later(float sec, Action f) { var owner = b; vfx.Tween(this, 0.01f, _ => { }, () => { if (b == owner) f(); }, sec); }
    }
}
