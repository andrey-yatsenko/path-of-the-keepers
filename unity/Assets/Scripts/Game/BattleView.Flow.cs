using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;
using static Keepers.Game.Palette;
using static Keepers.Game.Widgets;

namespace Keepers.Game
{
    /// <summary>
    /// Всё, что между боями: выбор уровня, итог, Поход, жизни, магазин, навыки, достижения, настройки.
    /// Числа и правила — в Keepers.Core.Meta, здесь только окна и переходы.
    /// </summary>
    public sealed partial class BattleView
    {
        const string MetaKey = "keepers.meta", BackupKey = "keepers.meta.backup";
        Meta meta; Action waitLife; float t0;
        Economy Eco => Db.D.Economy;
        int Seconds => Mathf.RoundToInt(Time.realtimeSinceStartup - t0);

        /* ---------- Запуск и сохранение ---------- */
        // Что передаём новому экрану при смене языка.
        static (Battle b, float t0, string screen, string mapAt)? handover;
        public void Handover() => handover = (b != null && b.status == "play" ? b : null, t0, screen, mapAt);

        void SaveMeta() { PlayerPrefs.SetString(MetaKey, meta.Save()); PlayerPrefs.Save(); MetaHud(); }

        /// <summary>Копия прогресса перед тем, как его сотрёт «Новая игра» или заменит испорченная запись.</summary>
        static void Backup(string json) { PlayerPrefs.SetString(BackupKey, json); PlayerPrefs.Save(); }

        static Meta LoadMeta()
        {
            var json = PlayerPrefs.GetString(MetaKey, ""); var m = Meta.Load(json);
            if (Meta.Broken(json)) Backup(json);
            // Прогресс первых сборок, где была только текущая глава и уровень: пройденное не теряем.
            if (json == "" && PlayerPrefs.HasKey("keepers.level"))
            {
                string t = PlayerPrefs.GetString("keepers.track", "chapter1"); int l = PlayerPrefs.GetInt("keepers.level", 0);
                foreach (var c in Db.D.Chapters)
                {
                    int n = c.id == t ? Mathf.Min(l, Meta.Count(c.id)) : Meta.Count(c.id);
                    if (n > 0) { m.passed[c.id] = n; m.stars[c.id] = Enumerable.Repeat(3, n).ToList(); m.stats["ch" + Meta.Number(c.id) + "won"] = n; if (n == Meta.Count(c.id)) m.stats["ch" + Meta.Number(c.id) + "boss"] = 1; m.stats["levels"] = m.Stat("levels") + n; }
                    if (c.id == t) break;
                }
            }
            return m;
        }

        void Start()
        {
            sfx = GetComponent<Sfx>(); music = FindAnyObjectByType<Music>(); meta = LoadMeta();
            BuildUi();
            var h = handover; handover = null;
            if (h?.b is Battle old)
            {
                run = old.run; b = old; t0 = h.Value.t0;
                b.RefreshTexts();
                ShowLevel(BoardView.Move.Instant);
            }
            mapAt = h?.mapAt;
            if (h == null || h.Value.screen == "title") TitleScreen();
            else if (h.Value.screen == "map" || b == null) MapScreen();
            Rewards(); SaveMeta();
#if KEEPERS_SPEEDTEST
            if (h == null) MeasureSpeed();
#endif
        }

        void Rewards()
        {
            foreach (var a in meta.CheckAch()) { Toast($"{Loc.T("ui.ach.got")} <b>{a.name}</b>\n{a.reward.text} · +{a.gems} {Loc.T("ui.gold")}"); sfx.Play("coin"); }
        }

        /* ---------- Начало боя ---------- */
        /// <summary>Выход из начатого боя стоит жизнь, чтобы неудачную доску не сбрасывали бесплатно.</summary>
        void Abandon()
        {
            if (b == null || b.status != "play" || b.fresh) return;
            meta.Log("quit", run, b, Seconds); StopTurn(); busy = false; b = null; LoseLife("ui.life.quit");
        }

        void LoseLife(string why) { meta.LoseLife(); Toast(Loc.T(why) + " " + Loc.T("ui.life.left", meta.lives, Db.R.livesMax)); SaveMeta(); }

        void WithLife(Action go)
        {
            meta.Refill();
            if (meta.lives > 0) go(); else { if (screen == "") MapScreen(); NoLives(go); }
        }

        void StartLevel(string t, int i)
        {
            if (meta.test) meta.lives = Mathf.Max(1, meta.lives);
            if (Db.D.Track(t)[i].boss == true && !meta.BossOpen(t))
            {
                Window(Db.D.Track(t)[i].name, Loc.T("ui.gate", Meta.Info(t).bossStars, Meta.Count(t) - 1, meta.Stars(t, true)), null, Loc.T("ui.ok"), CloseModal, tapOut: true); return;
            }
            Abandon();
            WithLife(() => PlayScene(t, meta.TakeIntro(t, i), () => Begin(meta.StartLevel(t, i))));
        }

        void StartRun() { Abandon(); WithLife(() => Begin(meta.StartRun())); }

