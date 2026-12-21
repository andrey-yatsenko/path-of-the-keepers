using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Keepers.Game
{
    /// <summary>Интерфейс боя: раскладка, полоски, карточки героев. Собирается из кода, чтобы жить в git текстом.</summary>
    public sealed partial class BattleView
    {
        static readonly Color Gold = new Color(0.89f, 0.7f, 0.23f), Cream = new Color(0.95f, 0.92f, 0.84f), Soft = new Color(0.72f, 0.74f, 0.66f);
        static readonly Color PanelColor = new Color(0.085f, 0.165f, 0.125f, 0.93f), Line = new Color(0.24f, 0.36f, 0.29f), Pit = new Color(0.02f, 0.045f, 0.035f);

        /// <summary>Полоска: значение едет плавно, светлый «хвост» догоняет позже и показывает размер удара.</summary>
        sealed class Bar
        {
            public Image root, fill, lag; public float target, v, tail, hold; bool fresh = true;
            public Bar(string name, Transform parent, Color c, Color lagColor)
            {
                root = Ui.Img(name, parent, Pit, Ui.Rounded); root.pixelsPerUnitMultiplier = 1.4f;
                var clip = Ui.Rect("Clip", root.transform); clip.Place(0, 0, 1, 1); clip.offsetMin = Vector2.one * 4; clip.offsetMax = Vector2.one * -4;
                lag = Ui.Img("Lag", clip, lagColor, Ui.Rounded); fill = Ui.Img("Fill", clip, c, Ui.Rounded);
                var shine = Ui.Img("Shine", fill.transform, new Color(1, 1, 1, 0.16f), Ui.Rounded); shine.rectTransform.Place(0, 0.5f, 1, 1);
                root.Frame(Line);
            }
            public void Reset() => fresh = true;
            public void Set(float k)
            {
                k = Mathf.Clamp01(k);
                if (fresh) { v = tail = k; fresh = false; } else if (k < target - 0.001f) hold = 0.35f;
                target = k;
            }
            public void Tick(float dt)
            {
                v = Mathf.Lerp(v, target, 1 - Mathf.Exp(-14 * dt)); if (Mathf.Abs(v - target) < 0.0005f) v = target;
                if ((hold -= dt) <= 0) tail = Mathf.MoveTowards(tail, v, dt * 0.7f);
                if (tail < v) tail = v;
                One(fill, v); One(lag, tail);
            }
            static void One(Image im, float k) { im.enabled = k > 0.004f; im.rectTransform.Place(0, 0, k, 1); for (int i = 0; i < im.transform.childCount; i++) im.transform.GetChild(i).gameObject.SetActive(k > 0.004f); }
        }

        sealed class HeroCard
        {
            public RectTransform card; public Button button; public Image face, ring, glow, frame, pill; public Text name, info, pillText, tag; public Image icon, tagBg;
            public Color color; public float charge, shown, pulse = 1; public bool ready;
            public void Pulse() => pulse = 0;
            public void Tick(float dt, float now)
            {
                shown = Mathf.MoveTowards(shown, charge, dt * 1.6f); ring.fillAmount = shown;
                pulse = Mathf.Min(1, pulse + dt / 0.25f);
                float beat = ready ? 0.5f + 0.5f * Mathf.Sin(now * 5) : 0;
                ((RectTransform)face.transform.parent).localScale = Vector3.one * (1 + 0.1f * Mathf.Sin(pulse * Mathf.PI) + 0.03f * beat);
                glow.color = Vfx.Fade(color, ready ? 0.45f + 0.35f * beat : 0.35f * (1 - pulse));
                frame.color = ready ? Color.Lerp(Gold, Color.white, beat * 0.4f) : Line;
                pill.rectTransform.localScale = Vector3.one * (1 + 0.05f * beat);
            }
        }

        sealed class BoostBtn { public Button button; public Image icon, frame; public Text count, name; }

        Canvas canvas; RectTransform safe, root, boardFrame, heroRow, foeBody, resultCard; Rect lastSafe;
        Image bg, foeFace, foeRing, foeWhite, foeDanger, relicIcon, relicGlow, resultDim;
        Text title, foeName, foeGoal, foeHpText, foeTimer, movesText, partyText, shieldText, msgText, relicText;
        Bar foeBar, partyBar, relicBar; float foeFlash;
        readonly List<HeroCard> heroes = new List<HeroCard>();
        readonly Dictionary<string, BoostBtn> boosts = new Dictionary<string, BoostBtn>();
        Button relicBtn, resultMain, resultExtra; GameObject resultPanel; Text resultTitle, resultText; readonly Image[] resultStars = new Image[3];

        /* ---------- Показ ---------- */
        void Say(string m) => msgText.text = Regex.Replace(m ?? "", "<.*?>", "");

        void Banner(string text, Color c) => vfx.Number(vfx.At(boardFrame) + Vector2.up * 150, text, c, 92, 1.15f);

        static string Hex(int c) => ColorUtility.ToHtmlStringRGB(Color.Lerp(Elem.Main(c), Color.white, 0.25f));

        void Hud()
        {
            var L = b.L; bool flies = L.goal == "flies";
            movesText.text = Mathf.Max(0, b.moves).ToString(); movesText.color = b.moves <= 3 ? new Color(1, 0.5f, 0.35f) : Color.white;
            foeName.text = L.name;
            string goal = flies ? Loc.T("ui.goal.flies", L.flies) : "";
            if (L.weak is int w) goal += (goal != "" ? "   " : "") + Loc.T("ui.weak", $"<color=#{Hex(w)}><b>{ColorName(w)}</b></color>");
            if (L.resist is int rs) goal += (goal != "" ? "   " : "") + Loc.T("ui.resist", $"<color=#{Hex(rs)}><b>{ColorName(rs)}</b></color>");
            if (b.armorT > 0) goal = Loc.T("ui.armor", b.armorT) + " " + goal;
            foeGoal.text = goal != "" ? goal : Loc.T("ui.goal.default");
            foeBar.Set(flies ? 1 - (float)b.fliesGot / L.flies : (float)(shownHp / b.foeMax));
            foeTimer.text = L.dmg <= 0 ? Loc.T("ui.timer.none") : b.timer <= 1 ? Loc.T("ui.timer.now") : Loc.T("ui.timer", b.timer);
            foeTimer.color = L.dmg > 0 && b.timer <= 1 ? new Color(1, 0.5f, 0.35f) : Soft;
            partyBar.Set((float)shownParty / b.maxP);
            partyText.text = $"{Mathf.Max(0, shownParty)} / {b.maxP}";
            shieldText.text = b.shield > 0 ? Loc.T("ui.shield", b.shield) : "";
            for (int i = 0; i < 5; i++)
            {
                var h = heroes[i]; int need = b.Need(i);
                h.card.gameObject.SetActive(L.heroes != false);
                bool was = h.ready; h.ready = L.heroes != false && b.charge[i] >= need && b.status == "play";
                if (h.ready && !was) sfx.Play("ready");
                h.charge = Mathf.Clamp01((float)b.charge[i] / need);
                h.pill.gameObject.SetActive(h.ready); h.info.gameObject.SetActive(!h.ready); h.icon.gameObject.SetActive(!h.ready);
                h.info.text = i == 0 ? $"{b.JeffN()}×{Mathf.RoundToInt((float)(b.JeffA() * b.Mult(0)))}" : i == 1 ? b.NickShield().ToString() : i == 2 ? b.SemN().ToString() : i == 3 ? "+" + b.HealAmt() : "+" + b.StealN();
                bool weak = L.weak == i, res = L.resist == i;
                h.tagBg.gameObject.SetActive(weak || res); h.tag.text = weak ? "×2" : "×½"; h.tagBg.color = weak ? new Color(0.2f, 0.5f, 0.2f) : new Color(0.4f, 0.32f, 0.25f);
            }
            relicBtn.gameObject.SetActive(L.relic != false);
            relicBar.Set((float)(b.relic / 100));
            relicText.text = b.RelicSpent() ? Loc.T("ui.relic.spent") : b.relic >= 100 ? Loc.T("ui.relic.ready") : Loc.T("ui.relic", (int)b.relic);
            foreach (var kv in boosts)
            {
                kv.Value.button.gameObject.SetActive(L.boosters != false);
                kv.Value.count.text = run.Boost(kv.Key).ToString();
            }
            Buttons();
        }

        void Buttons()
        {
            foreach (var h in heroes) h.button.interactable = h.ready && !busy;
            relicBtn.interactable = !busy && b.relic >= 100 && !b.RelicSpent();
            foreach (var kv in boosts)
            {
                bool ok = b.CanBoost(kv.Key); var x = kv.Value; bool on = hammerMode && kv.Key == "hammer";
                x.button.interactable = ok && !busy;
                x.icon.color = Vfx.Fade(Gold, ok ? 1 : 0.35f); x.name.color = Vfx.Fade(Cream, ok ? 1 : 0.4f); x.frame.color = on ? Gold : Line;
            }
        }

        void FitSafeArea()
        {
            var s = Screen.safeArea; if (s == lastSafe || Screen.width == 0) return;
            lastSafe = s; safe.Place(s.xMin / Screen.width, s.yMin / Screen.height, s.xMax / Screen.width, s.yMax / Screen.height);
        }

        /* ---------- Сборка ---------- */
        static Button Clickable(Image im, System.Action a)
        {
            im.raycastTarget = true; var bt = im.gameObject.AddComponent<Button>(); bt.targetGraphic = im;
            var cs = bt.colors; cs.disabledColor = Color.white; cs.pressedColor = new Color(0.75f, 0.75f, 0.75f); cs.fadeDuration = 0.06f; bt.colors = cs;
            bt.onClick.AddListener(() => a()); return bt;
        }

        /// <summary>Круглый портрет: маска режет квадратную картинку, кольцо прикрывает край.</summary>
        static Image Portrait(Transform parent, out RectTransform holder)
        {
            holder = Ui.Rect("Portrait", parent);
            var mask = Ui.Img("Mask", holder, Color.white, Ui.Circle); mask.rectTransform.Place(0.05f, 0.05f, 0.95f, 0.95f); mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var face = Ui.Img("Face", mask.transform, Color.white); face.rectTransform.Place(0, 0, 1, 1);
            return face;
        }

        static void Square(RectTransform r, float cx, float cy, float size) { r.anchorMin = r.anchorMax = new Vector2(cx, cy); r.sizeDelta = Vector2.one * size; r.anchoredPosition = Vector2.zero; }

        void BuildUi()
        {
            var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false); canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1080, 1920); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var back = Ui.Img("Back", go.transform, new Color(0.03f, 0.06f, 0.045f)); back.rectTransform.Place(0, 0, 1, 1);
            bg = Ui.Img("Bg", go.transform, Color.white); bg.rectTransform.Place(0, 0, 1, 1);
            var bf = bg.gameObject.AddComponent<AspectRatioFitter>(); bf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; bf.aspectRatio = 1080f / 1920;
            var dim = Ui.Img("Dim", go.transform, new Color(0.02f, 0.05f, 0.035f, 0.35f)); dim.rectTransform.Place(0, 0, 1, 1);

            // Верх темнее: луна с фона не просвечивает между панелями.
            var shade = Ui.Img("TopShade", go.transform, new Color(0.03f, 0.07f, 0.055f, 1), Ui.FadeUp); shade.rectTransform.Place(0, 0.62f, 1, 0.8f); shade.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
            var topFill = Ui.Img("TopFill", go.transform, new Color(0.03f, 0.07f, 0.055f, 1)); topFill.rectTransform.Place(0, 0.8f, 1, 1);

            // Портретная колонка 9:16 внутри безопасной зоны экрана.
            safe = Ui.Rect("Safe", go.transform); safe.Place(0, 0, 1, 1);
            root = Ui.Rect("Column", safe); root.Place(0, 0, 1, 1);
            var fit = root.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = 9f / 16;

            BuildTop(); BuildFoe(); BuildParty(); BuildBoard(); BuildHeroes(); BuildBottom();

            BuildResult(go.transform); BuildSettings(go.transform);
            // Слой эффектов выше всего: искры и звёзды видны и поверх окна итога.
            var fx = Ui.Rect("Vfx", go.transform); fx.Place(0, 0, 1, 1); vfx = fx.gameObject.AddComponent<Vfx>();
            board.onMade = (x, y, c) => { vfx.Shock(CellPos(x, y), Gold, board.CellSize * 1.9f); vfx.Burst(CellPos(x, y), 4, 7); };
            FitSafeArea(); Canvas.ForceUpdateCanvases();
        }

        void BuildTop()
        {
            title = Ui.Label("Title", root, "", 34, Cream, TextAnchor.MiddleLeft).Shade(); title.rectTransform.Place(0.035f, 0.955f, 0.635f, 0.992f);
            var mv = Ui.Img("Moves", root, PanelColor, Ui.Rounded); mv.rectTransform.Place(0.65f, 0.953f, 0.85f, 0.993f); mv.Frame(Line);
            var l = Ui.Label("L", mv.transform, Loc.T("ui.moves"), 30, Soft, TextAnchor.MiddleLeft); l.rectTransform.Place(0.13f, 0, 0.6f, 1);
            movesText = Ui.Label("N", mv.transform, "", 46, Color.white, TextAnchor.MiddleRight); movesText.fontStyle = FontStyle.Bold; movesText.rectTransform.Place(0.5f, 0, 0.88f, 1);
            var gear = Ui.Img("Settings", root, PanelColor, Ui.Rounded); gear.rectTransform.Place(0.87f, 0.953f, 0.965f, 0.993f); gear.Frame(Line);
            var icon = Ui.Img("I", gear.transform, Cream, Ui.Gear); Square(icon.rectTransform, 0.5f, 0.5f, 52);
            Clickable(gear, () => { if (!busy) { sfx.Play("click"); settingsPanel.SetActive(true); } });
        }

        void BuildFoe()
        {
            var foe = Ui.Img("Foe", root, PanelColor, Ui.Rounded); foe.rectTransform.Place(0.03f, 0.832f, 0.97f, 0.947f); foe.Frame(Line);
            foeDanger = Ui.Img("Danger", foe.transform, Color.clear, Ui.Glow); Square(foeDanger.rectTransform, 0.115f, 0.5f, 330);
            foeFace = Portrait(foe.transform, out foeBody); Square(foeBody, 0.115f, 0.5f, 208);
            foeWhite = Ui.Img("White", foeFace.transform.parent, Color.clear); foeWhite.rectTransform.Place(0, 0, 1, 1);
            foeRing = Ui.Img("Ring", foeBody, Gold, Ui.Ring); foeRing.rectTransform.Place(0, 0, 1, 1);
            foeName = Ui.Label("Name", foe.transform, "", 44, Cream, TextAnchor.MiddleLeft).Shade(); foeName.fontStyle = FontStyle.Bold; foeName.rectTransform.Place(0.235f, 0.66f, 0.66f, 0.95f);
            foeTimer = Ui.Label("Timer", foe.transform, "", 30, Soft, TextAnchor.MiddleRight); foeTimer.rectTransform.Place(0.64f, 0.66f, 0.965f, 0.95f);
            foeGoal = Ui.Label("Goal", foe.transform, "", 29, Soft, TextAnchor.MiddleLeft); foeGoal.supportRichText = true; foeGoal.rectTransform.Place(0.235f, 0.41f, 0.965f, 0.66f);
            foeBar = new Bar("Hp", foe.transform, new Color(0.8f, 0.24f, 0.15f), new Color(1, 0.85f, 0.6f)); foeBar.root.rectTransform.Place(0.235f, 0.12f, 0.965f, 0.37f);
            foeHpText = Ui.Label("HpText", foeBar.root.transform, "", 30, Color.white).Shade(); foeHpText.fontStyle = FontStyle.Bold; foeHpText.rectTransform.Place(0, 0, 1, 1);
        }

        void BuildParty()
        {
            var l = Ui.Label("PartyL", root, Loc.T("ui.party"), 30, Cream, TextAnchor.MiddleLeft).Shade(); l.rectTransform.Place(0.04f, 0.797f, 0.16f, 0.826f);
            partyBar = new Bar("Party", root, new Color(0.27f, 0.62f, 0.33f), new Color(1, 0.55f, 0.4f)); partyBar.root.rectTransform.Place(0.16f, 0.799f, 0.965f, 0.824f);
            partyText = Ui.Label("T", partyBar.root.transform, "", 28, Color.white).Shade(); partyText.fontStyle = FontStyle.Bold; partyText.rectTransform.Place(0, 0, 1, 1);
            shieldText = Ui.Label("Shield", partyBar.root.transform, "", 28, Elem.Bright(3), TextAnchor.MiddleRight).Shade(); shieldText.rectTransform.Place(0.6f, 0, 0.97f, 1);
        }

        void BuildBoard()
        {
            const int W = 7, H = 8; const float cell = 118;
            var fr = Ui.Img("BoardFrame", root, new Color(0.16f, 0.11f, 0.055f), Ui.Rounded); boardFrame = fr.rectTransform;
            boardFrame.anchorMin = boardFrame.anchorMax = new Vector2(0.5f, 0.5415f); boardFrame.sizeDelta = new Vector2(W * cell + 40, H * cell + 40);
            var inner = Ui.Img("Inner", fr.transform, new Color(0.075f, 0.14f, 0.105f), Ui.Rounded); inner.rectTransform.Place(0, 0, 1, 1); inner.rectTransform.offsetMin = Vector2.one * 9; inner.rectTransform.offsetMax = Vector2.one * -9;
            inner.Frame(new Color(0.68f, 0.52f, 0.22f)); fr.Frame(new Color(0.42f, 0.32f, 0.13f));
            var r = Ui.Rect("Board", inner.transform); r.Place(0, 0, 1, 1); r.offsetMin = Vector2.one * 11; r.offsetMax = Vector2.one * -11;
            board = r.gameObject.AddComponent<BoardView>(); board.Build(W, H, this);
        }

        void BuildHeroes()
        {
            heroRow = Ui.Rect("Heroes", root); heroRow.Place(0.03f, 0.158f, 0.97f, 0.283f);
            string[] icons = { "arrow", "shield", "spark", "heart", "hourglass" };
            for (int i = 0; i < 5; i++)
            {
                int k = i; var h = new HeroCard { color = Elem.Bright(i) }; var def = Db.D.Heroes[i];
                var slot = Ui.Rect("Hero" + i, heroRow); slot.Place(i * 0.203f, 0, i * 0.203f + 0.188f, 1); h.card = slot;
                h.glow = Ui.Img("Glow", slot, Color.clear, Ui.Glow); h.glow.rectTransform.Place(-0.3f, -0.15f, 1.3f, 1.25f);
                var p = Ui.Img("Panel", slot, PanelColor, Ui.Rounded); p.rectTransform.Place(0, 0, 1, 1); h.button = Clickable(p, () => UseHero(k)); h.frame = p.Frame(Line);
                h.face = Portrait(p.transform, out var holder); Square(holder, 0.5f, 0.64f, 148); Art.Set(h.face, "Portraits/" + def.art, Ui.Circle, Elem.Main(i));
                h.face = Wrap(holder, h.face);
                var track = Ui.Img("Track", holder, new Color(0.03f, 0.06f, 0.05f), Ui.Ring); track.rectTransform.Place(-0.03f, -0.03f, 1.03f, 1.03f);
                h.ring = Ui.Img("Ring", holder, Color.Lerp(Elem.Main(i), Color.white, 0.15f), Ui.Ring); h.ring.rectTransform.Place(-0.03f, -0.03f, 1.03f, 1.03f);
                h.ring.type = Image.Type.Filled; h.ring.fillMethod = Image.FillMethod.Radial360; h.ring.fillOrigin = (int)Image.Origin360.Top; h.ring.fillAmount = 0;
                var gem = Ui.Img("Gem", holder, Color.white); Art.Gem(gem, def.color); Square(gem.rectTransform, 0.9f, 0.14f, 58);
                h.name = Ui.Label("Name", p.transform, def.name, 29, Cream).Shade(); h.name.fontStyle = FontStyle.Bold; h.name.rectTransform.Place(0.03f, 0.165f, 0.97f, 0.31f);
                h.icon = Ui.Img("Icon", p.transform, h.color); Art.Set(h.icon, "Icons/" + icons[i], Ui.Circle, h.color); h.icon.color = h.color; Square(h.icon.rectTransform, 0.3f, 0.095f, 30);
                h.info = Ui.Label("Info", p.transform, "", 28, Cream, TextAnchor.MiddleLeft); h.info.rectTransform.Place(0.43f, 0.02f, 0.97f, 0.17f);
                h.pill = Ui.Img("Pill", p.transform, Gold, Ui.Rounded); h.pill.pixelsPerUnitMultiplier = 1.6f; h.pill.rectTransform.Place(0.1f, 0.025f, 0.9f, 0.17f);
                h.pillText = Ui.Label("T", h.pill.transform, Loc.T("ui.tap"), 27, new Color(0.13f, 0.09f, 0.02f)); h.pillText.fontStyle = FontStyle.Bold; h.pillText.rectTransform.Place(0, 0, 1, 1);
                h.tagBg = Ui.Img("Tag", p.transform, Color.green, Ui.Rounded); h.tagBg.pixelsPerUnitMultiplier = 1.8f; h.tagBg.rectTransform.Place(-0.03f, 0.85f, 0.3f, 1.02f);
                h.tag = Ui.Label("T", h.tagBg.transform, "", 26, Color.white); h.tag.fontStyle = FontStyle.Bold; h.tag.rectTransform.Place(0, 0, 1, 1);
                heroes.Add(h);
            }
        }

        // Пульс масштабирует родителя face, поэтому портрет, кольцо и руна лежат в одном держателе.
        static Image Wrap(RectTransform holder, Image face)
        {
            var anchor = Ui.Img("Anchor", holder, Color.clear); anchor.rectTransform.Place(0, 0, 1, 1); return anchor;
        }

        void BuildBottom()
        {
            var relic = Ui.Img("Relic", root, new Color(0.17f, 0.125f, 0.06f, 0.95f), Ui.Rounded); relic.rectTransform.Place(0.03f, 0.078f, 0.36f, 0.149f); relicBtn = Clickable(relic, UseRelic);
            relicGlow = Ui.Img("Glow", relic.transform, Color.clear, Ui.Glow); relicGlow.rectTransform.Place(-0.1f, -0.5f, 1.1f, 1.5f);
            relic.Frame(new Color(0.55f, 0.42f, 0.17f));
            relicIcon = Ui.Img("Icon", relic.transform, Gold); Art.Set(relicIcon, "Icons/sun", Ui.Spark, Gold); relicIcon.color = Gold; Square(relicIcon.rectTransform, 0.15f, 0.63f, 58);
            relicText = Ui.Label("T", relic.transform, "", 29, Cream, TextAnchor.MiddleLeft).Shade(); relicText.fontStyle = FontStyle.Bold; relicText.rectTransform.Place(0.28f, 0.38f, 0.97f, 0.9f);
            relicBar = new Bar("Bar", relic.transform, Gold, new Color(1, 0.95f, 0.7f)); relicBar.root.rectTransform.Place(0.06f, 0.12f, 0.94f, 0.33f);

            string[] ids = { "torch", "hammer", "elixir", "staff" };
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i]; var def = Db.D.Boosters.FirstOrDefault(x => x.id == id); if (def == null) continue;
                var p = Ui.Img("Boost_" + id, root, PanelColor, Ui.Rounded); p.rectTransform.Place(0.375f + i * 0.15f, 0.078f, 0.375f + i * 0.15f + 0.145f, 0.149f);
                var x = new BoostBtn { button = Clickable(p, () => UseBooster(id)), frame = p.Frame(Line) };
                x.icon = Ui.Img("Icon", p.transform, Gold); Art.Set(x.icon, "Icons/" + id, Ui.Spark, Gold); Square(x.icon.rectTransform, 0.42f, 0.62f, 62);
                x.name = Ui.Label("Name", p.transform, def.name, 23, Cream); x.name.rectTransform.Place(0.04f, 0.04f, 0.96f, 0.3f);
                var c = Ui.Img("N", p.transform, new Color(0.04f, 0.07f, 0.055f), Ui.Circle); Square(c.rectTransform, 0.8f, 0.74f, 44);
                x.count = Ui.Label("T", c.transform, "", 27, Gold); x.count.fontStyle = FontStyle.Bold; x.count.rectTransform.Place(0, 0, 1, 1);
                boosts[id] = x;
            }
            msgText = Ui.Label("Msg", root, "", 30, Cream).Shade(); msgText.rectTransform.Place(0.04f, 0.008f, 0.96f, 0.072f);
        }

        GameObject settingsPanel;

        /// <summary>Настройки: звук и язык. Список языков берётся из столбцов таблицы текстов.</summary>
        void BuildSettings(Transform parent)
        {
            var dim = Ui.Img("SettingsPanel", parent, new Color(0.01f, 0.03f, 0.02f, 0.78f)); dim.rectTransform.Place(0, 0, 1, 1); settingsPanel = dim.gameObject;
            Clickable(dim, () => settingsPanel.SetActive(false));
            const float row = 116, gap = 20, w = 700; float h = 170 + (Loc.Langs.Count + 2) * (row + gap) + 74;
            var card = Ui.Img("Card", dim.transform, new Color(0.1f, 0.18f, 0.135f), Ui.Rounded); card.raycastTarget = true; card.Frame(Gold);
            card.rectTransform.anchorMin = card.rectTransform.anchorMax = new Vector2(0.5f, 0.52f); card.rectTransform.sizeDelta = new Vector2(860, h);
            float top = 36;
            RectTransform Row(RectTransform r, float height) { r.anchorMin = r.anchorMax = new Vector2(0.5f, 1); r.pivot = new Vector2(0.5f, 1); r.sizeDelta = new Vector2(w, height); r.anchoredPosition = new Vector2(0, -top); top += height + gap; return r; }
            var t = Ui.Label("Title", card.transform, Loc.T("ui.settings"), 60, Gold).Shade(3); t.fontStyle = FontStyle.Bold; Row(t.rectTransform, 92);
            var on = new Color(0.24f, 0.5f, 0.27f); var off = new Color(0.17f, 0.26f, 0.21f);
            Button sound = null;
            void Sound() { sound.image.color = sfx.muted ? off : on; sound.GetComponentInChildren<Text>().text = Loc.T(sfx.muted ? "ui.sound.off" : "ui.sound.on"); }
            sound = Ui.Btn("Sound", card.transform, "", on, () => { sfx.SetMuted(!sfx.muted); Sound(); sfx.Play("click"); }, 42); Row((RectTransform)sound.transform, row); Sound();
            var l = Ui.Label("Lang", card.transform, Loc.T("ui.language"), 34, Soft, TextAnchor.LowerLeft); Row(l.rectTransform, 54);
            foreach (var code in Loc.Langs)
            {
                var c = code; bool cur = code == Loc.Lang;
                var btn = Ui.Btn("Lang_" + code, card.transform, Loc.LangName(code), cur ? on : off, () => { sfx.Play("click"); if (c == Loc.Lang) settingsPanel.SetActive(false); else GameBoot.SetLanguage(c); }, 42);
                Row((RectTransform)btn.transform, row); if (cur) btn.image.Frame(Gold);
            }
            var close = Ui.Btn("Close", card.transform, Loc.T("ui.close"), new Color(0.72f, 0.53f, 0.15f), () => { sfx.Play("click"); settingsPanel.SetActive(false); }, 42); Row((RectTransform)close.transform, row);
            settingsPanel.SetActive(false);
        }

        void BuildResult(Transform parent)
        {
            resultDim = Ui.Img("Result", parent, Color.clear); resultDim.rectTransform.Place(0, 0, 1, 1); resultDim.raycastTarget = true; resultPanel = resultDim.gameObject;
            var card = Ui.Img("Card", resultDim.transform, new Color(0.1f, 0.18f, 0.135f), Ui.Rounded); resultCard = card.rectTransform;
            resultCard.anchorMin = resultCard.anchorMax = new Vector2(0.5f, 0.53f); resultCard.sizeDelta = new Vector2(860, 680); card.Frame(Gold);
            for (int i = 0; i < 3; i++)
            {
                var empty = Ui.Img("Star" + i, card.transform, new Color(0.04f, 0.08f, 0.06f), Ui.Star); Square(empty.rectTransform, 0.26f + i * 0.24f, i == 1 ? 0.84f : 0.8f, i == 1 ? 190 : 155);
                resultStars[i] = Ui.Img("On", empty.transform, Color.white); Art.Gem(resultStars[i], 4); resultStars[i].rectTransform.Place(-0.04f, -0.04f, 1.04f, 1.04f);
            }
            resultTitle = Ui.Label("Title", card.transform, "", 82, Gold).Shade(4); resultTitle.fontStyle = FontStyle.Bold; resultTitle.rectTransform.Place(0.05f, 0.48f, 0.95f, 0.66f);
            resultText = Ui.Label("Text", card.transform, "", 38, Cream); resultText.rectTransform.Place(0.06f, 0.28f, 0.94f, 0.47f);
            resultMain = Ui.Btn("Main", card.transform, "", new Color(0.72f, 0.53f, 0.15f), OnResultMain, 44);
            resultExtra = Ui.Btn("Extra", card.transform, Loc.T("ui.extra", 5), new Color(0.24f, 0.5f, 0.27f), OnResultExtra, 36);
            ((RectTransform)resultExtra.transform).Place(0.07f, 0.07f, 0.48f, 0.25f);
            resultPanel.SetActive(false);
        }
    }
}
