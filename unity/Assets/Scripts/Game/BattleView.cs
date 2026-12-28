using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;
using static Keepers.Game.Palette;
using static Keepers.Game.Widgets;

namespace Keepers.Game
{
    /// <summary>
    /// Экран боя: ход игры и порядок анимаций. Правила — в Keepers.Core, вид рун — в BoardView,
    /// частицы и лучи — в Vfx, сборка интерфейса — в BattleView.Layout.cs.
    /// </summary>
    public sealed partial class BattleView : MonoBehaviour
    {
        const float ShotTime = 0.34f, HintAfter = 7f * GameBoot.AnimSpeed;

        Battle b; Run run; Sfx sfx; Vfx vfx; BoardView board;
        bool busy, hinted;
        Cell? selected;
        bool half, low; double shownHp; int shownParty, shownLeft; float idle, glint; int flying, broken, propped, shuffles, wounds, hintTurn = -99;

        Coroutine turn;

        /// <summary>
        /// Анимация хода читает b. При выходе из начатого боя b = null, и старая анимация упала бы на нём
        /// (в веб-сборке это не исключение, а падение страницы), поэтому её останавливаем.
        /// </summary>
        void PlayTurn(IEnumerator e) { StopTurn(); turn = StartCoroutine(e); }

        void StopTurn() { if (turn != null) StopCoroutine(turn); turn = null; }

        void ShowLevel(BoardView.Move mode)
        {
            busy = false; next = null; StopAiming(); flying = 0; Deselect();
            half = low = false; hintTurn = -99; foreach (var h in heroes) h.hint = false;
            var L = b.L; PickTheme();
            var place = run.track != null ? Meta.Info(run.track) : Db.D.Chapters[run.level % Db.D.Chapters.Count];
            Backdrop("Bg/" + place.id + "_art");
            title.text = $"{run.level + 1}/{Meta.Count(run.track)}"; // глава видна на карте, здесь только номер уровня
            stage.Show(L, mode == BoardView.Move.Instant); foe.Show(L);
            shownHp = b.foeHp; shownParty = b.party; shownLeft = GoalCount();
            partyBar.Reset(); boostRow.RelicBar.Reset();
            board.Clear(); board.Shape(b); ShowMark(); broken = b.broken; propped = b.propped; shuffles = b.shuffles; wounds = b.WoundedN();
            var s = b.TakeSnapshot();
            // Вступление: руны ссыпаются на доску.
            if (mode == BoardView.Move.Fall) for (int y = 0; y < b.H; y++) for (int x = 0; x < b.W; x++) if (s.board[y, x] != null) s.spawn[s.board[y, x].id] = y - b.H - 1;
            StartCoroutine(Intro(board.Show(s, mode)));
            Hud();
        }

        string backdrop;

        /// <summary>Фон главы. Фон прошлой главы, её карты и титул больше не нужны: освобождаем память.</summary>
        void Backdrop(string art)
        {
            if (art == backdrop) return;
            bool moved = backdrop != null; if (moved) Art.Forget(backdrop);
            backdrop = art; Art.Set(bg, art, null, new Color(0.07f, 0.12f, 0.09f));
            if (!moved) return;
            Art.Forget("Bg/title_village"); vfx.After(0.01f, Art.Sweep); // экран карты Unity удалит в конце кадра
        }

        IEnumerator Intro(float wait) { busy = true; yield return new WaitForSeconds(wait); busy = false; Hud(); AnnounceSkills(); ShowLesson(); }


        void Deselect() { selected = null; board.Select(null); Touch(); }
        void Touch() { idle = 0; if (hinted) { hinted = false; board.Hint(null, null); } }

        /// <summary>Отметка на доске: удар босса или трещина в своде. Вместе их не бывает.</summary>
        void ShowMark()
        {
            bool fresh = board.Marked().Count == 0; board.Mark(b.tele ?? b.cave, b.tele == null);
            if (fresh && b.tele != null) { sfx.Play("rip"); vfx.Shake(boardFrame, 10); Haptics.Medium(); } else if (fresh && b.cave != null) sfx.Play("rockhit");
        }

        /// <summary>События прошлого хода не должны проиграться ещё раз.</summary>
        void Clean() { b.strike = null; b.heal = 0; b.bite = 0; b.burn = 0; b.booms.Clear(); }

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
            sfx.Play("swap"); LessonMoved();
            PlayTurn(PlayResult(r, null, true));
        }

        IEnumerator Bounce(ActionResult r)
        {
            busy = true;
            yield return new WaitForSeconds(board.Show(r.swapped, BoardView.Move.Swap));
            yield return new WaitForSeconds(board.Show(r.back, BoardView.Move.Swap));
            busy = false; PlayNext();
        }