        void Begin(Run r)
        {
            waitLife = null; run = r; b = meta.NewBattle(r, Rng.FromTime()); t0 = Time.realtimeSinceStartup; SaveMeta();
            ClearScreen(); CloseModal(); ClearNotes(); ShowLevel(BoardView.Move.Fall);
            if (b.L.boss == true) FoeVoice();
            // Карточка новой механики — один раз на уровень, иначе короткая плашка.
            var t = b.L.teach; var key = Meta.FightKey(r);
            // Окно «В бой!» только когда уровень приносит что-то новое; в «тихих» уровнях сразу бой с плашкой.
            if (t != null && !Quiet(t) && r.track != null && !meta.seen.Contains(key))
            {
                meta.seen.Add(key); SaveMeta();
                Window((string)t["title"], (string)t["text"], (bool?)t["heroes"] == true ? HeroLegend() : null, Loc.T("ui.fight"), () => { CloseModal(); FoeBark("start"); }, pic: TeachPic(t));
            }
            else { Banner(b.L.name, b.L.boss == true ? new Color(1, 0.45f, 0.3f) : Gold); Later(1.1f, () => FoeBark("start")); }
            if (r.track == null && r.boons.Count > 0) Say(Loc.T("ui.run.boons", string.Join(", ", r.boons.Select(BoonName))));
        }

        static bool Quiet(JObject t) => t != null && (bool?)t["quiet"] == true;

        static string BoonName(string id) => Db.D.Boons.Find(x => x.id == id)?.name ?? id;

        List<Item> HeroLegend() => Enumerable.Range(0, Hero.Count).Where(b.InParty).Select(i => (h: Db.D.Heroes[i], i)).Select(x => HeroLine(x.h, x.i)).ToList();

        Item HeroLine(HeroDef h, int i) => new Item { icon = "Portraits/" + h.art, title = h.name, desc = $"<color=#{Elem.Hex(i)}><b>{Elem.Name(i)}</b></color> · {b.HeroAct(i)}" };

        /// <summary>Картинка к карточке: сама спецруна или предмет, о котором речь.</summary>
        Action<RectTransform> TeachPic(JObject t)
        {
            var L = b.L; var obj = (t["obj"] as JObject)?.Properties().FirstOrDefault()?.Name; var sp = (string)t["sp"];
            bool ice = (bool?)t["ice"] == true || L.goal == Goal.Ice, web = (bool?)t["web"] == true;
            if ((bool?)t["heroes"] == true) return null; // у окна героев свой список с портретами
            if ((string)t["pic"] is string pic) return r => { Image im; if (pic.StartsWith("Portraits/")) { im = Portrait(r, out var h); Square(h, 0.5f, 0.5f, 165); } else { im = Ui.Img("Pic", r, Color.white); im.preserveAspect = true; Square(im.rectTransform, 0.5f, 0.5f, 165); } Art.Set(im, pic, Ui.Circle, Gold); };
            // Босс — его портрет; слабость — руна с ×2; первое окно — три руны в ряд; Реликвия — её камень.
            if (L.boss) return r => { var f = Portrait(r, out var h); Square(h, 0.5f, 0.5f, 165); Art.Set(f, "Portraits/" + L.art, Ui.Circle, Gold); };
            if (sp == null && obj == null && !ice && !web && L.goal == null)
            {
                if (L.armor > 0) return r => { var im = Ui.Img("Armor", r, Gold); Art.Set(im, "Icons/shield", Ui.Circle, Gold); im.preserveAspect = true; Square(im.rectTransform, 0.5f, 0.5f, 150); };
                if (L.weak is int w && run.level > 0) return r => { PicGem(r, w, 0.42f); PicMark(r, "×2"); };
                if ((bool?)t["relic"] == true) return r => { var im = Ui.Kit("Relic", r, "relic_stone"); im.preserveAspect = true; Square(im.rectTransform, 0.5f, 0.5f, 165); };
                if (run.level == 0) return r => { for (int k = 0; k < 3; k++) PicGem(r, 3, 0.3f + 0.2f * k, 130); };
                return null;
            }
            string art = sp != null ? "Specials/" + sp : obj != null ? "Obj/" + obj : ice ? "Obj/ice2" : web ? "Obj/web" : L.goal == Goal.Shadow ? "Obj/shadow" : null;
            if (art == null) return null;
            bool alone = obj == "rock" || obj == "pot" || obj == "heart" || obj == "bone" || sp == "star"; int gem = obj == "mine" ? 2 : ice ? 3 : web ? 1 : 0;
            return r =>
            {
                bool ring = sp == "falcon"; if (!alone) PicGem(r, gem, 0.5f, ring ? 118 : 160);
                var im = Ui.Img("Obj", r, Color.white); Art.Set(im, art, Ui.Circle, Gold); im.preserveAspect = true; if (ice) im.color = new Color(1, 1, 1, 0.72f); Square(im.rectTransform, 0.5f, ring ? 0.57f : 0.5f, ring ? 190 : 165);
            };
        }

        static void PicGem(RectTransform r, int c, float x, float size = 160) { var g = Ui.Img("Gem", r, Color.white); g.preserveAspect = true; Art.Gem(g, c); Square(g.rectTransform, x, 0.5f, size); }

        static void PicMark(RectTransform r, string text) { var t = Ui.Label("Mark", r, text, 72, new Color(0.3f, 0.62f, 0.25f)); t.Bold(); t.rectTransform.Place(0.52f, 0.1f, 0.8f, 0.9f); }

