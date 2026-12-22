using System.Collections.Generic;
using System.Linq;
using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;
using static Keepers.Game.Palette;
using static Keepers.Game.Widgets;

namespace Keepers.Game
{
    /// <summary>Интерфейс боя: раскладка, полоски, карточки героев. Собирается из кода, чтобы жить в git текстом.</summary>
    public sealed partial class BattleView
    {
        Canvas canvas; RectTransform battle, safe, root, topCol, boardFrame, noteLayer; Rect lastSafe;
        Image bg;
        Text title, movesText, partyText, shieldText, copperText, goldText;
        Bar partyBar; Spotlight spotlight;
        FoePanel foe; HeroRow heroRow; BoostRow boostRow;
        List<HeroCard> heroes => heroRow.Cards;
        Image foeFace => foe.Face;
        RectTransform foeBody => foe.Body;
        Image relicIcon => boostRow.RelicIcon;
        readonly List<Image> woundMarks = new List<Image>(), woundRings = new List<Image>();

        /* ---------- Показ ---------- */
        /// <summary>Короткое сообщение плашкой над карточками героев: строки внизу экрана больше нет.</summary>
        /// <summary>Убирает заметку внизу поля: она относится к ходу, который уже прошёл.</summary>
        void ClearNotes() { foreach (Transform c in noteLayer) Destroy(c.gameObject); }

        void Say(string m)
        {
            m = NoTags(m); if (noteLayer == null || string.IsNullOrEmpty(m)) return;
            ClearNotes();
            var im = Ui.Img("Note", noteLayer, new Color(0.05f, 0.04f, 0.02f, 0.88f), Ui.Rounded); im.pixelsPerUnitMultiplier = 1.4f; var r = im.rectTransform;
            var t = Ui.Label("T", r, m, 42, Cream); t.resizeTextForBestFit = false; t.verticalOverflow = VerticalWrapMode.Overflow; t.rectTransform.Place(0, 0, 1, 1); t.rectTransform.offsetMin = new Vector2(28, 12); t.rectTransform.offsetMax = new Vector2(-28, -12);
            float w = Mathf.Min(root.rect.width * 0.98f, t.preferredWidth + 60); r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.pivot = new Vector2(0.5f, 0); r.sizeDelta = new Vector2(w, 10); // растёт вверх, на поле, а не на ряд бустеров
            r.sizeDelta = new Vector2(w, t.preferredHeight + 26); r.anchoredPosition = Vector2.zero;
            var cg = im.gameObject.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false;
            float sec = Mathf.Clamp(m.Length * 0.075f, 2.8f, 6.5f);
            vfx.Tween(im, sec, k => { cg.alpha = Mathf.Min(1, k * sec * 6, (1 - k) * sec * 3); r.anchoredPosition = new Vector2(0, Mathf.Lerp(-20, 0, Ease.Out(Mathf.Clamp01(k * sec * 5)))); }, () => { if (im != null) Destroy(im.gameObject); });
        }

        static string NoTags(string s)
        {
            var sb = new System.Text.StringBuilder(); bool tag = false;
            foreach (char c in s ?? "") if (c == '<') tag = true; else if (c == '>' && tag) tag = false; else if (!tag) sb.Append(c);
            return sb.ToString();
        }

        /// <param name="line">1 — строкой выше: на экране ещё висит плашка каскада.</param>
        Text Banner(string text, Color c, int line = 0) => vfx.Number(vfx.At(boardFrame) + Vector2.up * (150 + 120 * line), text, c, 92, 1.15f * GameBoot.AnimSpeed);

        Text cascadeBanner; string cascadeShown;
        /// <summary>Новый «Каскад ×N» встаёт на место прежнего, а не поверх него.</summary>
        void CascadeBanner(int n)
        {
            if (cascadeBanner != null && cascadeBanner.text == cascadeShown) cascadeBanner.text = "";
            cascadeShown = Loc.T("ui.cascade", n);
            cascadeBanner = Banner(cascadeShown, n >= 4 ? new Color(1, 0.55f, 0.3f) : Gold);
        }

        string GoalText() => FoePanel.GoalText(b);
        string GoalLeftText() => FoePanel.GoalLeftText(b);