        void UseHero(int i)
        {
            if (busy || b.status != "play") return;
            string act = b.HeroAct(i);
            Clean(); var r = b.UseHero(i); if (r == null) { sfx.Play("click"); HeroInfo(i); return; }
            Deselect(); if (lesson == Lesson.Hero) StopLesson();
            sfx.Play("hero"); Voice(i); if (i == Hero.Sem) sfx.Play("magic");
            var h = heroes[i]; var at = vfx.At(h.face); h.hint = false;
            vfx.Shock(at, Elem.Bright(i), 330); vfx.Burst(at, i, 14);
            vfx.Tween(h.card, 0.4f, t => h.card.localScale = Vector3.one * (1 + 0.14f * Mathf.Sin(t * Mathf.PI)));
            Banner((r.pair != null ? r.pair.name : b.HeroTag(i)) + "!", r.pair != null ? Gold : Elem.Bright(i));
            if (r.pair != null) foreach (int k in r.pair.heroes) { heroes[k].Pulse(); vfx.Shock(vfx.At(heroes[k].face), Gold, 420); }
            vfx.After(HeroActor.EnterTime * 2, () => Say(r.pair != null ? r.pair.desc : act)); // сначала сам герой, потом слова
            PlayTurn(HeroTurn(r, i));
        }

        /// <summary>Сначала герой выходит на сцену, потом бьёт. В парном приёме рядом встаёт напарник.</summary>
        IEnumerator HeroTurn(ActionResult r, int hero)
        {
            busy = true; Buttons();
            if (r.pair != null) foreach (int k in r.pair.heroes) if (k != hero) actors[1].Enter(FigureOf(k), Elem.Bright(k));
            yield return new WaitForSeconds(actors[0].Enter(FigureOf(hero), Elem.Bright(hero)));
            yield return PlayResult(r, actors[0].Face, false, hero, true);
        }

        string FigureOf(int hero) => b.Guest(hero)?.art ?? Db.D.Heroes[hero].art;

        void UseRelic()
        {
            if (busy) return;
            Clean(); var r = b.UseRelic(); if (r == null) { sfx.Play("click"); RelicInfo(); return; }
            Deselect(); sfx.Play("relic");
            vfx.Flash(null, new Color(1, 0.9f, 0.6f, 0.55f), 0.5f); vfx.Shock(vfx.At(boardFrame), Gold, 1300); vfx.Shake(boardFrame, 16, 0.45f);
            PlayTurn(PlayResult(r, relicIcon, false, 4));
        }

        /* ---------- Порядок анимаций ---------- */
        Vector2 CellPos(int x, int y) => vfx.At(board.CellAt(x, y));