        /* ---------- Жизни ---------- */
        void NoLives(Action go)
        {
            waitLife = go; string Body() => Loc.T("ui.nolives.text", meta.NextLife(), Db.R.lifeRefillMin);
            Window(Loc.T("ui.nolives"), Body(), new List<Item>
            {
                new Item { icon = "Icons/life", title = Loc.T("ui.lives.fill", Db.R.livesMax), desc = Loc.T("ui.have.gold", meta.gems), right = Eco.price.lives.ToString(), rightIcon = "gold", fn = () => Pay(Eco.price.lives, () => { meta.FillLives(); SaveMeta(); waitLife = null; CloseModal(); go(); }, () => NoLives(go)) },
                new Item { icon = "Icons/life", title = Loc.T("ui.lives.one"), desc = Loc.T("ui.lives.one.text"), right = Eco.price.life.ToString(), rightIcon = "gold", fn = () => Pay(Eco.price.life, () => { meta.lives = Mathf.Max(1, meta.lives); SaveMeta(); waitLife = null; CloseModal(); go(); }, () => NoLives(go)) },
                new Item { icon = "Icons/paw", title = Loc.T("ui.lives.ask"), desc = Loc.T("ui.lives.ask.text"), fn = () => { meta.lives = 1; SaveMeta(); waitLife = null; CloseModal(); go(); } },
            }, Loc.T("ui.lives.wait"), CloseModal, tapOut: true);
            modalLive = Body;
        }

        void LivesInfo()
        {
            bool full = meta.lives >= Db.R.livesMax; string Body() => full ? Loc.T("ui.lives.full", Db.R.lifeRefillMin) : Loc.T("ui.nolives.text", meta.NextLife(), Db.R.lifeRefillMin);
            Window(Loc.T("ui.lives", meta.lives, Db.R.livesMax), Body(), full ? null : new List<Item> { new Item { icon = "Icons/life", title = Loc.T("ui.lives.fill", Db.R.livesMax), desc = Loc.T("ui.have.gold", meta.gems), right = Eco.price.lives.ToString(), rightIcon = "gold", fn = () => Pay(Eco.price.lives, () => { meta.FillLives(); SaveMeta(); LivesInfo(); }, LivesInfo) } }, Loc.T("ui.ok"), CloseModal, tapOut: true);
            modalLive = Body;
        }

        /* ---------- Магазин и навыки ---------- */
        /// <summary>Покупка за золото. Не хватает — открываем магазин, back возвращает обратно.</summary>
        void Pay(int cost, Action done, Action back)
        {
            if (meta.Pay(cost)) { SaveMeta(); sfx.Play("coin"); done(); } else Shop(Loc.T("ui.shop.short", cost - meta.gems), back);
        }

        void Shop(string note = null, Action back = null, bool keep = false)
        {
            void Again() => Shop(null, back, true);
            string[] bags = { "gold_bag_small", "gold_bag", "chest_mid", "chest_big" };
            var items = Eco.packs.Select((p, n) => new Item { icon = "Kit/Currency/" + bags[Mathf.Min(n, 3)], title = Loc.T("ui.shop.pack", p.gems) + (string.IsNullOrEmpty(p.tag) ? "" : $"  <size=28><color=#8fe08a>{p.tag}</color></size>"), desc = Loc.T("ui.shop.free"), right = p.usd, fn = () => { meta.gems += p.gems; meta.Add("packs"); SaveMeta(); sfx.Play("confetti"); Toast($"+{p.gems} {Loc.T("ui.gold")}"); Again(); } }).ToList();
            items.AddRange(Eco.exchange.Select(x => new Item { icon = "Kit/Currency/copper_pile", title = Loc.T("ui.shop.swap", x.embers), desc = Loc.T("ui.shop.swap.text"), right = x.gems.ToString(), rightIcon = "gold", off = meta.gems < x.gems, fn = () => Pay(x.gems, () => { meta.embers += x.embers; SaveMeta(); sfx.Play("coinflip"); Toast($"+{x.embers} {Loc.T("ui.copper")}"); Again(); }, back) }));
            items.Add(new Item { icon = "Icons/paw", title = Loc.T("ui.skills"), desc = Loc.T("ui.shop.skills"), fn = () => Skills(() => Shop(null, back)) });
            Window(Loc.T("ui.shop"), (note != null ? $"<color=#ff9a70><b>{note}</b></color>\n" : "") + Loc.T("ui.shop.text", meta.embers, meta.gems), items, Loc.T(back != null ? "ui.back" : "ui.ok"), back ?? CloseModal, tapOut: true, keep: keep);
        }

        void Skills(Action back = null, bool keep = false)
        {
            var items = meta.Heroes.Select(i => SkillItem(i, () => Skills(back, true))).ToList();
            bool poor = items.All(x => x.fn == null || x.off) && items.Any(x => x.off);
            items.AddRange(PartyExtras(() => Skills(back)));
            Window(Loc.T("ui.skills"), Loc.T("ui.skills.text", meta.embers) + (poor ? "\n" + Loc.T("ui.skills.poor") : ""), items, Loc.T(back != null ? "ui.back" : "ui.ok"), back ?? CloseModal, tapOut: true, keep: keep);
        }

