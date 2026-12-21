using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Keepers.Game
{
    /// <summary>
    /// Экран боя: ход игры и порядок анимаций. Правила — в Keepers.Core, вид рун — в BoardView,
    /// частицы и лучи — в Vfx, сборка интерфейса — в BattleView.Layout.cs.
    /// </summary>
    public sealed partial class BattleView : MonoBehaviour
    {
        static readonly string[] Tracks = { "chapter1", "chapter2", "chapter3" };
        const float ShotTime = 0.34f, HintAfter = 7f;

        Battle b; Run run; Sfx sfx; Vfx vfx; BoardView board;
        bool busy, hammerMode, hinted;
        Cell? selected;
        double shownHp; int shownParty; float idle; int flying;

        string Track { get => PlayerPrefs.GetString("keepers.track", "chapter1"); set => PlayerPrefs.SetString("keepers.track", value); }
        int LevelIx { get => PlayerPrefs.GetInt("keepers.level", 0); set => PlayerPrefs.SetInt("keepers.level", value); }

        void Start()
        {
            sfx = GetComponent<Sfx>();
            BuildUi();
            if (handover == null) { StartLevel(null); return; }
            run = handover.run; b = handover; handover = null;
            // Имена и подсказки уровня уже на новом языке: берём их из заново загруженных данных.
            var fresh = Db.D.Track(run.track)[run.level]; b.L.name = fresh.name; b.L.teach = fresh.teach; if (b.L.phase2 != null) b.L.phase2 = fresh.phase2;
            ShowLevel(BoardView.Move.Instant);
        }

        static Battle handover;
        /// <summary>Отдаёт бой следующему экрану (смена языка в настройках).</summary>
        public void Handover() { if (b != null && b.status == "play") handover = b; }

        /* ---------- Бой ---------- */
        void StartLevel(int? partyHp)
        {
            run = Battle.NewRun(null, Track, LevelIx);
            run.partyHp = partyHp;
            b = new Battle(run, new Upgrades(), Rng.FromTime());
            ShowLevel(BoardView.Move.Fall);
            if (b.L.boss == true) { sfx.Play("roar"); Banner(b.L.name, new Color(1, 0.45f, 0.3f)); }
        }

        void ShowLevel(BoardView.Move mode)
        {
            busy = false; hammerMode = false; flying = 0; Deselect();
            resultPanel.SetActive(false);
            var L = b.L;
            Art.Set(bg, "Bg/" + Track, null, new Color(0.07f, 0.12f, 0.09f));
            title.text = $"{ChapterTitle()} · {LevelIx + 1}/{Db.D.Track(Track).Count}";
            Art.Set(foeFace, "Portraits/" + L.art, Ui.Circle, Ui.Hex(L.body ?? "#6b5a33"));
            foeFace.rectTransform.localScale = Vector3.one; foeFace.color = Color.white;
            foeRing.color = L.boss == true ? new Color(0.95f, 0.35f, 0.2f) : Gold;
            Say(L.teach != null ? (string)L.teach["text"] : Loc.T("ui.hint.default"));
            shownHp = b.foeHp; shownParty = b.party;
            foeBar.Reset(); partyBar.Reset(); relicBar.Reset();
            board.Clear();
            var s = b.TakeSnapshot();
            // Вступление: руны ссыпаются на доску.
            if (mode == BoardView.Move.Fall) for (int y = 0; y < b.H; y++) for (int x = 0; x < b.W; x++) if (s.board[y, x] != null) s.spawn[s.board[y, x].id] = y - b.H - 1;
            StartCoroutine(Intro(board.Show(s, mode)));
            Hud();
        }

        IEnumerator Intro(float wait) { busy = true; yield return new WaitForSeconds(wait); busy = false; Hud(); }

        string ChapterTitle()
        {
            int i = System.Array.IndexOf(Tracks, Track);
            return i >= 0 && i < Db.D.Chapters.Count ? Db.D.Chapters[i].title : Track;
        }

        static string ColorName(int c) => (string)Db.D.Raw["colors"][c]["name"];

        void Deselect() { selected = null; board.Select(null); Touch(); }
        void Touch() { idle = 0; if (hinted) { hinted = false; board.Hint(null, null); } }

        public void OnSwipe(int x, int y, int dx, int dy)
        {
            if (busy || b.status != "play" || hammerMode) return;
            Deselect();
            TrySwap(new Cell(x, y), new Cell(x + dx, y + dy));
        }

        public void OnTap(int x, int y)
        {
            if (busy || b.status != "play") return;
            var c = new Cell(x, y); Touch();
            if (hammerMode)
            {
                hammerMode = false; Clean();
                var r = b.Hammer(c);
                if (r != null) { sfx.Play("bomb"); vfx.Shock(CellPos(x, y), Gold, board.CellSize * 2.4f); vfx.Shake(boardFrame, 12); StartCoroutine(PlayResult(r, null, false)); }
                Hud(); return;
            }
            if (selected is Cell s)
            {
                Deselect();
                if (s.x == x && s.y == y) return;
                if (b.free || Mathf.Abs(s.x - x) + Mathf.Abs(s.y - y) == 1) { TrySwap(s, c); return; }
            }
            selected = c; board.Select(c); sfx.Play("click");
        }

        /// <summary>События прошлого хода не должны проиграться ещё раз.</summary>
        void Clean() { b.strike = null; b.heal = 0; b.booms.Clear(); }

        void TrySwap(Cell a, Cell c)
        {
            if (!b.Inside(c.x, c.y)) return;
            Clean();
            var r = b.Swap(a, c);
            if (!r.ok)
            {
                sfx.Play("bad");
                if (r.swapped != null) StartCoroutine(Bounce(r)); else board.Bump(a.x, a.y);
                return;
            }
            sfx.Play("swap");
            StartCoroutine(PlayResult(r, null, true));
        }

        IEnumerator Bounce(ActionResult r)
        {
            busy = true;
            yield return new WaitForSeconds(board.Show(r.swapped, BoardView.Move.Swap));
            yield return new WaitForSeconds(board.Show(r.back, BoardView.Move.Swap));
            busy = false;
        }

        void UseHero(int i)
        {
            if (busy || b.status != "play") return;
            Clean(); var r = b.UseHero(i); if (r == null) return;
            Deselect();
            sfx.Play("hero"); if (i == 2) sfx.Play("magic");
            var h = heroes[i]; var at = vfx.At(h.face);
            vfx.Shock(at, Elem.Bright(i), 330); vfx.Burst(at, i, 14);
            vfx.Tween(h.card, 0.4f, t => h.card.localScale = Vector3.one * (1 + 0.14f * Mathf.Sin(t * Mathf.PI)));
            Banner(Db.D.Heroes[i].name + "!", Elem.Bright(i));
            StartCoroutine(PlayResult(r, h.face, false, i));
        }

        void UseRelic()
        {
            if (busy) return;
            Clean(); var r = b.UseRelic(); if (r == null) return;
            Deselect(); sfx.Play("relic");
            vfx.Flash(null, new Color(1, 0.9f, 0.6f, 0.55f), 0.5f); vfx.Shock(vfx.At(boardFrame), Gold, 1300); vfx.Shake(boardFrame, 16, 0.45f);
            StartCoroutine(PlayResult(r, relicIcon, false, 4));
        }

        void UseBooster(string id)
        {
            if (busy || !b.CanBoost(id)) return;
            Deselect();
            if (id == "hammer") { hammerMode = !hammerMode; Say(hammerMode ? Loc.T("ui.hammer") : ""); Hud(); return; }
            Clean(); var r = b.UseBooster(id); if (r == null) return;
            sfx.Play("made"); vfx.Shock(vfx.At(boosts[id].button), Gold, 260);
            StartCoroutine(PlayResult(r, null, false));
        }

        /* ---------- Порядок анимаций ---------- */
        Vector2 CellPos(int x, int y) => vfx.At(board.CellAt(x, y));

        IEnumerator PlayResult(ActionResult r, Component from, bool swap, int elem = 4)
        {
            busy = true; movesText.text = Mathf.Max(0, b.moves).ToString(); Buttons();
            // Удары умений и Реликвии летят от героя.
            for (int k = 0; k < r.hits.Count && from != null; k++) Shoot(vfx.At(from), elem, r.hits[k], b.L.weak == elem, k * 0.11f, 62);
            if (r.hits.Count > 0) yield return new WaitForSeconds(0.2f);

            for (int i = 0; i < r.steps.Count; i++)
            {
                var st = r.steps[i];
                bool act = st.pop.Count > 0 || st.cracked.Count > 0 || st.flown > 0;
                if (act) yield return new WaitForSeconds(Explode(st));
                float d = board.Show(st.snap, i == 0 && swap ? BoardView.Move.Swap : BoardView.Move.Fall);
                if (st.convert) { sfx.Play("made"); d = Mathf.Max(d, 0.35f); }
                yield return new WaitForSeconds(d + (act ? 0.05f : 0));
            }
            // Ждём, пока долетят снаряды.
            for (float w = 0; flying > 0 && w < 1.5f; w += Time.deltaTime) yield return null;

            if (b.heal > 0) { vfx.Number(vfx.At(foeFace), "+" + Mathf.RoundToInt((float)b.heal), new Color(0.5f, 1, 0.5f), 60); sfx.Play("bubble"); shownHp += b.heal; Hud(); yield return new WaitForSeconds(0.25f); }
            if (b.strike != null) yield return FoeStrike(b.strike);

            yield return new WaitForSeconds(board.Show(b.TakeSnapshot(), BoardView.Move.Fall));
            if (shownParty < b.party) { vfx.Number(vfx.At(partyBar.root), "+" + (b.party - shownParty), new Color(0.55f, 1, 0.6f), 54); vfx.Burst(vfx.At(partyBar.root), 3, 10); }
            shownHp = b.foeHp; shownParty = b.party;
            if (r.msgs.Count > 0) Say(string.Join(" ", r.msgs.Skip(Mathf.Max(0, r.msgs.Count - 2))));
            busy = false; Touch(); Hud();
            if (b.status != "play") { busy = true; yield return Finish(); }
        }

        /// <summary>Взрыв одного шага каскада. Возвращает паузу до падения рун.</summary>
        float Explode(Step st)
        {
            float wait = 0.2f;
            if (st.pop.Count > 0) sfx.Play("pop", 1 + 0.07f * Mathf.Clamp(st.cascade - 1, 0, 6));
            foreach (string sp in st.fx.Select(f => f.sp == "row" || f.sp == "col" || f.sp == "jeff" ? "arrow" : f.sp).Distinct()) sfx.Play(sp);
            foreach (var f in st.fx) wait = Mathf.Max(wait, FxOf(f));

            foreach (var kind in st.cracked.Select(c => c.kind).Distinct())
            {
                bool gone = st.cracked.Any(c => c.kind == kind && c.left == 0);
                sfx.Play(kind == "ice" ? (gone ? "ice" : "icehit") : kind == "web" || kind == "root" ? kind : kind == "heart" && gone ? "heart" : gone ? "rockbreak" : "rockhit");
            }
            foreach (var c in st.cracked)
            {
                vfx.Burst(CellPos(c.x, c.y), c.kind == "ice" ? Elem.Frost : c.kind == "web" ? 4 : c.kind == "root" ? 0 : 1, c.left == 0 ? 12 : 6);
                board.Bump(c.x, c.y);
            }

            int orbs = 0; var by = new int[5]; var from = Vector2.zero;
            foreach (int id in st.pop)
            {
                if (!board.TryFind(id, out int x, out int y, out int c)) continue;
                var at = CellPos(x, y); board.Pop(id);
                vfx.Puff(at, Elem.Bright(c), board.CellSize * 1.7f);
                vfx.Burst(at, c, st.pop.Count > 14 ? 3 : 6);
                if (c < 0) continue;
                by[c]++; from += at;
                if (b.L.heroes != false && orbs++ < 9)
                {
                    var h = heroes[c];
                    vfx.Shot(at, vfx.At(h.face), Elem.Bright(c), 30, 0.42f, () => h.Pulse(), 0.05f + orbs * 0.02f, false);
                }
            }
            int n = by.Sum();
            if (st.dmg > 0 && b.L.goal != "flies" && n > 0)
            {
                int main = System.Array.IndexOf(by, by.Max());
                Shoot(from / n, main, st.dmg, st.wk > 0, 0.06f, Mathf.Clamp(44 + (float)st.dmg * 0.7f, 48, 110));
            }
            else if (st.dmg > 0 && b.L.goal != "flies") Shoot(vfx.At(boardFrame), 4, st.dmg, false, 0, 60);

            if (st.flown > 0)
            {
                sfx.Play("fly");
                for (int k = 0; k < st.flown; k++) vfx.Shot(vfx.At(boardFrame) + new Vector2(Random.Range(-300f, 300f), -380), vfx.At(foeFace), Elem.Bright(4), 60, 0.7f, null, k * 0.1f);
            }
            for (int k = 0; k < st.elemFx.Count; k++) vfx.Number(vfx.At(boardFrame) + new Vector2(0, -60 * k), st.elemFx[k].t, Elem.Bright(st.elemFx[k].c), 46, 1.1f);
            if (st.cascade >= 2) Banner(Loc.T("ui.cascade", st.cascade), st.cascade >= 4 ? new Color(1, 0.55f, 0.3f) : Gold);
            if (st.pop.Count >= 9 || st.fx.Any(f => f.sp == "bomb" || f.sp == "star")) vfx.Shake(boardFrame, Mathf.Min(20, 7 + st.pop.Count * 0.5f), 0.3f);
            return wait;
        }

        float FxOf(Fx f)
        {
            var at = CellPos(f.x, f.y); var col = Elem.Bright(f.c); float u = board.CellSize;
            switch (f.sp)
            {
                case "row":
                case "col":
                {
                    bool h = f.sp == "row"; int lo = f.a ?? 0, hi = f.b ?? (h ? b.W : b.H) - 1;
                    var p0 = h ? CellPos(lo, f.y) + Vector2.left * u / 2 : CellPos(f.x, lo) + Vector2.up * u / 2;
                    var p1 = h ? CellPos(hi, f.y) + Vector2.right * u / 2 : CellPos(f.x, hi) + Vector2.down * u / 2;
                    vfx.Beam(p0, p1, at, col, u * 1.25f);
                    return 0.24f;
                }
                case "bomb": vfx.Shock(at, col, u * 3.6f); vfx.Burst(at, f.c, 14, 1.7f); return 0.26f;
                case "jeff": vfx.Shot(vfx.At(heroes[0].face), at, col, 46, 0.22f, () => { vfx.Shock(at, col, u * 1.6f); }); return 0.26f;
                case "star": vfx.Flash(null, new Color(1, 0.97f, 0.8f, 0.5f), 0.4f); vfx.Shock(at, Elem.Bright(4), u * 7); vfx.Burst(at, 4, 26, 2.2f); return 0.32f;
                case "falcon":
                {
                    vfx.Shock(at, col, u * 3);
                    if (f.tx == null) return 0.24f;
                    var to = CellPos(f.tx.Value, f.ty ?? f.y);
                    vfx.Shot(at, to, Color.white, 70, 0.3f, () => { vfx.Shock(to, col, u * 3); vfx.Burst(to, f.c, 10, 1.3f); });
                    return 0.36f;
                }
            }
            return 0.2f;
        }

        void Shoot(Vector2 from, int elem, double dmg, bool weak, float delay, float size)
        {
            flying++; var owner = b;
            vfx.Shot(from, vfx.At(foeFace), Elem.Bright(elem), size, ShotTime, () =>
            {
                if (owner != b) return;
                flying--; HitFoe(elem, dmg, weak);
            }, delay);
        }

        void HitFoe(int elem, double dmg, bool weak)
        {
            var at = vfx.At(foeFace);
            shownHp = System.Math.Max(0, shownHp - dmg); Hud();
            sfx.Play(dmg >= 40 ? "hitbig" : "hit");
            vfx.Burst(at, elem, dmg >= 40 ? 18 : 9, 1.3f); vfx.Shock(at, Elem.Bright(elem), dmg >= 40 ? 340 : 230);
            vfx.Number(at + new Vector2(Random.Range(-60f, 60f), 20), "−" + Mathf.Max(1, Mathf.RoundToInt((float)dmg)) + (weak ? "!" : ""), weak ? new Color(1, 0.8f, 0.25f) : Color.white, dmg >= 40 ? 84 : weak ? 72 : 58);
            vfx.Shake(foeBody, dmg >= 40 ? 20 : 11, 0.26f);
            foeFlash = 1;
        }

        IEnumerator FoeStrike(Strike s)
        {
            if (b.booms.Count > 0)
            {
                sfx.Play("mine");
                foreach (var c in b.booms) { var p = CellPos(c.x, c.y); vfx.Shock(p, new Color(1, 0.6f, 0.2f), board.CellSize * 3); vfx.Burst(p, 2, 18, 1.6f); }
                vfx.Shake(boardFrame, 18); yield return new WaitForSeconds(0.28f);
            }
            var target = vfx.At(partyBar.root);
            if (!s.mine)
            {
                // Замах и выпад портрета.
                vfx.Tween(foeBody, 0.42f, t => foeBody.localScale = Vector3.one * (t < 0.45f ? 1 - 0.1f * Ease.Out(t / 0.45f) : 0.9f + 0.36f * Mathf.Sin((t - 0.45f) / 0.55f * Mathf.PI) + 0.1f * (t - 0.45f) / 0.55f));
                if (Db.D.Raw["foeVoice"]?[b.L.art] is Newtonsoft.Json.Linq.JToken voice) sfx.Play((string)voice);
                yield return new WaitForSeconds(0.26f);
            }
            sfx.Play(s.blocked ? "block" : "claw");
            if (s.blocked)
            {
                vfx.Shock(target, Elem.Bright(3), 520); vfx.Number(target, Loc.T("ui.block"), Elem.Bright(3), 64);
            }
            else if (s.dmg > 0)
            {
                vfx.Claws(target, 300); vfx.Flash(Ui.Vignette, new Color(0.85f, 0.08f, 0.04f, 0.85f), 0.55f);
                vfx.Number(target + Vector2.up * 20, "−" + Mathf.RoundToInt((float)s.dmg), new Color(1, 0.4f, 0.3f), 76);
                vfx.Shake(boardFrame, 15); vfx.Shake(heroRow, 13);
                shownParty = Mathf.Min(shownParty, b.party); Hud();
            }
            yield return new WaitForSeconds(0.3f);
            if (s.counter > 0)
            {
                Shoot(vfx.At(heroes[1].face), 1, s.counter, b.L.weak == 1, 0, 70);
                yield return new WaitForSeconds(ShotTime + 0.1f);
            }
        }

        /* ---------- Итог ---------- */
        IEnumerator Finish()
        {
            bool win = b.status == "win"; Hud();
            if (win)
            {
                if (b.L.goal != "flies")
                {
                    for (int k = 0; k < 3; k++) { var p = vfx.At(foeFace) + Random.insideUnitCircle * 60; vfx.Shock(p, Gold, 260); vfx.Burst(p, 4, 14, 1.6f); vfx.Shake(foeBody, 16, 0.2f); sfx.Play("hit"); yield return new WaitForSeconds(0.16f); }
                    vfx.Tween(foeFace, 0.45f, t => { foeFace.rectTransform.localScale = Vector3.one * (1 - 0.75f * Ease.In(t)); foeFace.color = new Color(1 - 0.6f * t, 1 - 0.6f * t, 1 - 0.6f * t, 1 - t); });
                }
                vfx.Confetti(); sfx.Play("confetti");
                yield return new WaitForSeconds(0.75f);
            }
            else yield return new WaitForSeconds(0.4f);
            ShowResult(win);
        }

        void ShowResult(bool win)
        {
            sfx.Play(win ? "win" : "lose");
            resultTitle.text = Loc.T(win ? "ui.win" : "ui.lose"); resultTitle.color = win ? Gold : new Color(0.95f, 0.5f, 0.4f);
            resultText.text = win ? Loc.T("ui.win.text", b.moves, b.FinaleEmbers()) : b.reason;
            bool near = !win && b.NearWin();
            resultExtra.gameObject.SetActive(near);
            ((RectTransform)resultMain.transform).Place(near ? 0.52f : 0.25f, 0.07f, near ? 0.93f : 0.75f, win ? 0.25f : 0.31f); ((RectTransform)resultExtra.transform).Place(0.07f, 0.07f, 0.48f, 0.31f);
            resultMain.GetComponentInChildren<Text>().text = Loc.T(win ? "ui.next" : "ui.retry");
            // Без звёзд карточка ниже, чтобы не было пустого места.
            resultCard.sizeDelta = new Vector2(860, win ? 680 : 470);
            resultTitle.rectTransform.Place(0.05f, win ? 0.48f : 0.66f, 0.95f, win ? 0.66f : 0.92f); resultText.rectTransform.Place(0.06f, win ? 0.28f : 0.38f, 0.94f, win ? 0.47f : 0.64f);
            int stars = !win ? 0 : b.moves >= b.L.moves * Db.R.starMoves[1] ? 3 : b.moves >= b.L.moves * Db.R.starMoves[0] ? 2 : 1;
            resultPanel.SetActive(true);
            vfx.Tween(resultDim, 0.25f, t => resultDim.color = new Color(0.01f, 0.03f, 0.02f, 0.78f * t));
            vfx.Tween(resultCard, 0.38f, t => resultCard.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1, Ease.Back(t)));
            for (int i = 0; i < 3; i++)
            {
                var im = resultStars[i]; im.transform.parent.gameObject.SetActive(win); im.enabled = false;
                if (i >= stars) continue;
                int k = i;
                vfx.Tween(im, 0.35f, t => { im.enabled = true; im.rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(2.2f, 1, Ease.Back(t)); }, () => { sfx.Play("ready", 1 + k * 0.15f); vfx.Burst(vfx.At(im), 4, 14); }, 0.35f + i * 0.25f);
            }
        }

        void OnResultMain()
        {
            sfx.Play("click");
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
            if (!b.ExtraMoves()) return;
            resultPanel.SetActive(false); busy = false; Touch(); Banner(Loc.T("ui.movesgain", "+" + Db.R.nearWinMoves), Gold); Say(Loc.T("ui.almost", Db.R.nearWinMoves)); Hud();
        }

        /* ---------- Каждый кадр ---------- */
        void Update()
        {
            if (b == null) return;
            FitSafeArea();
            float dt = Mathf.Min(Time.deltaTime, 0.05f), now = Time.time;
            foeBar.Tick(dt); partyBar.Tick(dt); relicBar.Tick(dt);
            foeHpText.text = b.L.goal == "flies" ? Loc.T("ui.flies", b.fliesGot, b.L.flies) : $"{Mathf.Max(0, Mathf.CeilToInt(foeBar.v * (float)b.foeMax))} / {b.foeMax}";
            // Враг дышит, при ударе вспыхивает.
            foeFlash = Mathf.MoveTowards(foeFlash, 0, dt * 5); foeWhite.color = new Color(1, 1, 1, 0.75f * foeFlash);
            if (b.status == "play") foeFace.rectTransform.localScale = Vector3.one * (1.03f + 0.02f * Mathf.Sin(now * 1.8f));
            bool danger = b.status == "play" && b.L.dmg > 0 && b.timer <= 1;
            foeDanger.color = new Color(1, 0.25f, 0.1f, Mathf.MoveTowards(foeDanger.color.a, danger ? 0.55f + 0.25f * Mathf.Sin(now * 6) : 0, dt * 3));
            foreach (var h in heroes) h.Tick(dt, now);
            bool relicReady = b.relic >= 100 && b.L.relic != false && !b.RelicSpent();
            relicGlow.color = Vfx.Fade(Gold, relicReady ? 0.45f + 0.25f * Mathf.Sin(now * 5) : 0);
            if (!busy && b.status == "play" && !hinted && selected == null && !hammerMode && (idle += dt) > HintAfter)
            {
                hinted = true;
                if (Bot.BestMove(b) is (Cell, Cell) m) board.Hint(m.Item1, m.Item2);
            }
        }
    }
}