        /// <param name="told">О действии уже сказано плашкой: итог хода её не перебивает.</param>
        IEnumerator PlayResult(ActionResult r, Component from, bool swap, int elem = 4, bool told = false)
        {
            busy = true; movesText.text = Mathf.Max(0, b.moves).ToString(); Buttons();
            // Удары умений и Реликвии летят от героя.
            for (int k = 0; k < r.hits.Count && from != null; k++) Shoot(vfx.At(from), elem, r.hits[k], b.L.weak == elem, k * 0.11f, 62);
            if (r.hits.Count > 0) yield return new WaitForSeconds(0.2f);

            for (int i = 0; i < r.steps.Count; i++)
            {
                var st = r.steps[i];
                bool act = st.pop.Count > 0 || st.cracked.Count > 0 || st.dropped.Count > 0 || st.burned.Count > 0;
                // Стрелы Джефа долетают до клеток раньше, чем руны лопаются.
                if (st.fx.Any(f => f.sp == Sp.Jeff)) yield return new WaitForSeconds(Volley(st));
                if (st.combo != null) yield return new WaitForSeconds(Merge(st.combo));
                if (st.leap != null) yield return Leap(st);
                if (act) yield return new WaitForSeconds(Explode(st));
                float d = board.Show(st.snap, i == 0 && swap || st.leap != null ? BoardView.Move.Swap : BoardView.Move.Fall);
                if (st.convert) { sfx.Play("made"); d = Mathf.Max(d, 0.35f); }
                yield return new WaitForSeconds(d);
                if (act && d > 0) sfx.Play("land");
                if (st.dropped.Count > 0) BouldersOut(st);
                if (act) yield return new WaitForSeconds(0.05f);
            }
            // Снаряды ждём, только когда от них зависит, что показать дальше: ответ врага, щит, конец боя. Иначе игрок уже может ходить.
            bool decides = b.status != "play" || b.strike != null || b.Shielded || b.heal > 0 || b.broken > broken;
            for (float w = 0; decides && flying > 0 && w < 1.5f; w += Time.deltaTime) yield return null;

            // Реликвия выжигает Тень сразу, без осколков; а разросшаяся Тень щит чинит.
            if (b.Shielded && shownLeft != GoalCount()) { bool less = GoalCount() < shownLeft; shownLeft = GoalCount(); if (less) ShieldHit(Elem.Shade); else Hud(); }

            if (b.broken > broken)
            {
                // Спецруна задела отмеченную линию: удара не будет, босс оглушён.
                broken = b.broken; board.Mark(null); sfx.Play("hitbig"); vfx.Shake(boardFrame, 14); vfx.Shock(vfx.At(foeFace), Gold, 420);
                Banner(Loc.T("ui.big.broken"), Gold, 1); Hud(); yield return new WaitForSeconds(0.35f);
            }
            if (b.propped > propped)
            {
                // Спецруна подпёрла свод: обвала не будет.
                propped = b.propped; board.Mark(null); sfx.Play("rockhit"); vfx.Shake(boardFrame, 8); Banner(Loc.T("ui.cave.held"), Gold, 1);
            }
            if (b.heal > 0) { vfx.Number(vfx.At(foeFace), "+" + Mathf.RoundToInt((float)b.heal), new Color(0.5f, 1, 0.5f), 60); sfx.Play("bubble"); shownHp += b.heal; Hud(); yield return new WaitForSeconds(0.25f); }
            if (b.bite > 0) yield return PartyHurt(b.bite, new Color(0.8f, 0.55f, 1), "magic"); // Тень кусает отряд
            if (b.burn > 0) yield return PartyHurt(b.burn, new Color(1, 0.6f, 0.25f), "rockhit"); // жара и обвалы
            if (b.strike != null) yield return FoeStrike(b.strike);

            if (b.shuffles > shuffles) { Say(Loc.T("msg.shuffle")); yield return Reshuffle(); }
            yield return new WaitForSeconds(board.Show(b.TakeSnapshot(), BoardView.Move.Fall));
            if (shownParty < b.party) PartyHealed(b.party - shownParty);
            shownParty = b.party; if (flying == 0) shownHp = b.foeHp;
            if (r.msgs.Count > 0 && !told) Say(string.Join(" ", r.msgs.Skip(Mathf.Max(0, r.msgs.Count - 2))));
            busy = false; Touch(); ShowMark(); Hud();
            if (b.status != "play") { busy = true; yield return Finish(); yield break; }
            if (!b.fresh) { meta.Track(run, b, Seconds); SaveMeta(); }
            if (b.newcomer is int friend) { b.newcomer = null; Meet(friend); yield break; }
            if (WoundNews()) { PlayNext(); yield break; }
            if (b.tele != null && !meta.seen.Contains(BigSeen)) { BigInfo(); yield break; }
            if (HeroHint()) { ShowLesson(); PlayNext(); yield break; }
            // Реплики на переломах боя.
            if (!half && b.L.goal == null && b.foeHp <= b.foeMax / 2) { half = true; stage.Enrage(); vfx.Shock(vfx.At(foeFace), new Color(1, 0.35f, 0.2f), 620); FoeBark("half"); Later(1.4f, () => HeroBark("half")); }
            else if (!low && b.party < b.maxP * 0.3f) { low = true; HeroBark("low"); }
            else if (r.steps.Any(st => st.cascade >= 4)) HeroBark("combo");
            ShowLesson(); PlayNext();
        }

        /// <summary>Лечение видно на самих героях, а не только на полоске.</summary>
        void PartyHealed(int points)
        {
            vfx.Number(vfx.At(partyBar.root) + Vector2.up * 40, "+" + points, new Color(0.55f, 1, 0.6f), 72);
            if (!b.L.heroes) return;
            for (int i = 0; i < heroes.Count; i++) if (HeroRow.Shows(b, i)) { var at = heroes[i].face; vfx.After(0.05f * i, () => vfx.Heal(vfx.At(at), 150)); }
        }

        /// <summary>Отряд теряет здоровье не от врага, а от самой доски.</summary>
        IEnumerator PartyHurt(int dmg, Color color, string sound)
        {
            vfx.Number(vfx.At(partyBar.root), "−" + dmg, color, 60); vfx.Shake(heroRow.Root, 6); sfx.Play(sound);
            shownParty = Mathf.Max(0, shownParty - dmg); Hud(); yield return new WaitForSeconds(0.25f);
        }