        void BuyBoosters(bool keep = false)
        {
            int cost = Eco.price.boosterCu;
            Window(Loc.T("ui.boosters"), Loc.T("ui.have.copper", meta.embers), Db.D.Boosters.Where(x => x.id != "breath" && b.BoostOpen(x.id)).Select(x => new Item
            {
                icon = "Icons/" + x.id, title = $"{x.name}  <size=28>×{run.Boost(x.id)}</size>", desc = x.desc, right = cost.ToString(), rightIcon = "copper", off = meta.embers < cost,
                fn = () => { if (!meta.BuyBooster(run, x.id)) return; SaveMeta(); sfx.Play("coin"); BuyBoosters(true); Hud(); },
            }).ToList(), Loc.T("ui.ok"), () => { CloseModal(); Hud(); }, tapOut: true, keep: keep);
        }

        /* ---------- Достижения ---------- */
        void Achievements()
        {
            var list = Db.D.Achievements.Select(a => (a, have: Mathf.Min(a.need, meta.Progress(a)), done: meta.ach.Contains(a.id))).ToList();
            var next = list.Where(x => !x.done).OrderByDescending(x => (float)x.have / x.a.need).FirstOrDefault();
            Window(Loc.T("ui.ach"), Loc.T("ui.ach.count", list.Count(x => x.done), list.Count) + "\n" + (next.a != null ? Loc.T("ui.ach.next", next.a.name, next.have, next.a.need) : Loc.T("ui.ach.all")),
                list.Select(x => new Item { icon = x.done ? "Icons/trophy" : "Icons/trophy_off", title = x.a.name, desc = $"{x.a.desc} ({x.have}/{x.a.need})\n<color=#e3b23b>{x.a.reward.text}</color>", progress = (float)x.have / x.a.need, right = "+" + x.a.gems, rightIcon = "gold", on = x.done }).ToList(),
                Loc.T("ui.ok"), CloseModal, tapOut: true);
        }

        /* ---------- Настройки и журнал ---------- */
        void Settings()
        {
            var items = new List<Item>();
            void Toggle(string key, bool on, Action<bool> set) => items.Add(new Item { title = Loc.T(key + (on ? "on" : "off")), color = on ? Green : (Color?)null, fn = () => { set(!on); sfx.Play("click"); Haptics.Light(); Settings(); } });
            // В бою сюда заходят чаще всего за выходом, поэтому он первый.
            if (screen == "") items.Add(new Item { icon = "Icons/map", title = Loc.T("ui.tomap"), desc = b.fresh || b.status != "play" ? null : Loc.T("ui.tomap.hint"), fn = () => MapScreen() });
            if (meta.test && screen == "" && b.status == "play") items.Add(new Item { icon = "Icons/star_on", title = Loc.T("ui.test.win"), fn = SkipLevel });
            Toggle("ui.sound.", !sfx.muted, on => sfx.SetMuted(!on));
            Toggle("ui.music.", !music.Muted, on => music.SetMuted(!on));
            if (Haptics.Supported) Toggle("ui.haptics.", Options.Haptics.On, on => Options.Haptics.On = on);
            Toggle("ui.shaking.", Options.Shaking.On, on => Options.Shaking.On = on);
            items.Add(new Item { title = Loc.LangName(Loc.Lang), desc = Loc.T("ui.lang"), fn = Languages });
            items.Add(new Item { icon = "Icons/gear", title = Loc.T("ui.log"), desc = Loc.T("ui.log.hint"), fn = FightLog });
            items.Add(new Item { icon = meta.test ? "Icons/star_on" : "Icons/star_off", title = Loc.T(meta.test ? "ui.test.on" : "ui.test.off"), desc = Loc.T("ui.test.text"), color = meta.test ? Green : (Color?)null, fn = () => { meta.test = !meta.test; SaveMeta(); sfx.Play("click"); if (screen == "map") MapScreen(); Settings(); } });
            Window(Loc.T("ui.settings"), null, items, Loc.T("ui.close"), CloseModal, tapOut: true);
        }

        void Languages() => Window(Loc.T("ui.lang"), null, Loc.Langs.Select(c => new Item { title = Loc.LangName(c), color = c == Loc.Lang ? Green : (Color?)null, on = c == Loc.Lang, fn = () => { if (c == Loc.Lang) Settings(); else GameBoot.SetLanguage(c); } }).ToList(), Loc.T("ui.back"), Settings);

        /* ---------- ТЕСТ (убрать перед релизом): пропуск уровней ---------- */
        bool skipped;

        /// <summary>Обычная победа со всеми наградами, но без боя. В журнал не пишется.</summary>
        void SkipLevel()
        {
            if (b == null || b.status != "play") return;
            CloseModal(); busy = true; skipped = true; b.fresh = false; b.tele = null; b.vulnT = 0;
            b.moves = Mathf.Max(b.moves, Mathf.CeilToInt((float)(b.L.moves * Db.R.starMoves[1]))); if (b.L.goal == null) b.foeHp = shownHp = 0;
            b.status = "win"; board.Mark(null); PlayTurn(Finish());
        }

        System.Collections.IEnumerator SkipSoon() { CloseModal(); while (busy) yield return null; CloseModal(); SkipLevel(); }