        void Hud()
        {
            var L = b.L;
            movesText.text = Mathf.Max(0, b.moves).ToString(); movesText.color = b.moves <= 3 ? new Color(1, 0.5f, 0.35f) : Color.white;
            foe.Refresh(b, shownHp, shownLeft);
            if (copperText != null) { copperText.text = meta.embers.ToString(); goldText.text = meta.gems.ToString(); }
            partyBar.Set((float)shownParty / b.maxP);
            partyText.text = $"{Mathf.Max(0, shownParty)} / {b.maxP}";
            WoundMarks();
            shieldText.text = b.shield > 0 ? Loc.T("ui.shield", b.shield) : "";
            heroRow.Refresh(b, shownParty, () => sfx.Play("ready"));
            // Пустой ряд не оставляет дыры: его место отдаём доске.
            bool heroesOn = L.heroes, boostsOn = L.relic || L.boosters;
            if (heroesOn != showHeroes || boostsOn != showBoosts) { showHeroes = heroesOn; showBoosts = boostsOn; Arrange(); }
            boostRow.Refresh(b, run);
            Buttons();
        }

        /// <summary>Портреты на полоске здоровья: только те, кто в отряде, в порядке, в котором они выбывают.</summary>
        void WoundMarks()
        {
            int hurt = b.WoundedN(shownParty);
            for (int k = 0; k < woundMarks.Count; k++)
            {
                bool on = b.L.heroes && k < b.WoundOrder.Count && HeroRow.Shows(b, b.WoundOrder[k]); woundMarks[k].transform.parent.parent.gameObject.SetActive(on); if (!on) continue;
                int hero = b.WoundOrder[k]; bool down = hurt > k;
                Art.Set(woundMarks[k], "Portraits/" + (b.Guest(hero)?.art ?? Db.D.Heroes[hero].art), Ui.Circle, Elem.Main(hero));
                if (down) woundMarks[k].color = new Color(0.36f, 0.34f, 0.36f);
                woundRings[k].color = down ? new Color(0.55f, 0.16f, 0.12f) : Color.Lerp(Elem.Main(hero), Color.white, 0.15f);
            }
        }

        void Buttons()
        {
            heroRow.Interactable(!busy);
            boostRow.Buttons(busy, aiming);
        }

        void FitSafeArea()
        {
            var s = Screen.safeArea; if (s == lastSafe || Screen.width == 0) return;
            lastSafe = s; foreach (var a in new[] { safe, screenSafe, toastLayer }) if (a != null) a.Place(s.xMin / Screen.width, s.yMin / Screen.height, s.xMax / Screen.width, s.yMax / Screen.height);
            Arrange();
        }

        /// <summary>
        /// Верх (заголовок, враг, отряд) прижат к верху безопасной зоны, низ (герои, реликвия, бустеры) — к низу.
        /// Обе группы рисуются в колонке 9:16, как раньше. Всё место между ними отдаём доске: на высоком iPhone она почти во всю ширину.
        /// </summary>
        void Arrange()
        {
            if (root == null || boardFrame == null || heroRow == null || boostRow == null) return;
            Canvas.ForceUpdateCanvases();
            float W = safe.rect.width, H = safe.rect.height; if (W <= 0 || H <= 0) return;
            float cw = Mathf.Min(W, H * 9 / 16), ch = cw * 16 / 9;
            root.sizeDelta = new Vector2(cw, 0); topCol.sizeDelta = new Vector2(0, ch);
            // Снизу вверх: герои у самого края, над ними реликвия и бустеры, выше доска.
            float y = EdgeGap;
            Row(heroRow.Root, showHeroes, cw, ref y, HeroRowH);
            Row(boostRow.Root, showBoosts, cw, ref y, BoostRowH);
            float top = ch * (1 - TopEdge), bot = y, gap = ch * 0.008f;
            float availH = H - top - bot - 2 * gap, availW = cw * 0.985f;
            float k = Mathf.Min(availW / BoardW, availH / BoardH);
            boardFrame.anchorMin = boardFrame.anchorMax = new Vector2(0.5f, 0); boardFrame.pivot = new Vector2(0.5f, 0.5f);
            boardFrame.sizeDelta = new Vector2(BoardW, BoardH) * k; boardFrame.anchoredPosition = new Vector2(0, bot + (H - top - bot) / 2);
            noteLayer.anchorMin = noteLayer.anchorMax = new Vector2(0.5f, 0); noteLayer.sizeDelta = new Vector2(cw, 0); noteLayer.anchoredPosition = new Vector2(0, bot + gap + 40);
        }
        static void Row(RectTransform row, bool on, float cw, ref float y, float h)
        {
            row.gameObject.SetActive(on); if (!on) return;
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(0.5f, 0);
            row.sizeDelta = new Vector2(cw * RowW, h); row.anchoredPosition = new Vector2(0, y); y += h + RowGap;
        }