        /// <summary>
        /// Подсказка героя: один готовый и не раненый герой мигает и говорит, чем помочь.
        /// Не чаще раза в 3 хода и только одна за раз. true — подсказка показана.
        /// </summary>
        const int HintGap = 3; const float HurtShare = 0.6f;

        bool HeroHint()
        {
            if (!b.L.heroes || b.status != "play" || b.turns - hintTurn < HintGap || heroes.Any(h => h.hint)) return false;
            bool Ok(int i) => heroes[i].ready && !b.Wounded(i);
            bool soon = b.L.dmg > 0 && (b.timer <= 1 || b.tele != null);
            int who =
                Ok(Hero.Jessica) && b.party < b.maxP * HurtShare ? Hero.Jessica :
                Ok(Hero.Nick) && soon ? Hero.Nick :
                Ok(Hero.Charles) && b.Guest(Hero.Charles) == null && soon && !Ok(Hero.Nick) ? Hero.Charles :
                Ok(Hero.Sem) && b.tele != null && !SpecialHitsLine() ? Hero.Sem :
                Ok(Hero.Jeff) && Blocked(Hero.Jeff) ? Hero.Jeff :
                Ok(Hero.Charles) && b.Guest(Hero.Charles) != null && Blocked(Hero.Charles) ? Hero.Charles : -1;
            if (who < 0) return false;
            hintTurn = b.turns; heroes[who].hint = true; ClearNotes(); // заметка ушла бы под пузырь
            Bark(who, b.Guest(who) != null ? b.HeroAct(who) : Loc.T("ui.herohint." + who));
            return true;
        }

        /// <summary>Есть ли на доске спецруна, которая заденет отмеченную боссом линию.</summary>
        bool SpecialHitsLine()
        {
            for (int y = 0; y < b.H; y++)
                for (int x = 0; x < b.W; x++)
                {
                    var t = b.board[y, x]; if (t?.sp == null) continue;
                    foreach (var p in b.tele)
                        if (Hits(t.sp, x, y, p)) return true;
                }
            return false;
        }

        static bool Hits(string sp, int x, int y, Cell p) =>
            sp == Sp.Star || sp == Sp.Falcon || (sp == Sp.Row && p.y == y) || (sp == Sp.Col && p.x == x)
            || (sp == Sp.Bomb && Mathf.Abs(p.x - x) <= 1 && Mathf.Abs(p.y - y) <= 1);

        /// <summary>На доске есть помеха, которую снимает именно этот герой: Джеф, Старый Пёс или Такса.</summary>
        bool Blocked(int hero)
        {
            string act = b.Guest(hero)?.act; if (act == null && b.L.goal == Goal.Rocks || act == "dig" && b.cave != null) return true;
            for (int y = 0; y < b.H; y++)
                for (int x = 0; x < b.W; x++)
                {
                    var t = b.board[y, x];
                    bool held = b.web[y, x] > 0 || (t != null && (t.ice > 0 || t.root > 0));
                    if (act == null ? held : act == "reveal" ? b.veil[y, x] : act == "dig" && t?.bone > 0) return true;
                }
            return false;
        }

        /// <summary>Герой выбыл от ран или вернулся. true — об этом уже сказано, другие реплики лишние.</summary>
        bool WoundNews()
        {
            if (b.L.heroes == false) return false;
            int n = b.WoundedN(), was = wounds; wounds = n;
            if (n < was) sfx.Play("ready");
            if (n <= was) return false;
            int i = b.WoundOrder[n - 1]; WoundBark(i); Say(Loc.T("ui.wound.say", b.NameOf(i), b.WoundHeal(i)));
            if (!meta.seen.Contains("wound")) { meta.seen.Add("wound"); SaveMeta(); Toast(Loc.T("ui.wound.rule")); }
            return true;
        }