        void TestMenu(string t, int i)
        {
            var items = new List<Item>
            {
                new Item { icon = "Icons/map", title = Loc.T("ui.test.play"), color = Green, fn = () => { CloseModal(); StartLevel(t, i); } },
                new Item { icon = "Icons/star_on", title = Loc.T("ui.test.win"), fn = () => { StartLevel(t, i); StartCoroutine(SkipSoon()); } },
            };
            if (i > 0 || Meta.Number(t) > 1) items.Add(new Item { icon = "Icons/star_on", title = Loc.T("ui.test.all"), fn = () => { meta.PassUntil(t, i); SaveMeta(); CloseModal(); MapScreen(); } });
            Window(Loc.T("ui.level.n", Meta.Number(t), i + 1), Db.D.Track(t)[i].name, items, Loc.T("ui.close"), CloseModal, tapOut: true);
        }

        static string FightName(string key)
        {
            var p = key.Split(':'); int l = int.Parse(p[1]); string t = p[0] == "run" ? null : p[0];
            return (t == null ? Loc.T("ui.run.fight", l + 1, Meta.Count(null)) : Loc.T("ui.level.n", Meta.Number(t), l + 1)) + " · " + Db.D.Track(t)[l].name;
        }

        void FightLog()
        {
            var rows = meta.LogStats();
            var items = rows.Select(x => new Item { title = FightName(x.k), desc = Loc.T("ui.log.row", x.N, Mathf.RoundToInt((float)x.win * 100), x.quit, Mathf.RoundToInt((float)x.secs), x.stars.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), x.help, x.extra), right = x.bore.ToString() }).ToList();
            if (rows.Count > 0) items.Insert(0, new Item { title = Loc.T("ui.log.copy"), color = Green, fn = () => ShowText(Loc.T("ui.log"), Report()) });
            Window(Loc.T("ui.log"), Loc.T(rows.Count > 0 ? "ui.log.text" : "ui.log.empty"), items, Loc.T("ui.back"), Settings);
        }