        bool showHeroes = true, showBoosts = true;
        const float TopEdge = 0.795f, BoardW = 7 * 118 + 40, BoardH = 8 * 118 + 40;
        // Нижние ряды в единицах холста (ширина колонки 1080): герои и бустеры крупнее, чем были в колонке 9:16.
        const float HeroRowH = 352, BoostRowH = 190, RowGap = 12, EdgeGap = 8, RowW = 0.97f;

        /* ---------- Сборка ---------- */
        void BuildUi()
        {
            var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false); canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = Camera.main; canvas.planeDistance = 10; // частицы Unity рисует камера, поэтому и экран рисует она же
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1080, 1920); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            battle = Ui.Rect("Battle", go.transform); battle.Place(0, 0, 1, 1);
            var back = Ui.Img("Back", battle, new Color(0.03f, 0.06f, 0.045f)); back.rectTransform.Place(0, 0, 1, 1);
            bg = Ui.Img("Bg", battle, Color.white); bg.rectTransform.Place(0, 0, 1, 1);
            var bf = bg.gameObject.AddComponent<AspectRatioFitter>(); bf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; bf.aspectRatio = 1080f / 1920;
            var dim = Ui.Img("Dim", battle, new Color(0.02f, 0.05f, 0.035f, 0.35f)); dim.rectTransform.Place(0, 0, 1, 1);

            // Верх темнее: луна с фона не просвечивает между панелями.
            var shade = Ui.Img("TopShade", battle, new Color(0.03f, 0.05f, 0.04f, 0.5f), Ui.FadeUp); shade.rectTransform.Place(0, 0.62f, 1, 0.8f); shade.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
            var topFill = Ui.Img("TopFill", battle, new Color(0.03f, 0.05f, 0.04f, 0.5f)); topFill.rectTransform.Place(0, 0.8f, 1, 1);

            // Портретная колонка 9:16 внутри безопасной зоны экрана.
            safe = Ui.Rect("Safe", battle); safe.Place(0, 0, 1, 1);
            root = Ui.Rect("Column", safe); root.anchorMin = new Vector2(0.5f, 0); root.anchorMax = new Vector2(0.5f, 1); root.sizeDelta = new Vector2(1080, 0);
            topCol = Ui.Rect("Top", root); topCol.anchorMin = new Vector2(0, 1); topCol.anchorMax = Vector2.one; topCol.pivot = new Vector2(0.5f, 1); topCol.sizeDelta = new Vector2(0, 1920);

            BuildTop();
            foe = new FoePanel(topCol, () => { if (!busy) { sfx.Play("click"); FoeInfo(); } });
            BuildParty(); BuildBoard();
            heroRow = new HeroRow(root, UseHero);
            boostRow = new BoostRow(root, UseRelic, UseBooster);
            noteLayer = Ui.Rect("Notes", root).Alone(); noteLayer.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false; // заметка не мешает нажимать героев и бустеры