        /// <summary>Взрыв одного шага каскада. Возвращает паузу до падения рун.</summary>
        float Explode(Step st)
        {
            float wait = 0.2f;
            if (st.pop.Count > 0) PopSound(st);
            SpecialSound(st);
            if (st.combo != null)
            {
                // Чужие спецруны срабатывают, когда до них дошла волна, а не разом с главным взрывом.
                Unleash(st); wait = 0.36f;
                foreach (var f in st.fx) vfx.After(ComboDelay(st.combo, f.x, f.y), () => FxOf(f));
            }
            else foreach (var f in st.fx) wait = Mathf.Max(wait, FxOf(f));

            foreach (var kind in st.cracked.Select(c => c.kind).Distinct())
            {
                bool gone = st.cracked.Any(c => c.kind == kind && c.left == 0);
                sfx.Play(kind == Kind.Veil ? "bubble" : kind == Kind.Ghost ? "magic" : kind == "ice" ? (gone ? "ice" : "icehit") : kind == "web" || kind == "root" ? kind : kind == "heart" && gone ? "heart" : kind == Kind.Pot ? (gone ? "cauldronbreak" : "cauldron") : gone ? "rockbreak" : "rockhit");
            }
            foreach (var c in st.cracked)
            {
                vfx.Burst(CellPos(c.x, c.y), c.kind == "ice" || c.kind == Kind.Veil || c.kind == Kind.Ghost ? Elem.Frost : c.kind == "web" ? 4 : c.kind == "root" ? 0 : 1, c.left == 0 ? 12 : 6);
                board.Bump(c.x, c.y);
            }

            int orbs = 0; var by = new int[5]; var from = Vector2.zero; var heart = PopCenter(st); int sparks = st.pop.Count > 14 ? 4 : 8;
            float last = 0; var waves = Waves(st); if (waves.Count > 0) wait = Mathf.Max(wait, SurgeSeen);
            foreach (var run in st.runs) if (run.Line) Crest(run);
            foreach (int id in st.pop)
            {
                if (!board.TryFind(id, out int x, out int y, out int c)) continue;
                var at = CellPos(x, y); bool surge = waves.TryGetValue(new Cell(x, y), out float fuse);
                if (surge) vfx.Surge(at, c, board.CellSize * 1.3f, SurgeLife, fuse); 
                else if (st.combo != null) { fuse = ComboDelay(st.combo, x, y); ComboHit(st.combo, x, y, fuse); }
                else fuse = Mathf.Min(PopWave, Vector2.Distance(at, heart) / board.CellSize * 0.022f);
                board.Pop(id, fuse); last = Mathf.Max(last, fuse);
                if (!surge) vfx.After(fuse, () => { vfx.Puff(at, Elem.Bright(c), board.CellSize * 1.9f); vfx.Burst(at, c, sparks, 1.15f); });
                if (c < 0) continue;
                by[c]++; from += at;
                if (b.L.heroes != false && orbs++ < 9)
                {
                    var h = heroes[c];
                    // Пока нет героя Звезды, её руны заряжают Реликвию.
                    if (c == Rune.Star && !b.InParty(c) && b.L.relic) { vfx.Shot(at, vfx.At(relicIcon), Elem.Bright(c), 30, 0.42f, null, 0.05f + fuse + orbs * 0.02f, false); continue; }
                    if (!HeroRow.Shows(b, c)) continue;
                    vfx.Shot(at, vfx.At(h.face), Elem.Bright(c), 30, 0.42f, () => h.Pulse(), 0.05f + fuse + orbs * 0.02f, false);
                }
            }
            int n = by.Sum();
            if (st.dmg > 0 && b.L.goal == null && n > 0)
            {
                int main = System.Array.IndexOf(by, by.Max());
                Shoot(from / n, main, st.dmg, st.wk > 0, 0.06f, Mathf.Clamp(44 + (float)st.dmg * 0.7f, 48, 110));
            }
            else if (st.dmg > 0 && b.L.goal == null) Shoot(vfx.At(boardFrame), 4, st.dmg, false, 0, 60);

            if (b.Shielded && st.dropped.Count == 0 && GoalPieces(st) == 0 && n > 0) vfx.Shot(from / n, vfx.At(foeFace), Elem.Bright(System.Array.IndexOf(by, by.Max())), 36, ShotTime, ShieldHold, 0.06f);
            for (int k = 0; k < st.elemFx.Count; k++) vfx.Number(vfx.At(boardFrame) + new Vector2(0, -60 * k), st.elemFx[k].t, Elem.Bright(st.elemFx[k].c), 46, 1.1f);
            if (st.cascade >= 2) { CascadeBanner(st.cascade); vfx.Punch(boardFrame, Mathf.Min(0.035f, 0.012f * st.cascade)); }
            if (st.fx.Any(Blast)) { vfx.HitStop(0.06f); vfx.Punch(boardFrame, 0.03f); }
            if (st.pop.Count >= 9 || st.fx.Any(Blast)) vfx.Shake(boardFrame, Mathf.Min(20, 7 + st.pop.Count * 0.5f), 0.3f);
            return wait + last;
        }

        const float PopWave = 0.1f; // на столько последняя руна отстаёт от первой

        const float SurgeStep = 0.13f, SurgeLife = 0.6f, SurgeSeen = 0.3f; // шаг волны от руны к руне, сколько она видна и сколько ждут падения

