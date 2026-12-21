using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Keepers.Game
{
    /// <summary>
    /// Первый играбельный экран в Unity: глава за главой, бой на доске 7×8, герои, Реликвия, бустеры, звуки.
    /// Вся логика — в Keepers.Core (та же, что в браузере); здесь только показ и ввод.
    /// Арт пока заготовочный (круги и значки), анимация — смена шагов каскада.
    /// </summary>
    public sealed class BattleView : MonoBehaviour
    {
        const float StepDelay = 0.2f;
        static readonly string[] Tracks = { "chapter1", "chapter2", "chapter3" };

        Battle b; Run run; Sfx sfx;
        bool busy, hammerMode;
        Cell? selected;

        RectTransform root, boardRt;
        Image[,] gem, over; Text[,] glyph; Image[,] slot;
        Text title, foeName, foeInfo, foeHpText, movesText, partyText, msgText, relicText;
        Image foeHpFill, partyFill, foeFace, relicFill;
        readonly List<Button> heroBtn = new List<Button>(); readonly List<Text> heroTxt = new List<Text>(); readonly List<Image> heroFill = new List<Image>();
        readonly Dictionary<string, Text> boostTxt = new Dictionary<string, Text>();
        GameObject resultPanel; Text resultTitle, resultText; Button resultMain, resultExtra;

        string Track { get => PlayerPrefs.GetString("keepers.track", "chapter1"); set => PlayerPrefs.SetString("keepers.track", value); }
        int LevelIx { get => PlayerPrefs.GetInt("keepers.level", 0); set => PlayerPrefs.SetInt("keepers.level", value); }

        void Start()
        {
            sfx = GetComponent<Sfx>();
            BuildUi();
            StartLevel(null);
        }

        /* ---------- Бой ---------- */
        void StartLevel(int? partyHp)
        {
            run = Battle.NewRun(null, Track, LevelIx);
            run.partyHp = partyHp;
            b = new Battle(run, new Upgrades(), Rng.FromTime());
            busy = false; hammerMode = false; selected = null;
            resultPanel.SetActive(false);
            var L = b.L;
            title.text = $"{ChapterTitle()} · {LevelIx + 1}/{Db.D.Track(Track).Count}";
            foeName.text = L.name;
            foeFace.color = Ui.Hex(L.body ?? "#6b5a33");
            string goal = L.goal == "flies" ? $"Цель: спасти {L.flies} светлячков" : "Цель: победить врага";
            string weak = L.weak.HasValue ? $" · слабость: {Db.D.Heroes[L.weak.Value].name} ({ColorName(L.weak.Value)} ×2)" : "";
            foeInfo.text = goal + weak;
            Say(L.teach != null ? (string)L.teach["text"] : "Собери три в ряд — руны бьют врага.");
            if (L.boss == true) sfx.Play("roar");
            Render(b.TakeSnapshot()); Hud();
        }

        string ChapterTitle()
        {
            int i = System.Array.IndexOf(Tracks, Track);
            return i >= 0 && i < Db.D.Chapters.Count ? Db.D.Chapters[i].title : Track;
        }

        static string ColorName(int c) => (string)Db.D.Raw["colors"][c]["name"];

        public void OnSwipe(int x, int y, int dx, int dy)
        {
            if (busy || b.status != "play") return;
            selected = null;
            TrySwap(new Cell(x, y), new Cell(x + dx, y + dy));
        }

        public void OnTap(int x, int y)
        {
            if (busy || b.status != "play") return;
            var c = new Cell(x, y);
            if (hammerMode) { hammerMode = false; var r = b.Hammer(c); if (r != null) { sfx.Play("bomb"); StartCoroutine(PlayResult(r)); } Hud(); return; }
            if (selected is Cell s)
            {
                selected = null; Highlight(null);
                if (s.x == x && s.y == y) return;
                if (b.free || Mathf.Abs(s.x - x) + Mathf.Abs(s.y - y) == 1) { TrySwap(s, c); return; }
            }
            selected = c; Highlight(c);
        }

        void TrySwap(Cell a, Cell c)
        {
            if (!b.Inside(c.x, c.y)) return;
            var r = b.Swap(a, c);
            if (!r.ok) { sfx.Play("bad"); if (r.swapped != null) StartCoroutine(Bounce(r)); return; }
            sfx.Play("swap");
            StartCoroutine(PlayResult(r));
        }

        IEnumerator Bounce(ActionResult r)
        {
            busy = true; Render(r.swapped); yield return new WaitForSeconds(0.15f); Render(r.back); busy = false;
        }

        void UseHero(int i)
        {
            if (busy) return;
            var r = b.UseHero(i); if (r == null) return;
            sfx.Play("hero"); if (i == 2) sfx.Play("magic");
            StartCoroutine(PlayResult(r));
        }

        void UseRelic()
        {
            if (busy) return;
            var r = b.UseRelic(); if (r == null) return;
            sfx.Play("relic2"); StartCoroutine(PlayResult(r));
        }

        void UseBooster(string id)
        {
            if (busy || !b.CanBoost(id)) return;
            if (id == "hammer") { hammerMode = !hammerMode; Say(hammerMode ? "Молот: коснись клетки." : ""); return; }
            var r = b.UseBooster(id); if (r == null) return;
            sfx.Play("made"); StartCoroutine(PlayResult(r));
        }

        IEnumerator PlayResult(ActionResult r)
        {
            busy = true;
            foreach (var st in r.steps)
            {
                if (st.pop.Count > 0) sfx.Play("pop", 1 + 0.07f * Mathf.Max(0, st.cascade - 1));
                foreach (var f in st.fx ?? new List<Fx>())
                    sfx.Play(f.sp == "row" || f.sp == "col" || f.sp == "jeff" ? "arrow" : f.sp);
                if (st.cracked.Any(c => c.kind == "ice")) sfx.Play(st.cracked.Any(c => c.kind == "ice" && c.left == 0) ? "ice" : "icehit");
                if (st.dmg > 0) sfx.Play(st.dmg >= 40 ? "hitbig" : "hit");
                Render(st.snap); Hud();
                yield return new WaitForSeconds(StepDelay);
            }
            if (b.strike != null)
            {
                sfx.Play(b.strike.blocked ? "block" : "claw");
                yield return Shake();
            }
            if (r.msgs.Count > 0) Say(r.msgs.Last());
            Render(b.TakeSnapshot()); Hud();
            busy = false;
            if (b.status != "play") ShowResult();
        }

        IEnumerator Shake()
        {
            var p = boardRt.anchoredPosition;
            for (int i = 0; i < 6; i++) { boardRt.anchoredPosition = p + Random.insideUnitCircle * 12; yield return new WaitForSeconds(0.03f); }
            boardRt.anchoredPosition = p;
        }

        void ShowResult()
        {
            resultPanel.SetActive(true);
            bool win = b.status == "win";
            sfx.Play(win ? "win" : "lose");
            resultTitle.text = win ? "Победа!" : "Поражение";
            resultText.text = win ? $"Осталось ходов: {b.moves}. Медь за финал: {b.FinaleEmbers()}" : b.reason;
            resultExtra.gameObject.SetActive(!win && b.NearWin());
            resultMain.GetComponentInChildren<Text>().text = win ? "Дальше" : "Ещё раз";
        }

        void OnResultMain()
        {
            if (b.status == "win")
            {
                int next = LevelIx + 1; int? hp = Mathf.Max(Db.R.minStartHp, Mathf.Min(b.maxP, b.party + Db.R.campHeal));
                if (next >= Db.D.Track(Track).Count)
                {
                    int t = System.Array.IndexOf(Tracks, Track);
                    Track = Tracks[(t + 1) % Tracks.Length]; next = 0; hp = null;
                }
                LevelIx = next; PlayerPrefs.Save();
                StartLevel(hp);
            }
            else StartLevel(null);
        }

        void OnResultExtra()
        {
            if (b.ExtraMoves()) { resultPanel.SetActive(false); Say("Почти! +5 ходов."); Hud(); }
        }

        /* ---------- Показ ---------- */
        void Say(string m) => msgText.text = Regex.Replace(m ?? "", "<.*?>", "");

        void Hud()
        {
            movesText.text = $"Ходы: {Mathf.Max(0, b.moves)}";
            var L = b.L;
            bool flies = L.goal == "flies";
            foeHpFill.fillAmount = flies ? (float)b.fliesGot / L.flies : Mathf.Clamp01((float)(b.foeHp / b.foeMax));
            foeHpText.text = flies ? $"Светлячки {b.fliesGot}/{L.flies}" : $"{Mathf.Max(0, Mathf.CeilToInt((float)b.foeHp))} / {b.foeMax}" +
                (L.every < 99 ? $" · удар через {b.timer}" : "") + (b.shield > 0 ? $" · щит {b.shield}" : "");
            partyFill.fillAmount = (float)b.party / b.maxP;
            partyText.text = $"Отряд {Mathf.Max(0, b.party)}/{b.maxP}";
            bool heroes = L.heroes != false;
            for (int i = 0; i < 5; i++)
            {
                int need = b.Need(i); bool ready = heroes && b.charge[i] >= need;
                heroBtn[i].gameObject.SetActive(heroes);
                heroBtn[i].interactable = ready && b.status == "play";
                heroFill[i].fillAmount = Mathf.Clamp01((float)b.charge[i] / need);
                heroTxt[i].text = $"{Db.D.Heroes[i].name}\n{(ready ? "Нажми!" : Mathf.Min(b.charge[i], need) + "/" + need)}";
            }
            bool relicOn = L.relic != false && !b.RelicSpent();
            relicFill.transform.parent.gameObject.SetActive(L.relic != false);
            relicFill.fillAmount = (float)(b.relic / 100);
            relicText.text = relicOn ? (b.relic >= 100 ? "Реликвия: жми!" : $"Реликвия {(int)b.relic}%") : "Реликвия угасла";
            foreach (var kv in boostTxt)
            {
                kv.Value.transform.parent.gameObject.SetActive(L.boosters != false);
                kv.Value.text = $"{Db.D.Boosters.First(x => x.id == kv.Key).name}\n×{run.Boost(kv.Key)}";
            }
        }

        void Render(Snapshot s)
        {
            if (s == null) return;
            for (int y = 0; y < b.H; y++)
                for (int x = 0; x < b.W; x++)
                {
                    var t = s.board[y, x];
                    var g = gem[y, x]; var tx = glyph[y, x]; var o = over[y, x];
                    g.enabled = t != null;
                    tx.text = "";
                    if (t != null)
                    {
                        g.color = t.c >= 0 ? Ui.Hex((string)Db.D.Raw["colors"][t.c]["color"]) : new Color(0.45f, 0.4f, 0.35f);
                        g.rectTransform.localScale = Vector3.one * (t.c >= 0 ? 0.86f : 0.95f);
                        tx.text = Glyph(t);
                        tx.color = t.sp != null ? new Color(1f, 0.92f, 0.55f) : Color.white;
                    }
                    if (s.shadow[y, x]) { o.enabled = true; o.color = new Color(0.18f, 0.05f, 0.25f, 0.7f); }
                    else if (t != null && t.ice > 0) { o.enabled = true; o.color = new Color(0.75f, 0.9f, 1f, t.ice > 1 ? 0.6f : 0.4f); }
                    else if (s.web[y, x] > 0) { o.enabled = true; o.color = new Color(1f, 1f, 1f, 0.3f); }
                    else o.enabled = false;
                }
        }

        static string Glyph(Tile t)
        {
            switch (t.sp)
            {
                case "row": return "↔";
                case "col": return "↕";
                case "bomb": return "◎";
                case "falcon": return "»";
                case "star": return "★";
            }
            if (t.rock > 0) return "▲" + t.rock;
            if (t.pot > 0) return "Котёл " + t.pot;
            if (t.heart > 0) return "♥" + t.heart;
            if (t.bone > 0) return "Кость";
            if (t.fly) return "✦";
            if (t.mine > 0) return "Мина " + t.mine;
            if (t.root > 0) return "Корень";
            return "";
        }

        void Highlight(Cell? c)
        {
            for (int y = 0; y < b.H; y++) for (int x = 0; x < b.W; x++)
                    slot[y, x].color = c is Cell s && s.x == x && s.y == y ? new Color(0.9f, 0.75f, 0.3f, 0.9f) : new Color(0.17f, 0.14f, 0.11f);
        }

        /* ---------- Сборка интерфейса из кода ---------- */
        void BuildUi()
        {
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1080, 1920); scaler.matchWidthOrHeight = 0.5f;

            // Колонка портретного формата по центру экрана (на широком мониторе — полосы по бокам).
            var bg = Ui.Img("Bg", canvasGo.transform, new Color(0.1f, 0.085f, 0.07f)); bg.rectTransform.Place(0, 0, 1, 1);
            root = Ui.Rect("Column", canvasGo.transform);
            root.anchorMin = new Vector2(0.5f, 0); root.anchorMax = new Vector2(0.5f, 1); root.sizeDelta = new Vector2(1080, 0);
            var fit = root.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth; fit.aspectRatio = 9f / 16f;

            var gold = new Color(0.95f, 0.85f, 0.6f);
            title = Ui.Label("Title", root, "", 34, gold); title.rectTransform.Place(0.03f, 0.955f, 0.7f, 0.995f); title.alignment = TextAnchor.MiddleLeft;
            movesText = Ui.Label("Moves", root, "", 40, Color.white, TextAnchor.MiddleRight); movesText.rectTransform.Place(0.6f, 0.955f, 0.97f, 0.995f);
            var mute = Ui.Btn("Mute", root, "Звук", new Color(0.25f, 0.2f, 0.15f), () => sfx.muted = !sfx.muted, 26);
            ((RectTransform)mute.transform).Place(0.42f, 0.958f, 0.56f, 0.992f);

            // Враг
            var foe = Ui.Img("Foe", root, new Color(0.16f, 0.13f, 0.1f), Ui.Rounded); foe.rectTransform.Place(0.03f, 0.8f, 0.97f, 0.95f);
            foeFace = Ui.Img("Face", foe.transform, Color.gray, Ui.Circle); foeFace.rectTransform.Place(0.02f, 0.08f, 0.2f, 0.92f);
            foeName = Ui.Label("Name", foe.transform, "", 40, gold, TextAnchor.MiddleLeft); foeName.rectTransform.Place(0.24f, 0.66f, 0.98f, 0.95f);
            var hpBg = Ui.Img("HpBg", foe.transform, new Color(0.05f, 0.04f, 0.03f), Ui.Rounded); hpBg.rectTransform.Place(0.24f, 0.4f, 0.97f, 0.62f);
            foeHpFill = Ui.Img("HpFill", hpBg.transform, new Color(0.75f, 0.2f, 0.15f)); foeHpFill.rectTransform.Place(0, 0, 1, 1);
            foeHpFill.type = Image.Type.Filled; foeHpFill.fillMethod = Image.FillMethod.Horizontal;
            foeHpText = Ui.Label("HpText", hpBg.transform, "", 28, Color.white); foeHpText.rectTransform.Place(0, 0, 1, 1);
            foeInfo = Ui.Label("Info", foe.transform, "", 26, new Color(0.85f, 0.8f, 0.7f), TextAnchor.MiddleLeft); foeInfo.rectTransform.Place(0.24f, 0.05f, 0.98f, 0.36f);

            // Доска 7×8
            int W = 7, H = 8;
            var frame = Ui.Img("BoardFrame", root, new Color(0.45f, 0.33f, 0.18f), Ui.Rounded); frame.rectTransform.Place(0.03f, 0.37f, 0.97f, 0.79f);
            boardRt = Ui.Rect("Board", frame.transform); boardRt.Place(0.015f, 0.015f, 0.985f, 0.985f);
            var bfit = boardRt.gameObject.AddComponent<AspectRatioFitter>(); bfit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; bfit.aspectRatio = (float)W / H;
            gem = new Image[H, W]; over = new Image[H, W]; glyph = new Text[H, W]; slot = new Image[H, W];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float x0 = (float)x / W, x1 = (float)(x + 1) / W, y1 = 1 - (float)y / H, y0 = 1 - (float)(y + 1) / H;
                    var sl = Ui.Img($"Cell{x}_{y}", boardRt, new Color(0.17f, 0.14f, 0.11f), Ui.Rounded); sl.rectTransform.Place(x0, y0, x1, y1);
                    sl.rectTransform.offsetMin = new Vector2(3, 3); sl.rectTransform.offsetMax = new Vector2(-3, -3);
                    var inp = sl.gameObject.AddComponent<CellInput>(); inp.x = x; inp.y = y; inp.view = this;
                    slot[y, x] = sl;
                    gem[y, x] = Ui.Img("Gem", sl.transform, Color.white, Ui.Circle); gem[y, x].rectTransform.Place(0, 0, 1, 1); gem[y, x].raycastTarget = false;
                    glyph[y, x] = Ui.Label("Glyph", sl.transform, "", 44, Color.white); glyph[y, x].rectTransform.Place(0, 0, 1, 1);
                    over[y, x] = Ui.Img("Over", sl.transform, Color.clear, Ui.Rounded); over[y, x].rectTransform.Place(0, 0, 1, 1); over[y, x].raycastTarget = false;
                }

            // Отряд
            var pBg = Ui.Img("PartyBg", root, new Color(0.05f, 0.04f, 0.03f), Ui.Rounded); pBg.rectTransform.Place(0.03f, 0.335f, 0.97f, 0.36f);
            partyFill = Ui.Img("PartyFill", pBg.transform, new Color(0.3f, 0.65f, 0.3f)); partyFill.rectTransform.Place(0, 0, 1, 1);
            partyFill.type = Image.Type.Filled; partyFill.fillMethod = Image.FillMethod.Horizontal;
            partyText = Ui.Label("PartyText", pBg.transform, "", 26, Color.white); partyText.rectTransform.Place(0, 0, 1, 1);

            // Герои
            for (int i = 0; i < 5; i++)
            {
                int k = i;
                var col = Ui.Hex((string)Db.D.Raw["colors"][Db.D.Heroes[i].color]["color"]);
                var btn = Ui.Btn("Hero" + i, root, "", col * 0.55f + new Color(0, 0, 0, 0.45f), () => UseHero(k), 28);
                ((RectTransform)btn.transform).Place(0.03f + i * 0.19f, 0.22f, 0.03f + i * 0.19f + 0.175f, 0.325f);
                var fill = Ui.Img("Charge", btn.transform, col); fill.rectTransform.Place(0, 0, 1, 0.12f);
                fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal;
                heroBtn.Add(btn); heroFill.Add(fill); heroTxt.Add(btn.GetComponentInChildren<Text>());
            }

            // Реликвия и бустеры
            var relic = Ui.Btn("Relic", root, "", new Color(0.35f, 0.2f, 0.45f), UseRelic, 28);
            ((RectTransform)relic.transform).Place(0.03f, 0.13f, 0.33f, 0.205f);
            relicFill = Ui.Img("Fill", relic.transform, new Color(0.8f, 0.6f, 1f)); relicFill.rectTransform.Place(0, 0, 1, 0.12f);
            relicFill.type = Image.Type.Filled; relicFill.fillMethod = Image.FillMethod.Horizontal;
            relicText = relic.GetComponentInChildren<Text>();
            string[] boosts = { "torch", "hammer", "elixir", "staff" };
            for (int i = 0; i < boosts.Length; i++)
            {
                string id = boosts[i];
                if (!Db.D.Boosters.Any(x => x.id == id)) continue;
                var bb = Ui.Btn("Boost_" + id, root, "", new Color(0.25f, 0.2f, 0.15f), () => UseBooster(id), 24);
                ((RectTransform)bb.transform).Place(0.35f + i * 0.155f, 0.13f, 0.35f + i * 0.155f + 0.145f, 0.205f);
                boostTxt[id] = bb.GetComponentInChildren<Text>();
            }

            msgText = Ui.Label("Msg", root, "", 30, new Color(0.9f, 0.86f, 0.78f)); msgText.rectTransform.Place(0.04f, 0.02f, 0.96f, 0.12f);

            // Итог боя
            var panel = Ui.Img("Result", root, new Color(0, 0, 0, 0.75f)); panel.rectTransform.Place(0, 0, 1, 1);
            resultPanel = panel.gameObject;
            var card = Ui.Img("Card", panel.transform, new Color(0.18f, 0.14f, 0.1f), Ui.Rounded); card.rectTransform.Place(0.1f, 0.35f, 0.9f, 0.65f);
            resultTitle = Ui.Label("Title", card.transform, "", 64, gold); resultTitle.rectTransform.Place(0.05f, 0.7f, 0.95f, 0.95f);
            resultText = Ui.Label("Text", card.transform, "", 32, Color.white); resultText.rectTransform.Place(0.05f, 0.4f, 0.95f, 0.7f);
            resultMain = Ui.Btn("Main", card.transform, "Дальше", new Color(0.55f, 0.4f, 0.15f), OnResultMain, 36);
            ((RectTransform)resultMain.transform).Place(0.52f, 0.08f, 0.93f, 0.32f);
            resultExtra = Ui.Btn("Extra", card.transform, "Почти! +5 ходов", new Color(0.25f, 0.45f, 0.25f), OnResultExtra, 30);
            ((RectTransform)resultExtra.transform).Place(0.07f, 0.08f, 0.48f, 0.32f);
            resultPanel.SetActive(false);
        }
    }
}