        /// <summary>Отчёт для разработчика: коротко о прогрессе и все бои строками. Личных данных в нём нет.</summary>
        string Report()
        {
            var cur = meta.Current(); var s = new StringBuilder();
            s.Append($"Keepers {Application.version} · {Application.platform} · {Screen.width}x{Screen.height} · {Loc.Lang}\n");
            s.Append($"at {cur.t}:{cur.i + 1} · stars {meta.AllStars()} · copper {meta.embers} · gold {meta.gems} · skills {string.Join("", meta.skills)}\n");
            s.Append("fight;result;moves;left;of;sec;stars;cascade;specials;foe%;help;extra\n");
            foreach (var e in meta.log) s.Append($"{e.k};{e.r};{e.mv};{e.ml};{e.m0};{e.s};{e.st};{e.cas};{e.sp};{e.hp};{e.h};{e.x}\n");
            return s.ToString();
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void KeepersShowText(string title, string text, string copy, string done, string close);
        void ShowText(string title, string text) => KeepersShowText(title, text, Loc.T("ui.log.copy"), Loc.T("ui.log.copied"), Loc.T("ui.close"));
#else
        void ShowText(string title, string text) { GUIUtility.systemCopyBuffer = text; Toast(Loc.T("ui.log.copied")); }
#endif

        /* ---------- Подсказки по нажатию на героя, Реликвию и врага ---------- */
        void HeroInfo(int i)
        {
            var guest = b.Guest(i); var h = Db.D.Heroes[i]; string art = guest?.art ?? h.art; int need = b.Need(i), have = Mathf.Min(need, b.charge[i]); var s = new StringBuilder(b.Wounded(i) ? $"<color=#ff9a70><b>{Loc.T("ui.hero.wounded", b.WoundHeal(i))}</b></color>\n" : ""); s.Append(b.HeroDesc(i));
            if (!b.Shielded && b.L.weak == i) s.Append($"\n<color=#8fe08a>{Loc.T("ui.hero.weak")}</color>"); if (!b.Shielded && b.L.resist == i) s.Append($"\n<color=#ff9a70>{Loc.T("ui.hero.resist")}</color>");
            Window($"{b.NameOf(i)}, {guest?.role ?? h.role}", s.ToString(), Db.D.HeroSkills[i].Take(b.Sk(i)).Select((x, n) => new Item { icon = $"Kit/Skills/{h.art}_{n + 1}", title = x.name, desc = x.desc }).Prepend(new Item { icon = "Gems/gem" + i, title = Loc.T("ui.hero.charge", have, need), desc = Loc.T("ui.hero.how", Elem.Name(i)), progress = (float)have / need }).ToList(), Loc.T("ui.ok"), CloseModal, tapOut: true,
                pic: r => { var f = Portrait(r, out var p); Square(p, 0.5f, 0.5f, 170); Art.Set(f, "Portraits/" + art, Ui.Circle, Gold); });
        }

        /// <summary>Новый герой приходит посреди боя: его карточка загорается, остальное темнеет.</summary>
        void Meet(int i)
        {
            busy = true; Hud(); var card = heroes[i]; card.Pulse(); sfx.Play("confetti");
            vfx.Shock(vfx.At(card.card), card.color, 520); vfx.Burst(vfx.At(card.card), i, 24, 1.6f); Banner(Loc.T("msg.join", b.NameOf(i)), Gold);
            Later(0.9f, () => spotlight.Show(card.card, card.por.sprite, Loc.T("msg.join", b.NameOf(i)), Loc.T("ui.meet." + i), () => { sfx.Play("click"); busy = false; Touch(); Buttons(); }));
        }

        /// <summary>Первое нажатие на бустер объясняет, что он делает; дальше он срабатывает сразу.</summary>
        void BoostInfo(string id)
        {
            var def = Battle.Booster(id);
            Window(def.name, char.ToUpper(def.desc[0]) + def.desc.Substring(1) + ".", null, Loc.T("ui.boost.use"), () => { meta.seen.Add(BoostSeen(id)); SaveMeta(); CloseModal(); UseBooster(id); }, tapOut: true, pic: r => { var im = Ui.Img("Boost", r, Color.white); im.preserveAspect = true; Art.Set(im, "Icons/" + id, Ui.Circle, Gold); Square(im.rectTransform, 0.5f, 0.5f, 170); });
            modalOut = CloseModal; // мимо окна — закрыть, а не потратить бустер
        }

        /// <summary>Первый большой замах босса: всё темнеет, кроме линии удара, рядом объяснение.</summary>
        void BigInfo()
        {
            meta.seen.Add(BigSeen); SaveMeta(); busy = true; sfx.Play("roar");
            spotlight.Show(board.MarkRect, foeFace.sprite, Loc.T("ui.big.title"), Loc.T("ui.big.text"), () => { sfx.Play("click"); busy = false; Touch(); Buttons(); });
        }

        const string BigSeen = "big";

        /// <summary>Метка «объяснение видел». У бустеров с прицелом своя: их правила сменились, и старые игроки должны прочесть новое.</summary>
        static string BoostSeen(string id) => (Battle.Booster(id).aim != null ? "aim:" : "boost:") + id;

        void RelicInfo()
        {
            var adv = b.RelicSpent() ? "ui.relic.info.spent" : !b.Shielded && b.foeHp <= Db.R.relicDamage ? "ui.relic.info.kill" : b.ShadowCount() >= 4 ? "ui.relic.info.shadow" : "ui.relic.info.wait";
            Window(Loc.T("ui.relic.name"), (b.Shielded ? Loc.T("ui.relic.info.goal") : Loc.T("ui.relic.info", Db.R.relicDamage)) + "\n" + (run.track != null ? Loc.T("ui.relic.cost.level") : Loc.T("ui.relic.cost.run", run.whisper)), new List<Item> { new Item { icon = "Icons/sun", title = Loc.T("ui.relic", (int)b.relic), desc = Loc.T(adv) + (b.InParty(Hero.Charles) ? "" : "\n" + Loc.T("ui.relic.star")), progress = (float)(b.relic / 100) } }, Loc.T("ui.ok"), CloseModal, tapOut: true);
        }

        void FoeInfo()
        {
            var L = b.L; var items = new List<Item>();
            if (b.Shielded) items.Add(new Item { icon = "Kit/shield", title = Loc.T("ui.foe.shield"), desc = Loc.T("ui.foe.shield.text") });
            else if (L.weak is int w) items.Add(new Item { icon = "Gems/gem" + w, title = Loc.T("ui.weak", Elem.Name(w)), desc = b.InParty(w) ? Loc.T("ui.foe.hero", b.NameOf(w)) : null });
            if (!b.Shielded && L.resist is int rs) items.Add(new Item { icon = "Gems/gem" + rs, title = Loc.T("ui.resist", Elem.Name(rs)) });
            if (run.track == null) { items.Add(new Item { icon = "Obj/shadow", title = Loc.T("ui.whisper", run.whisper), desc = Loc.T("ui.whisper.text") }); items.AddRange(run.boons.Select(id => Db.D.Boons.Find(x => x.id == id)).Where(x => x != null).Select(x => new Item { icon = Art.Badge(x.id), title = x.name, desc = x.desc })); }
            Window(L.name, L.teach != null ? (string)L.teach["text"] : L.goal != null ? GoalText() : Loc.T("ui.goal.default"), items, Loc.T("ui.ok"), CloseModal, tapOut: true, pic: r => { var f = Portrait(r, out var p); Square(p, 0.5f, 0.5f, 170); string rage = "Portraits/" + L.art + "_rage"; Art.Set(f, half && Art.Get(rage) != null ? rage : "Portraits/" + L.art, Ui.Circle, Gold); });
        }

        /* ---------- Итог боя ---------- */
        /// <summary>Каждый оставшийся ход превращается в выстрел героя и медь.</summary>
        IEnumerator Finale()
        {
            int left = Mathf.Max(0, b.moves), n = Mathf.Min(left, Db.R.finaleShots), coins = b.FinaleEmbers(); if (n == 0 || coins == 0) yield break;
            var tag = Ui.Label("Finale", root, "", 54, Gold).Shade(3); tag.Bold(); tag.rectTransform.anchorMin = tag.rectTransform.anchorMax = new Vector2(0.5f, 0.775f); tag.rectTransform.sizeDelta = new Vector2(800, 80);
            var party = Enumerable.Range(0, Hero.Count).Where(b.InParty).ToList();
            for (int k = 0; k < n; k++)
            {
                int c = party.Count > 0 ? party[k % party.Count] : k % Hero.Count; var from = b.L.heroes != false ? vfx.At(heroes[c].face) : vfx.At(movesText); if (b.L.heroes != false) heroes[c].Pulse();
                vfx.Shot(from, vfx.At(foeBody) + UnityEngine.Random.insideUnitCircle * 50, Elem.Bright(c), 44, 0.3f, () => { vfx.Burst(vfx.At(foeBody), 4, 5); vfx.Shake(foeBody, 8, 0.15f); });
                sfx.Play("ready", 1 + k * 0.07f); movesText.text = (left - Mathf.RoundToInt((k + 1f) * left / n)).ToString(); tag.text = Loc.T("ui.finale", Mathf.RoundToInt((k + 1f) * coins / n));
                yield return new WaitForSeconds(0.11f);
            }
            yield return new WaitForSeconds(0.55f); Destroy(tag.gameObject);
        }

        void ShowResult(bool win) { Pace.Move(3); sfx.Play(win ? "win" : "lose"); if (win) ShowWin(); else { meta.Lose(run, b, Seconds); SaveMeta(); ShowLose(); } }

        void ShowWin()
        {
            var r = run; var w = meta.Win(r, b, Seconds, skipped); skipped = false; SaveMeta(); sfx.Play("coin");
            if (!w.last) Rewards(); // после босса — когда закончится сценка, чтобы плашки её не закрывали
            var s = new StringBuilder(Loc.T("ui.win.copper", w.embers)); if (w.finale > 0) s.Append(" " + Loc.T("ui.win.finale", w.finale));
            if (w.partyHp >= 0) s.Append("\n" + (w.camp > 0 ? Loc.T("ui.win.camp", w.partyHp, w.partyMax, w.camp) : Loc.T("ui.win.party", w.partyHp, w.partyMax)));
            if (w.bonus > 0) s.Append("\n" + Loc.T("ui.win.bonus", w.bonus));
            var items = new List<Item>();
            if (r.track == null)
            {
                if (w.last) { Rewards(); SaveMeta(); Window(Loc.T("ui.run.won"), s + "\n" + Loc.T("ui.run.won.text", r.runEmbers), null, Loc.T("ui.shelter"), () => Shelter(), w.stars); return; }
                items.AddRange(Meta.BoonChoices(r, meta, Rng.FromTime()).Select(x => new Item { icon = Art.Badge(x.id), title = x.name, desc = x.desc, fn = () => { r.boons.Add(x.id); r.level++; Begin(r); } }));
                Window(Loc.T("ui.win"), s + "\n<b>" + Loc.T("ui.run.pick") + "</b>", items, null, null, w.stars); return;
            }
            if (w.gift > 0) s.Append("\n" + Loc.T("ui.win.gift", w.gift));
            string t = r.track; int i = r.level, gap = Meta.Info(t).bossStars - meta.Stars(t, true); var next = Meta.NextChapter(t);
            bool gate = !w.last && i + 1 == Meta.Count(t) - 1 && !meta.BossOpen(t);
            if (w.last) s.Append("\n" + (next != null ? Loc.T("ui.win.chapter", Meta.Info(next).title) : Loc.T(b.RelicSpent() ? "ui.end.dark" : "ui.end.light")));
            if (gate) s.Append("\n" + Loc.T("ui.win.gate", Meta.Info(t).bossStars, gap));
            // Навык предлагается один раз; окно навыков возвращает сюда же, кнопка следующего уровня остаётся.
            int? offer = meta.TakeSkillOffer(); SaveMeta();
            void Show() => WinWindow(w, s.ToString(), t, i, next, gate, offer, false);
            if (w.last) PlayScene(t, meta.TakeOutro(t, b.RelicSpent()), () => { ClearScreen(); Rewards(); SaveMeta(); Show(); }); else Show();
        }

        /// <summary>Окно победы главы. Строится заново после окна навыков (again — без повторной анимации).</summary>
        void WinWindow(Meta.WinInfo w, string text, string t, int i, string next, bool gate, int? offer, bool again)
        {
            Hud(); // медь наверху — уже с наградой и после покупок
            var items = new List<Item>(); Item best = null;
            if (w.last)
            {
                // Конец главы: сначала экран отряда, оттуда — в новую главу.
                best = next != null
                    ? new Item { icon = "Icons/map", title = Meta.Info(next).title, desc = Db.D.Track(next)[0].name, color = Green, fn = () => PartyGrown(Loc.T("ui.party.go", Meta.Number(next)), () => GoNext(next, Mathf.Min(meta.Passed(next), Meta.Count(next) - 1))) }
                    : new Item { icon = "Icons/paw", title = Loc.T("ui.party.title"), desc = Loc.T("ui.party.look"), color = Green, fn = () => PartyGrown(Loc.T("ui.tomap"), () => MapScreen(true)) };
                if (meta.Unlocked("run")) items.Add(new Item { icon = "Icons/campfire", title = Loc.T("ui.run"), desc = Loc.T("ui.run.text"), fn = StartRun });
            }
            else if (gate)
                items.AddRange(Enumerable.Range(0, Meta.Count(t) - 1).Where(k => meta.StarsAt(t, k) < 3).Take(3).Select(k => new Item { icon = "Icons/star_on", title = Loc.T("ui.level", k + 1) + " · " + Db.D.Track(t)[k].name, desc = Loc.T("ui.stars.of", meta.StarsAt(t, k)), fn = () => StartLevel(t, k) }));
            else
            {
                var nl = Db.D.Track(t)[i + 1];
                best = new Item { icon = "Portraits/" + nl.art, title = Loc.T("ui.win.next", i + 2), desc = nl.name + (nl.teach != null && !Quiet(nl.teach) && !meta.seen.Contains(t + ":" + (i + 1)) ? " · " + Loc.T("ui.win.new", (string)nl.teach["title"]) : ""), color = Green, fn = () => GoNext(t, i + 1) };
            }
            if (best != null) items.Insert(0, best);
            items.InsertRange(0, Finds(w, () => WinWindow(w, text, t, i, next, gate, offer, true)));
            if (GrowthItem(offer, () => WinWindow(w, text, t, i, next, gate, offer, true)) is Item grow) items.Insert(best != null ? items.IndexOf(best) + 1 : 0, grow);
            if (w.stars < 3) items.Add(new Item { icon = "Icons/star_off", title = Loc.T("ui.win.replay"), desc = w.needHp > 0 ? Loc.T("ui.win.replay.hp", w.needHp) : Loc.T("ui.win.replay.text", Mathf.CeilToInt((float)(Db.D.Track(t)[i].moves * Db.R.starMoves[1]))), fn = () => StartLevel(t, i) });
            Window(w.last ? Loc.T("ui.win.chapter.title", Meta.Number(t)) : Loc.T("ui.win"), text, items, Loc.T("ui.tomap"), () => MapScreen(true), w.stars, keep: again);
        }

        /// <summary>Отряд проходит по карте к следующему бою, и бой начинается сам.</summary>
        void GoNext(string t, int i) => MapScreen(true, () => StartLevel(t, i));

        void ShowLose()
        {
            var r = run; bool near = b.NearWin(); var items = new List<Item>();
            string left = b.L.goal != null ? GoalLeftText() : Loc.T("ui.lose.hp", Mathf.CeilToInt((float)b.foeHp), b.foeMax);
            void Resume(string say) { meta.Unlose(r); SaveMeta(); CloseModal(); shownParty = b.party; busy = false; Touch(); Banner(Loc.T("ui.movesgain", "+5"), Gold); Say(say); Hud(); }
            if (near) items.Add(new Item { icon = "Icons/moves5", title = Loc.T("ui.extra", Db.R.nearWinMoves), desc = left, right = Eco.price.moves.ToString(), rightIcon = "gold", color = Green, fn = () => Pay(Eco.price.moves, () => { b.ExtraMoves(); Resume(Loc.T("ui.almost", Db.R.nearWinMoves)); }, ShowLose) });
            if (b.L.boosters != false)
            {
                int n = r.Boost("breath"); void Breath() { r.boost["breath"] = r.Boost("breath") - 1; meta.Add("boosters"); b.SecondWind(); Resume(Loc.T("ui.breath.done")); }
                items.Add(new Item { icon = "Icons/breath", title = Db.D.Boosters.Find(x => x.id == "breath").name, desc = Loc.T("ui.breath.text"), right = n > 0 ? "×" + n : Eco.price.breath.ToString(), rightIcon = n > 0 ? null : "gold", fn = () => { if (n > 0) Breath(); else Pay(Eco.price.breath, () => { r.boost["breath"] = 1; meta.Add("bought"); Breath(); }, ShowLose); } });
            }
            string text = b.reason + (near ? "" : "\n" + left);
            if (r.track == null)
            {
                Window(Loc.T(near ? "ui.lose.near" : "ui.lose"), text + "\n" + Loc.T("ui.run.lose"), items, Loc.T("ui.run.end"), () =>
                {
                    LoseLife("ui.life.run"); meta.EndRun(); SaveMeta();
                    Window(Loc.T("ui.run.over"), Loc.T("ui.run.over.text", r.runEmbers, Db.R.runConsolationEmbers), null, Loc.T("ui.shelter"), () => Shelter());
                });
                return;
            }
            if (b.L.teach != null) text += "\n" + (string)b.L.teach["text"];
            items.Add(new Item { icon = "Icons/map", title = Loc.T("ui.tomap"), desc = Loc.T("ui.lose.map"), fn = () => { LoseLife("ui.life.lose"); MapScreen(); } });
            Window(Loc.T(near ? "ui.lose.near" : "ui.lose"), text, items, Loc.T("ui.lose.retry"), () => { LoseLife("ui.life.lose"); StartLevel(r.track, r.level); });
        }

        /* ---------- Убежище ---------- */
        void Shelter(bool keep = false)
        {
            if (screen == "") MapScreen();
            Window(Loc.T("ui.shelter"), Loc.T("ui.shelter.text", meta.embers), Db.D.Upgrades.Select(u =>
            {
                int l = meta.Up(u.id); bool max = l >= u.max;
                return new Item { icon = Art.Badge("up:" + u.id), title = u.name, dots = l, dotsMax = u.max, desc = u.desc, right = max ? null : Db.D.UpgradeCost[l].ToString(), rightIcon = max ? null : "copper", off = !max && meta.embers < Db.D.UpgradeCost[l], fn = max ? null : () => { if (meta.BuyUpgrade(u.id)) { SaveMeta(); sfx.Play("magic"); Shelter(true); } } };
            }).Append(new Item { title = Loc.T("ui.run.again"), color = Green, fn = StartRun }).ToList(), Loc.T("ui.tomap"), CloseModal, keep: keep);
        }
    }
}