        /// <summary>Волна по собранным фигурам: через сколько секунд она дойдёт до каждой клетки. Ряд бежит слева направо, столбец — снизу вверх.</summary>
        static Dictionary<Cell, float> Waves(Step st)
        {
            var at = new Dictionary<Cell, float>();
            foreach (var run in st.runs)
                for (int i = 0; i < run.cells.Count; i++)
                {
                    float t = SurgeStep * (run.shape == Battle.Shape.Vertical ? run.cells.Count - 1 - i : i);
                    if (!at.TryGetValue(run.cells[i], out float was) || t < was) at[run.cells[i]] = t;
                }
            return at;
        }

        void Crest(Battle.RunLine run)
        {
            var from = run.cells[0]; var to = run.cells[run.cells.Count - 1]; if (run.shape == Battle.Shape.Vertical) (from, to) = (to, from);
            vfx.Crest(CellPos(from.x, from.y), CellPos(to.x, to.y), run.c, board.CellSize, SurgeStep * run.cells.Count);
        }

        /// <summary>Середина взрыва: отсюда расходится волна.</summary>
        Vector2 PopCenter(Step st)
        {
            var sum = Vector2.zero; int n = 0;
            foreach (int id in st.pop) if (board.TryFind(id, out int x, out int y, out _)) { sum += CellPos(x, y); n++; }
            return n > 0 ? sum / n : sum;
        }

        /// <summary>Сколько цели осталось: камни, лёд, Тень, призраки, руны. На обычном уровне не показывается.</summary>
        int GoalCount() => b.Shielded ? (int)b.GoalLeft() : 0;

        /// <summary>Камни вывалились за край поля: грохот, пыль, и каждый бьёт в щит врага.</summary>
        void BouldersOut(Step st)
        {
            var at = st.dropped.Select(c => CellPos(c.x, b.H - 1) + Vector2.down * board.CellSize).ToList();
            foreach (var p in at) { vfx.Burst(p, Rune.Stone, 14, 1.3f); vfx.Puff(p, new Color(0.75f, 0.66f, 0.52f), board.CellSize * 2.2f, 0.45f); }
            sfx.Play("rockbreak"); vfx.Shake(boardFrame, 12); Haptics.Heavy();
            HitShield(at, Rune.Stone);
        }

        /// <summary>Сожжённая Тень и расколотый лёд летят в щит врага. Возвращает, сколько их. Камни бьют позже, когда упадут: BouldersOut.</summary>
        int GoalPieces(Step st)
        {
            List<Cell> Cracked(string kind) => st.cracked.Where(c => c.kind == kind && c.left == 0).Select(c => new Cell(c.x, c.y)).ToList();
            List<Cell> cells; int elem;
            switch (b.L.goal)
            {
                case Goal.Rocks: return 0;
                case Goal.Shadow: cells = st.burned; elem = Elem.Shade; break;
                case Goal.Ice: cells = Cracked(Kind.Ice); elem = Elem.Frost; break;
                case Goal.Ghosts: cells = Cracked(Kind.Ghost); elem = Elem.Frost; break;
                default: cells = Popped(st, b.L.collect); elem = b.L.collect; break;
            }
            HitShield(cells.Select(c => CellPos(c.x, c.y)).ToList(), elem);
            return cells.Count;
        }

        /// <summary>Осколки цели по одному летят в щит врага.</summary>
        void HitShield(List<Vector2> from, int elem)
        {
            var owner = b;
            for (int k = 0; k < from.Count; k++)
            {
                flying++;
                vfx.Shot(from[k], vfx.At(stage.Shield.Target), Elem.Bright(elem), 76, 0.5f, () =>
                {
                    if (owner != b) return;
                    flying--; shownLeft = Mathf.Max(GoalCount(), shownLeft - 1); ShieldHit(elem);
                }, k * 0.1f);
            }
        }

        /// <summary>Где лопнули руны этого цвета.</summary>
        List<Cell> Popped(Step st, int color)
        {
            var cells = new List<Cell>();
            foreach (int id in st.pop) if (board.TryFind(id, out int x, out int y, out int c) && c == color) cells.Add(new Cell(x, y));
            return cells;
        }

        /// <summary>Цель тает: щит трескается, враг это чувствует.</summary>
        void ShieldHit(int elem)
        {
            var at = vfx.At(stage.Shield.Target); stage.Shield.Flash(); stage.Hurt(); Hud();
            sfx.Play("hitbig"); vfx.Strike(at, elem, false); vfx.Shake(foeBody, 12, 0.24f);
        }

