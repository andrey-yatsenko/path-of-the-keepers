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
    /// <summary>Экраны вне боя: титул и Карта пути. Вид и правила — как в прототипе (mapScreen, titleScreen).</summary>
    public sealed partial class BattleView
    {
        RectTransform screens, screenSafe; string screen = ""; // "", title, map
        bool Overlay => screen != "" || ModalOpen || spotlight.Open;
        readonly List<(Text star, Text life, Image heart, Text copper, Text gold)> bars = new List<(Text, Text, Image, Text, Text)>();
        string mapAt; float autoAt; Action autoGo; float metaTick;

        void ClearScreen()
        {
            foreach (Transform c in screens) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
            bars.Clear(); screen = ""; autoGo = null; screens.gameObject.SetActive(false);
        }

        RectTransform OpenScreen(string name)
        {
            ClearScreen(); CloseModal(); screen = name; screens.gameObject.SetActive(true);
            var back = Ui.Img("Block", screens, new Color(0.03f, 0.07f, 0.055f)); back.rectTransform.Place(0, 0, 1, 1); back.raycastTarget = true;
            return screens;
        }

        /// <summary>Колонка по центру: на телефоне во всю ширину, на компьютере 1080.</summary>
        RectTransform Center(bool full = false)
        {
            var parent = full ? screens : screenSafe = Ui.Rect("Safe", screens); if (!full) { parent.Place(0, 0, 1, 1); lastSafe = default; FitSafeArea(); }
            var r = Ui.Rect("Center", parent); r.anchorMin = new Vector2(0.5f, 0); r.anchorMax = new Vector2(0.5f, 1); r.sizeDelta = new Vector2(1080, 0); return r;
        }

        /* ---------- Верхняя строка: звёзды, жизни, медь, золото ---------- */
        void StatBar(Transform parent, Action back)
        {
            var bar = Ui.Rect("Bar", parent); bar.anchorMin = new Vector2(0, 1); bar.anchorMax = Vector2.one; bar.pivot = new Vector2(0.5f, 1); bar.sizeDelta = new Vector2(0, 92); bar.anchoredPosition = new Vector2(0, -22);
            (Text, Image) Chip(string icon, float x0, float x1, Action fn)
            {
                var p = Ui.Kit("Chip", bar, "btn_wood_dark", 92); p.rectTransform.Place(x0, 0, x1, 1); if (fn != null) Clickable(p, () => { sfx.Play("click"); fn(); });
                var im = Ui.Img("I", p.transform, Color.white); im.preserveAspect = true; Art.Set(im, "Icons/" + icon, Ui.Circle, Gold); var r = im.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0, 0.5f); r.sizeDelta = Vector2.one * 44; r.anchoredPosition = new Vector2(52, 0);
                var t = Ui.Label("T", p.transform, "", 34, Cream); t.Bold(); t.resizeTextMinSize = 20; t.rectTransform.Place(0, 0, 1, 1); t.rectTransform.offsetMin = new Vector2(72, 0); t.Inside(); return (t, im);
            }
            void Icon(string icon, float x0, float x1, Action fn)
            {
                var p = Ui.Kit("Btn", bar, "btn_wood", 92); p.rectTransform.Place(x0, 0, x1, 1); Clickable(p, () => { sfx.Play("click"); fn(); });
                var im = Ui.Img("I", p.transform, Cream); Art.Set(im, "Icons/" + icon, Ui.Gear, Cream); Square(im.rectTransform, 0.5f, 0.5f, 46);
            }
            float x = back != null ? 0.12f : 0.02f; if (back != null) Icon("back", 0.02f, 0.11f, back);
            float w = 0.875f - x; float[] cut = { 0, 0.2f, 0.47f, 0.735f, 1 }; float X(int i) => x + w * cut[i];
            var s = Chip("star_on", X(0), X(1) - 0.01f, null); var l = Chip("life", X(1), X(2) - 0.01f, LivesInfo); var c = Chip("copper", X(2), X(3) - 0.01f, () => Shop()); var g = Chip("gold", X(3), X(4) - 0.01f, () => Shop());
            Icon("gear", 0.885f, 0.98f, Settings);
            bars.Add((s.Item1, l.Item1, l.Item2, c.Item1, g.Item1)); MetaHud();
        }

        void MetaHud()
        {
            foreach (var x in bars)
            {
                x.star.text = meta.AllStars().ToString(); x.copper.text = meta.embers.ToString(); x.gold.text = meta.gems.ToString();
                x.life.text = $"{meta.lives}/{Db.R.livesMax}" + (meta.lives < Db.R.livesMax ? " " + meta.NextLife() : "");
                Art.Set(x.heart, meta.lives > 0 ? "Icons/life" : "Icons/life_empty", Ui.Circle, Color.red);
            }
        }

        /* ---------- Титул ---------- */
        void TitleScreen()
        {
            OpenScreen("title"); sfx.Prepare();
            var bgIm = Ui.Img("Bg", screens, Color.white); bgIm.rectTransform.Place(0, 0, 1, 1); Art.Set(bgIm, "Bg/title_village", null, new Color(0.07f, 0.12f, 0.09f)); var f = bgIm.gameObject.AddComponent<AspectRatioFitter>(); f.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; f.aspectRatio = 1080f / 1920;
            var c = Center(); StatBar(c, null); bool has = meta.AnyProgress;
            var t = Ui.Label("Title", c, Loc.T("ui.title"), 112, Gold).Shade(5); t.Bold(); t.rectTransform.Place(0.05f, 0.69f, 0.95f, 0.87f);
            var sub = Ui.Label("Sub", c, Loc.T(has ? "ui.title.back" : "ui.title.sub"), 38, Cream).Shade(); sub.rectTransform.Place(0.08f, 0.63f, 0.92f, 0.69f);
            // На титуле только те, кого отряд уже встретил.
            var party = meta.Heroes.ToList();
            for (int k = 0; k < party.Count; k++)
            {
                int i = party[k]; var face = Portrait(c, out var h); Square(h, 0.5f + (k - (party.Count - 1) / 2f) * 0.18f, 0.545f + (k % 2 == 0 ? 0 : 0.018f), 190); Art.Set(face, "Portraits/" + Db.D.Heroes[i].art, Ui.Circle, Elem.Main(i));
                var ring = Ui.Img("Ring", h, Color.Lerp(Elem.Main(i), Color.white, 0.2f), Ui.Ring); ring.rectTransform.Place(0, 0, 1, 1);
                // Не с нуля: если браузер притормозит кадры на старте, портреты всё равно видны.
                vfx.Tween(h, 0.45f, x => h.localScale = Vector3.one * Mathf.LerpUnclamped(0.7f, 1, Ease.Back(x)), null, 0.1f + 0.1f * k); h.localScale = Vector3.one * 0.7f;
            }
            Button Big(string name, string text, string icon, float x0, float y0, float x1, float y1, bool gold, Action fn)
            {
                var im = Ui.Kit(name, c, gold ? "btn_green" : "btn_wood", (y1 - y0) * 1920); im.rectTransform.Place(x0, y0, x1, y1);
                var bt = Clickable(im, () => { sfx.Play("click"); fn(); });
                var l = Ui.Label("T", im.transform, text, gold ? 58 : 38, Cream, icon == null ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft); l.Shade(3); l.Bold(); l.rectTransform.Place(icon == null ? 0.12f : 0.31f, 0.16f, 0.9f, 0.86f);
                if (icon != null) { var ic = Ui.Img("I", im.transform, Color.white); Art.Set(ic, icon, Ui.Circle, Gold); ic.preserveAspect = true; Square(ic.rectTransform, 0.19f, 0.51f, 68); }
                return bt;
            }
            Big("Play", Loc.T(has ? "ui.title.continue" : "ui.title.new"), null, 0.14f, 0.36f, 0.86f, 0.445f, true, () => MapScreen());
            bool run = meta.Unlocked("run");
            Big("Run", Loc.T("ui.run"), run ? "Icons/campfire" : "Map/lock", 0.05f, 0.265f, 0.495f, 0.34f, false, () => { if (run) StartRun(); else Toast(Loc.T("ui.run.locked")); });
            Big("Ach", Loc.T("ui.ach"), "Icons/trophy", 0.505f, 0.265f, 0.95f, 0.34f, false, Achievements);
            SkillBadge(Big("Skills", Loc.T("ui.skills"), "Icons/paw", 0.05f, 0.18f, 0.495f, 0.255f, false, () => Skills(TitleScreen)));
            Big("Shop", Loc.T("ui.shop"), "Icons/shop", 0.505f, 0.18f, 0.95f, 0.255f, false, () => Shop());
            if (has) Big("New", Loc.T("ui.title.new"), null, 0.3f, 0.095f, 0.7f, 0.16f, false, () => Window(Loc.T("ui.new.title"), Loc.T("ui.new.text"),
                new List<Item> { new Item { title = Loc.T("ui.new.yes"), color = new Color(0.5f, 0.2f, 0.15f), fn = () => { meta = Meta.New(); b = null; mapAt = null; SaveMeta(); TitleScreen(); } } }, Loc.T("ui.cancel"), CloseModal, tapOut: true));
        }

        /* ---------- Карта пути ---------- */
        /// <summary>Каменные круги на map_forest (доли картинки, y снизу): старт и 12 уровней. Источник — Bg/map_forest_nodes.json.</summary>
        static readonly Vector2[] Stones =
        {
            new Vector2(0.325f, 0.107f), new Vector2(0.643f, 0.174f), new Vector2(0.833f, 0.274f), new Vector2(0.675f, 0.378f), new Vector2(0.410f, 0.430f), new Vector2(0.217f, 0.531f), new Vector2(0.429f, 0.603f),
            new Vector2(0.807f, 0.690f), new Vector2(0.714f, 0.749f), new Vector2(0.548f, 0.768f), new Vector2(0.376f, 0.800f), new Vector2(0.455f, 0.842f), new Vector2(0.595f, 0.866f),
        };
        // Картинка шире экрана: края с деревьями уходят за кадр, а верхние круги расходятся на ширину пальца.
        const float MapW = 1400, MapH = MapW * 16 / 9, Fog = 560;
        static Vector2 Stone(int k, float y0) => new Vector2(540 + (Stones[k].x - 0.525f) * MapW, y0 + Stones[k].y * MapH);
        static float[] pathAt;   // длина тропы от первого уровня (круг 1) до круга k

        /// <summary>Точка тропы на доле f её длины, от первого уровня до последнего.</summary>
        static Vector2 AlongPath(float f, float y0)
        {
            if (pathAt == null) { pathAt = new float[Stones.Length]; for (int k = 2; k < Stones.Length; k++) pathAt[k] = pathAt[k - 1] + Vector2.Distance(Stone(k - 1, 0), Stone(k, 0)); }
            float d = f * pathAt[Stones.Length - 1]; int lo = 1;
            while (lo < Stones.Length - 2 && pathAt[lo + 1] < d) lo++;
            return Vector2.Lerp(Stone(lo, y0), Stone(lo + 1, y0), (d - pathAt[lo]) / (pathAt[lo + 1] - pathAt[lo]));
        }
        sealed class Node { public string t; public int i; public Vector2 p; public float size; public bool locked; public Level L; }

        /// <param name="go">Начать этот бой, когда отряд дойдёт до него (любое касание отменяет).</param>
        void MapScreen(bool walk = false, Action go = null)
        {
            OpenScreen("map");
            var view = Ui.Img("View", screens, Color.clear); view.rectTransform.Place(0, 0, 1, 1); view.raycastTarget = true; view.gameObject.AddComponent<RectMask2D>();
            var body = Ui.Rect("Body", view.transform); body.anchorMin = Vector2.zero; body.anchorMax = new Vector2(1, 0); body.pivot = new Vector2(0.5f, 0);
            var scroll = view.gameObject.AddComponent<ScrollRect>(); scroll.viewport = view.rectTransform; scroll.content = body; scroll.horizontal = false; scroll.scrollSensitivity = 60; scroll.movementType = ScrollRect.MovementType.Clamped;
            var col = Ui.Rect("Center", body); col.anchorMin = new Vector2(0.5f, 0); col.anchorMax = new Vector2(0.5f, 0); col.pivot = Vector2.zero; col.anchoredPosition = new Vector2(-540, 0); col.sizeDelta = new Vector2(1080, 0);
            T At<T>(T c, Vector2 p, Vector2 size) where T : Component { var r = (RectTransform)c.transform; r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = Vector2.one / 2; r.sizeDelta = size; r.anchoredPosition = p; return c; }

            // Главы снизу вверх; закрытую показываем одну, как заманку.
            var shown = Db.D.Chapters.Where(c => meta.ChapterOpen(c.id)).ToList(); if (shown.Count < Db.D.Chapters.Count) shown.Add(Db.D.Chapters[shown.Count]);
            var nodes = new List<Node>(); float y = 0; var banners = new List<Action>();
            foreach (var ch in shown)
            {
                bool locked = !meta.ChapterOpen(ch.id); float y0 = y; int count = Meta.Count(ch.id); y += MapH;
                var tint = Ui.Hex(ch.map); // одна картинка на все главы, пока нет своих: они отличаются оттенком
                for (int i = 0; i < count; i++)
                {
                    // 12 уровней стоят на кругах; при другом числе — через равные отрезки тропы, чтобы верхние, где круги тесно, не налезали друг на друга.
                    var p = count == 12 ? Stone(i + 1, y0) : AlongPath((float)i / Mathf.Max(1, count - 1), y0); bool boss = Db.D.Track(ch.id)[i].boss == true;
                    nodes.Add(new Node { t = ch.id, i = i, L = Db.D.Track(ch.id)[i], locked = locked, p = p, size = boss ? 150 : Mathf.Lerp(156, 116, ((p.y - y0) / MapH - 0.17f) / 0.55f) });
                }
                var zone = At(Ui.Img("Zone", col, Color.white), new Vector2(540 + (0.5f - 0.525f) * MapW, y0 + MapH / 2), new Vector2(MapW, MapH + 4)); Art.Set(zone, "Bg/map_forest", null, new Color(0.12f, 0.24f, 0.16f));
                zone.color = locked ? tint * new Color(0.35f, 0.35f, 0.38f, 1) : tint;
                banners.Add(() =>
                {
                    // Стык глав прячется в тумане под табличкой.
                    var mist = new Color(0.05f, 0.09f, 0.075f);
                    if (y0 > 0) { var dn = At(Ui.Img("MistDown", col, mist, Ui.FadeUp), new Vector2(540, y0 - 130), new Vector2(MapW, 260)); dn.rectTransform.localRotation = Quaternion.Euler(0, 0, 180); }
                    At(Ui.Img("MistUp", col, mist, Ui.FadeUp), new Vector2(540, y0 + 130), new Vector2(MapW, 260));
                    var ban = At(Ui.Kit("Banner", col, locked ? "btn_wood_grey" : "btn_wood", 130), new Vector2(540, y0 > 0 ? y0 : 88), new Vector2(820, 150));
                    var bt = Ui.Label("T", ban.transform, ch.title, 46, locked ? Soft : Gold).Shade(3); bt.Bold(); bt.rectTransform.Place(0.08f, 0.45f, 0.92f, 0.88f);
                    var bs = Ui.Label("S", ban.transform, locked ? Loc.T("ui.map.locked", Meta.Number(ch.id) - 1) : meta.Done(ch.id) ? Loc.T("ui.map.done", meta.Stars(ch.id), Meta.Count(ch.id) * 3) : Loc.T("ui.map.stars", meta.Stars(ch.id), Meta.Count(ch.id) * 3), 32, Cream).Shade(); bs.rectTransform.Place(0.08f, 0.13f, 0.92f, 0.46f);
                });
            }
            float height = y + 270; body.sizeDelta = new Vector2(0, height);
            foreach (var f in banners) f();

            Vector2 Curve(Vector2 a, Vector2 z, float k) { float m = (a.y + z.y) / 2; var p1 = new Vector2(a.x, m); var p2 = new Vector2(z.x, m); float u = 1 - k; return u * u * u * a + 3 * u * u * k * p1 + 3 * u * k * k * p2 + k * k * k * z; }
            var home = Stone(0, 0);
            var vil = At(Ui.Img("Village", col, Color.white), home + Vector2.up * 24, Vector2.one * 200); vil.preserveAspect = true; Art.Set(vil, "Map/village", Ui.Circle, Gold);

            var cur = meta.Current(); bool allDone = meta.Done(cur.t); Node here = null, from = null;
            foreach (var nd in nodes)
            {
                bool boss = nd.L.boss == true, open = !nd.locked && meta.LevelOpen(nd.t, nd.i), gate = boss && open && !meta.BossOpen(nd.t), isCur = nd.t == cur.t && nd.i == cur.i;
                int st = nd.locked ? 0 : meta.StarsAt(nd.t, nd.i); float size = nd.size;
                if (isCur) here = nd; if (nd.t + ":" + nd.i == mapAt) from = nd;
                if (isCur && !allDone) { var gl = At(Ui.Img("Glow", col, Gold, Ui.Glow), nd.p, Vector2.one * size * 2.1f); vfx.Tween(gl, 600, t => gl.color = Vfx.Fade(Gold, 0.45f + 0.25f * Mathf.Sin(Time.time * 4))); }
                // Невидимый круг ловит касание, картинка внутри может быть шире: флаг, лавры, корона.
                var im = At(Ui.Img("Node", col, Color.clear), nd.p, Vector2.one * size);
                string kit = gate ? "boss_gate" : boss ? "boss_node" : !open ? "node_locked" : isCur && !allDone ? "node_current" : st > 0 ? "node_done" : "node_open";
                var (cx, cy, dia) = kit == "node_current" ? (0.495f, 0.505f, 0.73f) : kit == "node_done" ? (0.443f, 0.436f, 0.775f) : boss && !gate ? (0.5f, 0.465f, 0.64f) : gate ? (0.5f, 0.42f, 0.72f) : (0.5f, 0.5f, 0.97f);
                var pic = Ui.Kit("Pic", im.transform, kit); var pr = pic.rectTransform; pr.anchorMin = pr.anchorMax = Vector2.one / 2; pr.pivot = new Vector2(cx, cy); pr.anchoredPosition = Vector2.zero;
                float pw = size / dia; pr.sizeDelta = new Vector2(pw, pic.sprite != null ? pw * pic.sprite.rect.height / pic.sprite.rect.width : pw); if (nd.locked) pic.color = new Color(0.55f, 0.55f, 0.6f);
                if (boss && !gate && !nd.locked) { var f = Portrait(im.transform, out var h); h.Place(0.13f, 0.13f, 0.87f, 0.87f); Art.Set(f, "Portraits/" + nd.L.art, Ui.Circle, Gold); if (!open) f.color = new Color(0.45f, 0.45f, 0.45f); }
                else if (!boss && open) { var num = Ui.Label("N", im.transform, (nd.i + 1).ToString(), 62, Color.white).Shade(4); num.gameObject.AddComponent<Outline>().effectColor = new Color(0.2f, 0.1f, 0.02f, 0.9f); num.Bold(); num.rectTransform.Place(0.12f, 0.16f, 0.88f, 0.84f); }
                if (boss && !open && !nd.locked) { var lk = Ui.Img("Lock", im.transform, Color.white); Art.Set(lk, "Map/lock", Ui.Circle, Gold); Square(lk.rectTransform, 0.84f, 0.2f, 58); }
                if (gate) { var g = At(Ui.Kit("Gate", col, "btn_wood_dark", 62), nd.p + new Vector2(0, -size / 2 - 22), new Vector2(190, 62)); var gt = Ui.Label("T", g.transform, $"{meta.Stars(nd.t, true)}/{Meta.Info(nd.t).bossStars}", 34, Gold); gt.Bold(); gt.rectTransform.Place(0.12f, 0.1f, 0.66f, 0.92f); var gs = Ui.Img("S", g.transform, Color.white); Art.Set(gs, "Icons/star_on", Ui.Star, Gold); Square(gs.rectTransform, 0.77f, 0.5f, 38); }
                else if (st > 0) for (int s = 0; s < 3; s++) { var si = At(Ui.Img("S", col, Color.white), nd.p + new Vector2((s - 1) * size * 0.3f, -size / 2 - (s == 1 ? 12 : 5)), Vector2.one * size * 0.32f); Art.Set(si, s < st ? "Kit/star_on2" : "Kit/star_off2", Ui.Star, Gold); }
                if (nd.L.teach != null && !Quiet(nd.L.teach) && open && st == 0) { var bg2 = At(Ui.Img("New", col, new Color(0.78f, 0.26f, 0.22f), Ui.Rounded), nd.p + new Vector2(size * 0.52f, size * 0.42f), new Vector2(130, 48)); bg2.pixelsPerUnitMultiplier = 1.6f; var nt = Ui.Label("T", bg2.transform, Loc.T("ui.map.new"), 28, Color.white); nt.Bold(); nt.rectTransform.Place(0.05f, 0, 0.95f, 1); }
                if (!open) continue;
                var target = nd; Clickable(im, () => { sfx.Play("click"); if (meta.test) TestMenu(target.t, target.i); else StartLevel(target.t, target.i); });
            }

            var fog = Ui.Img("Fog", body, Color.white); fog.rectTransform.anchorMin = new Vector2(0, 1); fog.rectTransform.anchorMax = Vector2.one; fog.rectTransform.pivot = new Vector2(0.5f, 1); fog.rectTransform.sizeDelta = new Vector2(0, Fog + 40); fog.rectTransform.anchoredPosition = Vector2.zero; Art.Set(fog, "Map/fog", Ui.FadeUp, new Color(0.03f, 0.07f, 0.055f));
            var ft = Ui.Label("T", fog.transform, Loc.T("ui.map.fog"), 38, Cream).Shade(); ft.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); ft.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); ft.rectTransform.sizeDelta = new Vector2(900, 100);

            // Отряд стоит у текущего узла; после победы идёт к нему от прошлого.
            var tok = At(Ui.Img("Token", col, Color.clear), Vector2.zero, Vector2.one * 108); var tf = Portrait(tok.transform, out var th); th.Place(0, 0, 1, 1); Art.Set(tf, "Portraits/" + Db.D.Heroes[0].art, Ui.Circle, Gold);
            var tr = Ui.Img("Ring", th, Gold); Art.Set(tr, "UI/token_ring", Ui.Ring, Gold); tr.color = Gold; tr.rectTransform.Place(-0.04f, -0.04f, 1.04f, 1.04f);
            var up = new Vector2(0, here.size / 2 + 52); void Put(Vector2 p) { tok.rectTransform.anchoredPosition = p + up; }
            float vh = ((RectTransform)canvas.transform).rect.height; float ScrollOf(Vector2 p) => -Mathf.Clamp(p.y - vh * 0.42f, 0, Mathf.Max(0, height - vh));
            bool move = walk && from != null && from != here; Put(move ? from.p : here.p); body.anchoredPosition = new Vector2(0, ScrollOf(move ? from.p : here.p));
            if (move) { float s0 = body.anchoredPosition.y, s1 = ScrollOf(here.p); vfx.Tween(tok, 1.1f, t => { float k = Ease.InOut(t); Put(Curve(from.p, here.p, k) + Vector2.up * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 4)) * 26); if (autoGo != null || go == null) body.anchoredPosition = new Vector2(0, Mathf.Lerp(s0, s1, k)); }, () => sfx.Play("ready", 0.8f), 0.35f); }
            else { var basePos = here.p; vfx.Tween(tok, 600, t => Put(basePos + Vector2.up * Mathf.Abs(Mathf.Sin(Time.time * 2.4f)) * 12)); }
            mapAt = here.t + ":" + here.i;

            var top = Ui.Img("Top", screens, new Color(0.03f, 0.07f, 0.055f, 0.9f), Ui.FadeUp); top.rectTransform.anchorMin = new Vector2(0, 1); top.rectTransform.anchorMax = Vector2.one; top.rectTransform.pivot = new Vector2(0.5f, 0); top.rectTransform.sizeDelta = new Vector2(0, 230); top.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
            bool fighting = b != null && b.status == "play" && !b.fresh;
            var hud = Center(); StatBar(hud, () => { if (fighting) { ClearScreen(); Touch(); Hud(); } else TitleScreen(); });
            HeroesButton(hud);
            if (go != null) { autoGo = go; autoAt = Time.time + 1.9f; }
        }

        void TickScreens()
        {
            if (autoGo != null)
            {
                if (Input.GetMouseButtonDown(0) || Input.mouseScrollDelta.y != 0 || ModalOpen) autoGo = null;
                else if (Time.time >= autoAt) { var g = autoGo; autoGo = null; g(); return; }
            }
            if ((metaTick += Time.unscaledDeltaTime) < 0.5f) return;
            metaTick = 0;
            if (meta.Refill()) SaveMeta();
            MetaHud();
            if (modalLive != null) modalText.text = OnPaper(modalLive());
            // Ждали жизнь: как только она появилась, начинаем бой.
            if (waitLife != null && meta.lives > 0 && screen != "title") { var g = waitLife; waitLife = null; CloseModal(); g(); }
        }
    }
}