            screens = Ui.Rect("Screens", go.transform).Alone(true); screens.Place(0, 0, 1, 1); screens.gameObject.SetActive(false);
            BuildModal(go.transform); spotlight = new Spotlight(go.transform);
            // Слой эффектов выше всего: искры и звёзды видны и поверх окна итога.
            var fx = Ui.Rect("Vfx", go.transform).Alone(); fx.Place(0, 0, 1, 1); vfx = fx.gameObject.AddComponent<Vfx>();
            board.onMade = (x, y, c) => { sfx.Play("forge"); vfx.Gather(CellPos(x, y), Color.Lerp(Elem.Bright(c), Gold, 0.5f), 12, board.CellSize * 1.4f); vfx.Shock(CellPos(x, y), Gold, board.CellSize * 1.9f); vfx.Burst(CellPos(x, y), 4, 7); };
            toastLayer = Ui.Rect("Toasts", go.transform).Alone(); toastLayer.Place(0, 0, 1, 1);
            FitSafeArea(); Canvas.ForceUpdateCanvases();
        }

        void BuildTop()
        {
            var lv = Ui.Kit("Level", topCol, "btn_wood_dark", 77); lv.rectTransform.Place(0.03f, 0.953f, 0.2f, 0.993f);
            title = Ui.Label("Title", lv.transform, "", 40, Cream).Shade(); title.Bold(); title.rectTransform.Place(0, 0, 1, 1); title.Inside();
            Text Coin(string icon, float x0, float x1)
            {
                var p = Ui.Kit("Coin", topCol, "btn_wood_dark", 77); p.rectTransform.Place(x0, 0.953f, x1, 0.993f);
                var im = Ui.Img("I", p.transform, Color.white); im.preserveAspect = true; Art.Set(im, "Icons/" + icon, Ui.Circle, Gold); var r = im.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0, 0.5f); r.sizeDelta = Vector2.one * 42; r.anchoredPosition = new Vector2(47, 0);
                var t = Ui.Label("T", p.transform, "", 40, Cream); t.Bold(); t.resizeTextMinSize = 20; t.rectTransform.Place(0, 0, 1, 1); t.rectTransform.offsetMin = new Vector2(72, 0); t.Inside(); return t;
            }
            copperText = Coin("copper", 0.21f, 0.4f); goldText = Coin("gold", 0.41f, 0.6f);
            var mv = Ui.Kit("Moves", topCol, "btn_wood_dark", 77); mv.rectTransform.Place(0.61f, 0.953f, 0.85f, 0.993f);
            var l = Ui.Label("L", mv.transform, Loc.T("ui.moves"), 30, Soft, TextAnchor.MiddleLeft); l.rectTransform.Place(0, 0, 0.62f, 1); l.Inside();
            movesText = Ui.Label("N", mv.transform, "", 46, Color.white, TextAnchor.MiddleRight); movesText.Bold(); movesText.rectTransform.Place(0.55f, 0, 1, 1); movesText.Inside();
            var gear = Ui.Kit("Settings", topCol, "btn_wood", 77); gear.rectTransform.Place(0.87f, 0.953f, 0.965f, 0.993f);
            var icon = Ui.Img("I", gear.transform, Cream); Art.Set(icon, "Icons/gear", Ui.Gear, Cream); Square(icon.rectTransform, 0.5f, 0.5f, 46);
            Clickable(gear, () => { if (!busy) { sfx.Play("click"); Settings(); } });
        }

        void BuildParty()
        {
            var l = Ui.Label("PartyL", topCol, Loc.T("ui.party"), 30, Cream, TextAnchor.MiddleLeft).Shade(); l.rectTransform.Place(0.04f, 0.797f, 0.16f, 0.826f);
            partyBar = new Bar("Party", topCol, new Color(0.27f, 0.62f, 0.33f), new Color(1, 0.55f, 0.4f), 48); partyBar.root.rectTransform.Place(0.16f, 0.799f, 0.965f, 0.824f);
            partyText = Ui.Label("T", partyBar.root.transform, "", 28, Color.white, TextAnchor.MiddleLeft).Shade(); partyText.Bold(); partyText.rectTransform.Place(0.022f, 0, 0.168f, 1);
            // Портреты на полоске: где полоска кончилась левее портрета, тот герой ранен.
            for (int k = 0; k < Db.R.woundOrder.Length; k++)
            {
                var f = Portrait(partyBar.root.transform, out var p); Square(p, 0.8f - 0.2f * k, 0.5f, 60); woundMarks.Add(f);
                var ring = Ui.Img("Ring", p, Color.white, Ui.Ring); ring.rectTransform.Place(-0.04f, -0.04f, 1.04f, 1.04f); woundRings.Add(ring);
            }
            shieldText = Ui.Label("Shield", partyBar.root.transform, "", 28, Elem.Bright(3), TextAnchor.MiddleRight).Shade(); shieldText.rectTransform.Place(0.843f, 0, 0.98f, 1);
        }

        void BuildBoard()
        {
            const int W = 7, H = 8; const float cell = 118;
            var fr = Ui.Kit("BoardFrame", root, "board").Alone(true); fr.pixelsPerUnitMultiplier = 0.95f; boardFrame = fr.rectTransform;
            boardFrame.anchorMin = boardFrame.anchorMax = new Vector2(0.5f, 0.5f); boardFrame.sizeDelta = new Vector2(W * cell + 40, H * cell + 40); // размер и место задаёт Arrange
            var inner = Ui.Img("Inner", fr.transform, new Color(0.09f, 0.055f, 0.03f), Ui.Rounded); inner.rectTransform.Place(0, 0, 1, 1); inner.rectTransform.offsetMin = Vector2.one * 17; inner.rectTransform.offsetMax = Vector2.one * -17;
            var r = Ui.Rect("Board", inner.transform); r.Place(0, 0, 1, 1); r.offsetMin = Vector2.one * 3; r.offsetMax = Vector2.one * -3;
            board = r.gameObject.AddComponent<BoardView>(); board.Build(W, H, this);
        }
    }
}