        /// <summary>Обычный удар щит не пробивает: только рябь.</summary>
        void ShieldHold()
        {
            if (b == null || !stage.Shield.Up) return;
            stage.Shield.Flash(); vfx.Shock(vfx.At(foeFace), Elem.Bright(Elem.Frost), 210);
        }

        void ShieldBreak()
        {
            var at = vfx.At(stage.Shield.Target); stage.Shield.Break(); stage.Hurt(); shownLeft = 0; Hud();
            sfx.Play("rockbreak"); vfx.Shock(vfx.At(foeFace), Elem.Bright(Elem.Frost), 480); vfx.Burst(at, Elem.Frost, 24, 1.8f); vfx.Burst(at, Rune.Stone, 14, 1.5f); vfx.Shake(foeBody, 20);
            Banner(Loc.T("ui.shield.broken"), Gold);
        }

        /// <summary>Залп по клеткам: стрелы Джефа или камни Таксы по одному вылетают из карточки героя. Возвращает время до последнего попадания.</summary>
        float Volley(Step st)
        {
            bool dig = st.fx.Any(f => f.sp == Sp.Jeff && f.c == Rune.Stone); int color = dig ? Rune.Stone : Rune.Leaf;
            var from = vfx.At(actors[0].Up ? actors[0].Face : heroes[dig ? Hero.Charles : Hero.Jeff].face); float u = board.CellSize, end = 0; int k = 0;
            foreach (var f in st.fx.Where(f => f.sp == Sp.Jeff))
            {
                var at = CellPos(f.x, f.y); float delay = k++ * 0.09f, dur = 0.3f;
                void Hit() { vfx.Shock(at, Elem.Bright(color), u * 1.5f); board.Bump(f.x, f.y); sfx.Play(dig ? "rockhit" : "arrowhit"); }
                if (dig) vfx.Shot(from, at, Elem.Bright(color), u * 0.6f, dur, Hit, delay); else vfx.Arrow(from, at, Elem.Bright(color), u * 1.3f, dur, Hit, delay);
                if (!dig) vfx.After(delay, () => sfx.Play("arrowfly"));
                end = delay + dur;
            }
            return end + 0.05f;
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
                case "bomb": vfx.Blast(at, u * 3.6f, col); return 0.3f;
                case "jeff": return 0.12f; // стрела уже попала, см. Volley
                case "star": vfx.Flash(null, new Color(1, 0.97f, 0.8f, 0.5f), 0.4f); vfx.Shock(at, Elem.Bright(4), u * 7); vfx.Burst(at, 4, 26, 2.2f); return 0.32f;
                case "falcon":
                {
                    vfx.Shock(at, col, u * 3);
                    if (f.tx == null) return 0.24f;
                    var to = CellPos(f.tx.Value, f.ty ?? f.y);
                    vfx.Shot(at, to, Color.white, 70, 0.3f, () => { vfx.Blast(to, u * 2.2f, col); });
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

        const float BossBlow = 0.7f; // сколько настоящих секунд тянется последний удар

        void HitFoe(int elem, double dmg, bool weak)
        {
            if (b.Shielded) { ShieldHold(); return; }
            var at = vfx.At(foeFace);
            shownHp = System.Math.Max(0, shownHp - dmg); Hud();
            sfx.Play(dmg >= 40 ? "hitbig" : "hit");
            if (dmg >= 40) { sfx.Play("boom", 1.15f); vfx.HitStop(0.07f); Haptics.Heavy(); }
            vfx.Strike(at, elem, dmg >= 40);
            vfx.Number(at + new Vector2(Random.Range(-30f, 30f), -40), "−" + Mathf.Max(1, Mathf.RoundToInt((float)dmg)) + (weak ? "!" : ""), weak ? new Color(1, 0.8f, 0.25f) : Color.white, dmg >= 40 ? 84 : weak ? 72 : 58);
            vfx.Shake(foeBody, dmg >= 40 ? 20 : 11, 0.26f);
            if (shownHp < 0.5 && b.status == "win") { stage.Stagger(); if (b.L.boss) { vfx.SlowMotion(BossBlow); Haptics.Heavy(); } } else stage.Hurt();
            if (flying == 0 && !busy) shownHp = b.foeHp; // дробные удары сошлись с правилами
        }

        /// <summary>Враг подаёт свой голос: кабан хрюкает, ворон каркает, голем скрежещет.</summary>
        void FoeVoice() { if (Db.D.Raw["foeVoice"]?[b.L.art] is JToken voice) sfx.Play((string)voice); }

        IEnumerator FoeStrike(Strike s)
        {
            if (b.booms.Count > 0)
            {
                sfx.Play("mine");
                foreach (var c in b.booms) { var p = CellPos(c.x, c.y); vfx.Blast(p, board.CellSize * 3.6f, new Color(1, 0.6f, 0.2f)); }
                vfx.Shake(boardFrame, 18); yield return new WaitForSeconds(0.28f);
            }
            var target = vfx.At(b.L.heroes ? heroRow.Root : partyRow);
            if (!s.mine)
            {
                stage.Strike(); FoeVoice();
                yield return new WaitForSeconds(FoeStage.StrikeHit);
            }
            if (s.big && b.L.big != null)
            {
                foreach (var c in board.Marked()) { vfx.Shock(CellPos(c.x, c.y), new Color(1, 0.4f, 0.15f), board.CellSize * 1.8f); vfx.Burst(CellPos(c.x, c.y), b.L.big.kind == "ice" ? Elem.Frost : b.L.big.kind == "web" ? 4 : 1, 6); }
                board.Rip(); sfx.Play("rip"); sfx.Play("boom"); Haptics.Heavy(); vfx.HitStop(0.08f); vfx.Shake(boardFrame, 24, 0.4f);
            }
            sfx.Play(s.blocked ? "block" : "claw"); Haptics.Medium();
            if (!s.mine && Random.value < 0.35f) FoeBark("hit"); else if (!s.blocked && s.dmg >= 12 && Random.value < 0.3f) Later(0.4f, () => HeroBark("hurt"));
            if (s.blocked)
            {
                guard.Block(); vfx.Shock(target, Elem.Bright(3), 760); vfx.Number(target, Loc.T("ui.block"), Elem.Bright(3), 64);
            }
            else if (s.dmg > 0)
            {
                vfx.Claws(target, 420); vfx.Flash(Ui.Vignette, new Color(0.85f, 0.08f, 0.04f, 0.85f), 0.55f);
                vfx.Number(target, "−" + Mathf.RoundToInt((float)s.dmg), new Color(1, 0.4f, 0.3f), 76);
                vfx.Shake(boardFrame, 15); vfx.Shake(heroRow.Root, 13);
                shownParty = Mathf.Min(shownParty, b.party); Hud();
            }
            yield return new WaitForSeconds(0.3f);
            if (s.counter > 0)
            {
                yield return new WaitForSeconds(actors[0].Enter(FigureOf(Hero.Nick), Elem.Bright(Hero.Nick)));
                Shoot(vfx.At(actors[0].Face), Hero.Nick, s.counter, b.L.weak == Hero.Nick, 0, 70);
                yield return new WaitForSeconds(ShotTime + 0.1f);
            }
        }

        /* ---------- Итог ---------- */
        IEnumerator Finish()
        {
            bool win = b.status == "win"; Hud();
            if (win)
            {
                if (stage.Shield.Up) { ShieldBreak(); yield return new WaitForSeconds(0.6f); }
                yield return Finale(); FoeBark("die");
                yield return FoeFalls();
                vfx.Confetti(); sfx.Play("confetti"); HeroBark("win");
                if (b.L.boss) yield return TrophyRises(); else yield return new WaitForSeconds(0.7f);
            }
            else yield return new WaitForSeconds(0.4f);
            ShowResult(win);
        }

        /* ---------- Каждый кадр ---------- */
        void Update()
        {
            FitSafeArea(); TickScreens(); music.Play(Theme());
            if (busy || toasting) Pace.Move(0.5f);
            if (b == null || screen != "") return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f), now = Time.time;
            stage.Tick(b, dt, now); foe.Tick(b, dt); partyBar.Tick(dt); boostRow.RelicBar.Tick(dt);
            foreach (var a in actors) a.Tick(dt);
            guard.Tick(dt, now); TickPaw(dt);
            heroRow.Tick(dt, now);
            boostRow.Tick(b, now);
            if (!busy && !Overlay && (glint -= dt) <= 0) { glint = Random.Range(0.5f, 1.3f); var at = new Cell(Random.Range(0, b.W), Random.Range(0, b.H)); if (b.Inside(at.x, at.y)) vfx.Glint(CellPos(at.x, at.y) + Random.insideUnitCircle * board.CellSize * 0.25f, board.CellSize * 0.42f); }
            if (!busy && !Overlay && b.status == "play" && !hinted && selected == null && !Aiming && (idle += dt) > HintAfter)
            {
                hinted = true;
                if (Bot.BestMove(b) is (Cell, Cell) m) board.Hint(m.Item1, m.Item2);
            }
        }
    }
}
