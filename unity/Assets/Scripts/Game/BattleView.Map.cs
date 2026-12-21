using System;
using System.Collections.Generic;
using System.Linq;
using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Keepers.Game
{
    /// <summary>Экраны вне боя: титул и Карта пути. Вид и правила — как в прототипе (mapScreen, titleScreen).</summary>
    public sealed partial class BattleView
    {
        RectTransform screens, screenSafe; string screen = ""; // "", title, map
        bool Overlay => screen != "" || ModalOpen;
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
                var p = Ui.Img("Chip", bar, PanelColor, Ui.Rounded); p.rectTransform.Place(x0, 0, x1, 1); p.Frame(Line); if (fn != null) Clickable(p, () => { sfx.Play("click"); fn(); });
                var im = Ui.Img("I", p.transform, Color.white); im.preserveAspect = true; Art.Set(im, "Icons/" + icon, Ui.Circle, Gold); var r = im.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0, 0.5f); r.sizeDelta = Vector2.one * 54; r.anchoredPosition = new Vector2(40, 0);
                var t = Ui.Label("T", p.transform, "", 34, Cream); t.fontStyle = FontStyle.Bold; t.rectTransform.Place(0, 0, 1, 1); t.rectTransform.offsetMin = new Vector2(70, 8); t.rectTransform.offsetMax = new Vector2(-10, -8); return (t, im);
            }
            void Icon(string icon, float x0, float x1, Action fn)
            {
                var p = Ui.Img("Btn", bar, PanelColor, Ui.Rounded); p.rectTransform.Place(x0, 0, x1, 1); p.Frame(Line); Clickable(p, () => { sfx.Play("click"); fn(); });
                var im = Ui.Img("I", p.transform, Cream); Art.Set(im, "Icons/" + icon, Ui.Gear, Cream); Square(im.rectTransform, 0.5f, 0.5f, 54);
            }
            float x = back != null ? 0.12f : 0.02f; if (back != null) Icon("back", 0.02f, 0.11f, back);
            float w = 0.875f - x; float[] cut = { 0, 0.2f, 0.52f, 0.76f, 1 }; float X(int i) => x + w * cut[i];
            var s = Chip("star_on", X(0), X(1) - 0.01f, null); var l = Chip("life", X(1), X(2) - 0.01f, LivesInfo); var c = Chip("copper", X(2), X(3) - 0.01f, () => Shop()); var g = Chip("gold", X(3), X(4) - 0.01f, () => Shop());
            Icon("gear", 0.885f, 0.98f, Settings);
            bars.Add((s.Item1, l.Item1, l.Item2, c.Item1, g.Item1)); MetaHud();
        }

        void MetaHud()
        {
            foreach (var x in bars)
            {
                x.star.text = meta.AllStars().ToString(); x.copper.text = meta.embers.ToString(); x.gold.text = meta.gems.ToString();
                x.life.text = $"{meta.lives}/{Db.R.livesMax}" + (meta.lives < Db.R.livesMax ? "  <size=26>" + meta.NextLife() + "</size>" : "");
                Art.Set(x.heart, meta.lives > 0 ? "Icons/life" : "Icons/life_empty", Ui.Circle, Color.red);
            }
        }

        /* ---------- Титул ---------- */
        void TitleScreen()
        {
            OpenScreen("title"); sfx.Prepare();
            var bgIm = Ui.Img("Bg", screens, Color.white); bgIm.rectTransform.Place(0, 0, 1, 1); Art.Set(bgIm, "Bg/title", null, new Color(0.07f, 0.12f, 0.09f)); var f = bgIm.gameObject.AddComponent<AspectRatioFitter>(); f.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; f.aspectRatio = 1080f / 1920;
            var c = Center(); StatBar(c, null); bool has = meta.AnyProgress;
            var t = Ui.Label("Title", c, Loc.T("ui.title"), 112, Gold).Shade(5); t.fontStyle = FontStyle.Bold; t.rectTransform.Place(0.05f, 0.69f, 0.95f, 0.87f);
            var sub = Ui.Label("Sub", c, Loc.T(has ? "ui.title.back" : "ui.title.sub"), 38, Cream).Shade(); sub.rectTransform.Place(0.08f, 0.63f, 0.92f, 0.69f);
            for (int i = 0; i < 5; i++)
            {
                int k = i; var face = Portrait(c, out var h); Square(h, 0.14f + i * 0.18f, 0.545f + (i % 2 == 0 ? 0 : 0.018f), 190); Art.Set(face, "Portraits/" + Db.D.Heroes[i].art, Ui.Circle, Elem.Main(i));
                var ring = Ui.Img("Ring", h, Color.Lerp(Elem.Main(i), Color.white, 0.2f), Ui.Ring); ring.rectTransform.Place(0, 0, 1, 1);
                // Не с нуля: если браузер притормозит кадры на старте, портреты всё равно видны.
                vfx.Tween(h, 0.45f, x => h.localScale = Vector3.one * Mathf.LerpUnclamped(0.7f, 1, Ease.Back(x)), null, 0.1f + 0.1f * k); h.localScale = Vector3.one * 0.7f;
            }
            Button Big(string name, string text, string icon, float x0, float y0, float x1, float y1, bool gold, Action fn)
            {
                var im = Ui.Img(name, c, Color.white); im.sprite = Art.Get(gold ? "UI/button" : "UI/button_dark"); im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 1.5f; im.rectTransform.Place(x0, y0, x1, y1);
                var bt = Clickable(im, () => { sfx.Play("click"); fn(); });
                var l = Ui.Label("T", im.transform, text, gold ? 58 : 38, gold ? new Color(0.16f, 0.1f, 0.02f) : Cream, icon == null ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft); l.fontStyle = FontStyle.Bold; l.rectTransform.Place(icon == null ? 0.05f : 0.29f, 0.14f, 0.95f, 0.92f);
                if (icon != null) { var ic = Ui.Img("I", im.transform, Color.white); Art.Set(ic, icon, Ui.Circle, Gold); ic.preserveAspect = true; Square(ic.rectTransform, 0.16f, 0.54f, 70); }
                return bt;
            }
            Big("Play", Loc.T(has ? "ui.title.continue" : "ui.title.new"), null, 0.14f, 0.36f, 0.86f, 0.445f, true, () => MapScreen());
            bool run = meta.Unlocked("run");
            Big("Run", Loc.T("ui.run"), run ? "Icons/campfire" : "Map/lock", 0.05f, 0.265f, 0.495f, 0.34f, false, () => { if (run) StartRun(); else Toast(Loc.T("ui.run.locked")); });
            Big("Ach", Loc.T("ui.ach"), "Icons/trophy", 0.505f, 0.265f, 0.95f, 0.34f, false, Achievements);
            Big("Skills", Loc.T("ui.skills"), "Icons/paw", 0.05f, 0.18f, 0.495f, 0.255f, false, () => Skills());
            Big("Shop", Loc.T("ui.shop"), "Icons/shop", 0.505f, 0.18f, 0.95f, 0.255f, false, () => Shop());
            if (has) Big("New", Loc.T("ui.title.new"), null, 0.3f, 0.095f, 0.7f, 0.16f, false, () => Window(Loc.T("ui.new.title"), Loc.T("ui.new.text"),
                new List<Item> { new Item { title = Loc.T("ui.new.yes"), color = new Color(0.5f, 0.2f, 0.15f), fn = () => { meta = Meta.New(); b = null; mapAt = null; SaveMeta(); TitleScreen(); } } }, Loc.T("ui.cancel"), CloseModal, tapOut: true));
        }

        /* ---------- Карта пути ---------- */
        static readonly (string id, string top, string bottom, string[] deco)[] Zones =
        {
            ("chapter1", "#2d5a34", "#1d3d27", new[] { "pine", "pine", "oak", "rock" }),
            ("chapter2", "#3b4a2a", "#26331f", new[] { "reed", "pond", "reed", "rock" }),
            ("chapter3", "#3a2c45", "#231b2d", new[] { "web", "shroom", "web", "oak" }),
        };
        const float RowH = 250, Bottom = 340, BannerH = 390, Fog = 560;
        sealed class Node { public string t; public int i; public Vector2 p; public bool locked; public Level L; }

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
            var nodes = new List<Node>(); float y = Bottom; int j = 0; var rnd = new Rng(7);
            foreach (var ch in shown)
            {
                bool locked = !meta.ChapterOpen(ch.id); var Z = Zones.FirstOrDefault(z => z.id == ch.id); if (Z.id == null) Z = Zones[0];
                float y0 = nodes.Count == 0 ? 0 : y, bannerY = y + BannerH / 2; y += BannerH;
                for (int i = 0; i < Meta.Count(ch.id); i++) { nodes.Add(new Node { t = ch.id, i = i, L = Db.D.Track(ch.id)[i], locked = locked, p = new Vector2(540 + 300 * Mathf.Sin(j++ * 0.9f + 0.6f), y) }); y += RowH; }
                var zone = Ui.Img("Zone", body, Ui.Hex(Z.top)); var zr = zone.rectTransform; zr.anchorMin = Vector2.zero; zr.anchorMax = new Vector2(1, 0); zr.pivot = new Vector2(0.5f, 0); zr.anchoredPosition = new Vector2(0, y0); zr.sizeDelta = new Vector2(0, y - y0 + (ch == shown[shown.Count - 1] ? Fog : 0)); zone.transform.SetSiblingIndex(shown.IndexOf(ch));
                var low = Ui.Img("Low", zone.transform, Ui.Hex(Z.bottom), Ui.FadeUp); low.rectTransform.Place(0, 0, 1, 1);
                if (locked) { var d = Ui.Img("Dark", zone.transform, new Color(0, 0, 0, 0.45f)); d.rectTransform.Place(0, 0, 1, 1); }
                for (int q = 0; q * 190 < y - y0; q++) { var d = Ui.Img("Deco", col, locked ? new Color(0.45f, 0.45f, 0.45f) : Color.white); d.preserveAspect = true; Art.Set(d, "Map/deco_" + rnd.Pick(Z.deco), null, Color.clear); if (locked) d.color = new Color(0.45f, 0.45f, 0.45f); At(d, new Vector2((q % 2 == 1 ? rnd.Int(14) + 5 : 82 + rnd.Int(13)) * 10.8f, y0 + 80 + q * 190 + rnd.Int(80)), Vector2.one * (130 + rnd.Int(50))); }
                var ban = At(Ui.Img("Banner", col, new Color(0.13f, 0.09f, 0.05f, 0.94f), Ui.Rounded), new Vector2(540, bannerY), new Vector2(800, 150)); ban.Frame(locked ? Line : Gold);
                var bt = Ui.Label("T", ban.transform, ch.title, 46, locked ? Soft : Gold); bt.fontStyle = FontStyle.Bold; bt.rectTransform.Place(0.04f, 0.45f, 0.96f, 0.94f);
                var bs = Ui.Label("S", ban.transform, locked ? Loc.T("ui.map.locked", Meta.Number(ch.id) - 1) : meta.Done(ch.id) ? Loc.T("ui.map.done", meta.Stars(ch.id), Meta.Count(ch.id) * 3) : Loc.T("ui.map.stars", meta.Stars(ch.id), Meta.Count(ch.id) * 3), 32, Soft); bs.rectTransform.Place(0.04f, 0.08f, 0.96f, 0.46f);
            }
            float height = y + Fog; body.sizeDelta = new Vector2(0, height);

            // Тропа: точки вдоль плавной кривой от деревни вверх.
            Vector2 Curve(Vector2 a, Vector2 z, float k) { float m = (a.y + z.y) / 2; var p1 = new Vector2(a.x, m); var p2 = new Vector2(z.x, m); float u = 1 - k; return u * u * u * a + 3 * u * u * k * p1 + 3 * u * k * k * p2 + k * k * k * z; }
            var banners = col.Cast<Transform>().Where(x => x.name == "Banner").ToList();
            var home = new Vector2(540, 200); var prev = home;
            foreach (var nd in nodes)
            {
                var col2 = nd.locked ? new Color(0, 0, 0, 0.4f) : nd.i <= meta.Passed(nd.t) ? new Color(0.93f, 0.8f, 0.5f) : new Color(1, 1, 1, 0.28f);
                int n = Mathf.RoundToInt(Vector2.Distance(prev, nd.p) / 42);
                for (int k = 1; k < n; k++) At(Ui.Img("Dot", col, col2, Ui.Circle), Curve(prev, nd.p, k / (float)n), Vector2.one * 20);
                prev = nd.p;
            }
            foreach (var x in banners) x.SetAsLastSibling(); // таблички глав поверх тропы
            var vil = At(Ui.Img("Village", col, Color.white), home, Vector2.one * 210); vil.preserveAspect = true; Art.Set(vil, "Map/village", Ui.Circle, Gold);
            At(Ui.Label("VillageT", col, Loc.T("ui.map.home"), 34, Cream).Shade(), new Vector2(540, 70), new Vector2(700, 50));

            var cur = meta.Current(); bool allDone = meta.Done(cur.t); Node here = null, from = null;
            foreach (var nd in nodes)
            {
                bool boss = nd.L.boss == true, open = !nd.locked && meta.LevelOpen(nd.t, nd.i), gate = boss && open && !meta.BossOpen(nd.t), isCur = nd.t == cur.t && nd.i == cur.i;
                int st = nd.locked ? 0 : meta.StarsAt(nd.t, nd.i); float size = boss ? 210 : 158;
                if (isCur) here = nd; if (nd.t + ":" + nd.i == mapAt) from = nd;
                if (isCur && !allDone) { var gl = At(Ui.Img("Glow", col, Gold, Ui.Glow), nd.p, Vector2.one * 330); vfx.Tween(gl, 600, t => gl.color = Vfx.Fade(Gold, 0.45f + 0.25f * Mathf.Sin(Time.time * 4))); }
                var im = At(Ui.Img("Node", col, Color.white), nd.p, Vector2.one * size); Art.Set(im, "Map/node_" + (nd.locked ? "locked" : !open ? "shut" : st > 0 ? "done" : "open"), Ui.Circle, Gold);
                if (boss && !nd.locked) { var f = Portrait(im.transform, out var h); h.Place(0.08f, 0.1f, 0.92f, 0.94f); Art.Set(f, "Portraits/" + nd.L.art, Ui.Circle, Gold); if (!open) f.color = new Color(0.45f, 0.45f, 0.45f); }
                else { var num = Ui.Label("N", im.transform, nd.locked ? "?" : (nd.i + 1).ToString(), 62, open ? Color.white : new Color(1, 1, 1, 0.5f)).Shade(3); num.fontStyle = FontStyle.Bold; num.rectTransform.Place(0.1f, 0.1f, 0.9f, 0.95f); }
                if (!open && !nd.locked) { var lk = Ui.Img("Lock", im.transform, Color.white); Art.Set(lk, "Map/lock", Ui.Circle, Gold); Square(lk.rectTransform, 0.84f, 0.2f, 58); }
                if (gate) { var g = At(Ui.Img("Gate", col, new Color(0.13f, 0.09f, 0.05f, 0.94f), Ui.Rounded), nd.p + new Vector2(0, -size / 2 - 22), new Vector2(190, 56)); g.pixelsPerUnitMultiplier = 1.5f; var gt = Ui.Label("T", g.transform, $"{meta.Stars(nd.t, true)}/{Meta.Info(nd.t).bossStars}", 34, Gold); gt.fontStyle = FontStyle.Bold; gt.rectTransform.Place(0.05f, 0, 0.68f, 1); var gs = Ui.Img("S", g.transform, Color.white); Art.Set(gs, "Icons/star_on", Ui.Star, Gold); Square(gs.rectTransform, 0.8f, 0.5f, 42); }
                else if (st > 0) for (int s = 0; s < 3; s++) { var si = At(Ui.Img("S", col, Color.white), nd.p + new Vector2((s - 1) * 48, -size / 2 - (s == 1 ? 20 : 12)), Vector2.one * 50); Art.Set(si, s < st ? "Icons/star_on" : "Icons/star_off", Ui.Star, Gold); }
                if (nd.L.teach != null && open && st == 0) { var bg2 = At(Ui.Img("New", col, new Color(0.78f, 0.26f, 0.22f), Ui.Rounded), nd.p + new Vector2(size * 0.52f, size * 0.42f), new Vector2(130, 48)); bg2.pixelsPerUnitMultiplier = 1.6f; var nt = Ui.Label("T", bg2.transform, Loc.T("ui.map.new"), 28, Color.white); nt.fontStyle = FontStyle.Bold; nt.rectTransform.Place(0.05f, 0, 0.95f, 1); }
                if (!open) continue;
                var target = nd; Clickable(im, () => { sfx.Play("click"); StartLevel(target.t, target.i); });
            }

            var fog = Ui.Img("Fog", body, Color.white); fog.rectTransform.anchorMin = new Vector2(0, 1); fog.rectTransform.anchorMax = Vector2.one; fog.rectTransform.pivot = new Vector2(0.5f, 1); fog.rectTransform.sizeDelta = new Vector2(0, Fog + 40); fog.rectTransform.anchoredPosition = Vector2.zero; Art.Set(fog, "Map/fog", Ui.FadeUp, new Color(0.03f, 0.07f, 0.055f));
            var ft = Ui.Label("T", fog.transform, Loc.T("ui.map.fog"), 38, Cream).Shade(); ft.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); ft.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); ft.rectTransform.sizeDelta = new Vector2(900, 100);

            // Отряд стоит у текущего узла; после победы идёт к нему от прошлого.
            var tok = At(Ui.Img("Token", col, Color.clear), Vector2.zero, Vector2.one * 124); var tf = Portrait(tok.transform, out var th); th.Place(0, 0, 1, 1); Art.Set(tf, "Portraits/" + Db.D.Heroes[0].art, Ui.Circle, Gold);
            var tr = Ui.Img("Ring", th, Gold); Art.Set(tr, "UI/token_ring", Ui.Ring, Gold); tr.color = Gold; tr.rectTransform.Place(-0.04f, -0.04f, 1.04f, 1.04f);
            var up = new Vector2(0, 128); void Put(Vector2 p) { tok.rectTransform.anchoredPosition = p + up; }
            float vh = ((RectTransform)canvas.transform).rect.height; float ScrollOf(Vector2 p) => -Mathf.Clamp(p.y - vh * 0.42f, 0, Mathf.Max(0, height - vh));
            bool move = walk && from != null && from != here; Put(move ? from.p : here.p); body.anchoredPosition = new Vector2(0, ScrollOf(move ? from.p : here.p));
            if (move) { float s0 = body.anchoredPosition.y, s1 = ScrollOf(here.p); vfx.Tween(tok, 1.1f, t => { float k = Ease.InOut(t); Put(Curve(from.p, here.p, k) + Vector2.up * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 4)) * 26); if (autoGo != null || go == null) body.anchoredPosition = new Vector2(0, Mathf.Lerp(s0, s1, k)); }, () => sfx.Play("ready", 0.8f), 0.35f); }
            else { var basePos = here.p; vfx.Tween(tok, 600, t => Put(basePos + Vector2.up * Mathf.Abs(Mathf.Sin(Time.time * 2.4f)) * 12)); }
            mapAt = here.t + ":" + here.i;

            var top = Ui.Img("Top", screens, new Color(0.03f, 0.07f, 0.055f, 0.9f), Ui.FadeUp); top.rectTransform.anchorMin = new Vector2(0, 1); top.rectTransform.anchorMax = Vector2.one; top.rectTransform.pivot = new Vector2(0.5f, 0); top.rectTransform.sizeDelta = new Vector2(0, 230); top.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
            bool fighting = b != null && b.status == "play" && !b.fresh;
            StatBar(Center(), () => { if (fighting) { ClearScreen(); Touch(); Hud(); } else TitleScreen(); });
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
            if (modalLive != null) modalText.text = Rich(modalLive());
            // Ждали жизнь: как только она появилась, начинаем бой.
            if (waitLife != null && meta.lives > 0 && screen != "title") { var g = waitLife; waitLife = null; CloseModal(); g(); }
        }
    }
}
