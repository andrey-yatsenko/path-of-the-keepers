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
    /// <summary>
    /// Развитие отряда: навыки героев, предложение прокачки после победы, метка на кнопке героев,
    /// экран «Отряд стал сильнее» в конце главы и вспышка нового навыка в следующем бою.
    /// Прокачку предлагаем только вне боя.
    /// </summary>
    public partial class BattleView
    {
        /// <summary>Герои, которые выучили навык после последнего боя: в следующем бою их карточка вспыхнет.</summary>
        readonly List<int> learned = new List<int>();

        /// <summary>Строка героя в окне навыков. history — ещё и список уже открытых навыков (экран отряда).</summary>
        Item SkillItem(int hero, Action again, bool history = false)
        {
            var h = Db.D.Heroes[hero]; var tree = Db.D.HeroSkills[hero]; int l = meta.skills[hero];
            var next = l < tree.Count ? tree[l] : null; var price = meta.SkillPrice(hero);
            string desc = next == null ? Loc.T("ui.skills.all") : $"<b>{next.name}</b>: {next.desc}";
            if (history && l > 0) desc = Loc.T("ui.party.learned", string.Join(", ", tree.Take(l).Select(s => s.name))) + "\n" + (next == null ? desc : Loc.T("ui.party.next", desc));
            return new Item
            {
                icon = "Portraits/" + h.art, title = h.name, dots = l, dotsMax = tree.Count, desc = desc,
                right = price?.ToString(), rightIcon = price != null ? "copper" : null, off = price is int p && meta.embers < p,
                fn = next == null ? null : () => { if (!meta.BuySkill(hero)) return; learned.Add(hero); SaveMeta(); sfx.Play("magic"); Toast($"{h.name}: {next.name}"); again(); },
            };
        }

        /// <summary>Строка окна победы: предложение навыка (один раз на навык) или полоска меди до ближайшего.</summary>
        Item GrowthItem(int? offer, Action back)
        {
            if (!(meta.NextSkillHero() is int hero) || !(meta.SkillPrice(hero) is int price)) return null;
            var h = Db.D.Heroes[hero]; var skill = Db.D.HeroSkills[hero][meta.skills[hero]];
            if (offer is int o && o == hero)
                return new Item { icon = "Portraits/" + h.art, title = Loc.T("ui.offer.title", h.name, skill.name), desc = skill.desc, right = price.ToString(), rightIcon = "copper", progress = 1, color = Amber, on = true, fn = () => Skills(back) };
            return new Item { icon = "Kit/Currency/copper_pile", title = Loc.T("ui.offer.bar", Mathf.Min(meta.embers, price), price), desc = Loc.T("ui.offer.next", h.name, skill.name), progress = Mathf.Clamp01((float)meta.embers / price), fn = () => Skills(back) };
        }

        /// <summary>Конец главы: герои отряда, их навыки и следующий шаг, дальше — кнопка к новой главе.</summary>
        void PartyGrown(string btn, Action go, bool keep = false)
        {
            var items = meta.Heroes.Select(i => SkillItem(i, () => PartyGrown(btn, go, true), true)).ToList();
            Window(Loc.T("ui.party.title"), Loc.T("ui.party.text", meta.embers), items, btn, go, keep: keep);
        }

        /* ---------- Трофеи с боссов и парные приёмы ---------- */
        static string TrophyIcon(BossTrophyDef trophy) => "Portraits/" + Db.D.Track(trophy.track).Last().art; // пока трофеи не нарисованы, их хозяева

        static string Sentence(string text) => char.ToUpper(text[0]) + text.Substring(1);

        /// <summary>Строки под навыками: трофеи и парные приёмы. Пока их нет, игрок о них не знает.</summary>
        IEnumerable<Item> PartyExtras(Action back)
        {
            if (meta.Worn is BossTrophyDef worn) yield return new Item { icon = TrophyIcon(worn), title = Loc.T("ui.trophies"), desc = Loc.T("ui.trophies.now", worn.name) + "\n" + Sentence(worn.desc), fn = () => Trophies(back) };
            if (OpenPairs.Any()) yield return new Item { icon = "Icons/paw", title = Loc.T("ui.pairs"), desc = Loc.T("ui.pairs.text"), fn = () => Pairs(back) };
        }

        /// <summary>Выбор трофея: отряд носит один.</summary>
        void Trophies(Action back, bool keep = false)
        {
            var items = Db.D.BossTrophies.Where(meta.HasTrophy).Select(x => new Item
            {
                icon = TrophyIcon(x), title = x.name, desc = Sentence(x.desc) + (meta.Worn == x ? $"\n<color=#8fe08a>{Loc.T("ui.trophies.worn")}</color>" : ""), on = meta.Worn == x, color = meta.Worn == x ? Green : (Color?)null,
                fn = () => { meta.Wear(x); SaveMeta(); sfx.Play("made"); Trophies(back, true); },
            }).ToList();
            Window(Loc.T("ui.trophies"), Loc.T("ui.trophies.text"), items, Loc.T("ui.back"), back, tapOut: true, keep: keep);
        }

        /// <summary>Приёмы, открытые отрядом.</summary>
        IEnumerable<PairDef> OpenPairs => Db.D.Pairs.Where(p => meta.Done(p.after) && p.heroes.All(meta.HasHero));

        void Pairs(Action back) =>
            Window(Loc.T("ui.pairs"), Loc.T("ui.pairs.text"), OpenPairs.Select(p => new Item { icon = "Portraits/" + Db.D.Heroes[p.heroes[0]].art, title = p.name, desc = p.desc }).ToList(), Loc.T("ui.back"), back, tapOut: true);

        /// <summary>Что отряд нашёл в этом бою: друга и трофей с босса.</summary>
        IEnumerable<Item> Finds(Meta.WinInfo w, Action back)
        {
            if (w.found is int hero) yield return new Item { icon = "Portraits/" + Db.D.Heroes[hero].art, title = Db.D.Heroes[hero].name, desc = Loc.T("ui.found." + hero), color = Amber, on = true };
            if (w.trophy is BossTrophyDef trophy) yield return new Item { icon = TrophyIcon(trophy), title = Loc.T("ui.win.trophy", trophy.name), desc = Sentence(trophy.desc), color = Amber, on = true, fn = () => Trophies(back) };
        }

        /// <summary>Сколько навыков можно купить прямо сейчас (по одному на героя).</summary>
        int Learnable() { int n = 0; foreach (int i in meta.Heroes) if (meta.SkillPrice(i) is int p && meta.embers >= p) n++; return n; }

        /// <summary>Золотой кружок с числом на углу кнопки героев, пока есть что выучить.</summary>
        void SkillBadge(Component button)
        {
            int n = Learnable(); if (n == 0) return;
            var bg = Ui.Img("Badge", button.transform, new Color(0.78f, 0.26f, 0.22f), Ui.Circle); Square(bg.rectTransform, 0.96f, 0.86f, 64);
            var t = Ui.Label("N", bg.transform, n.ToString(), 36, Color.white); t.Bold(); t.rectTransform.Place(0, 0, 1, 1);
            var r = bg.rectTransform; vfx.Tween(bg, 600, k => r.localScale = Vector3.one * (1 + 0.08f * Mathf.Sin(Time.time * 4)));
        }

        /// <summary>Кнопка «Герои» в углу карты: ведёт в навыки отряда.</summary>
        void HeroesButton(RectTransform c)
        {
            var im = Ui.Kit("Heroes", c, "btn_wood", 96); im.rectTransform.Place(0.02f, 0.858f, 0.27f, 0.906f); // под строкой ресурсов: внизу карты — табличка главы
            Clickable(im, () => { sfx.Play("click"); Skills(() => MapScreen()); });
            var ic = Ui.Img("I", im.transform, Color.white); Art.Set(ic, "Icons/paw", Ui.Circle, Gold); ic.preserveAspect = true; Square(ic.rectTransform, 0.2f, 0.5f, 56);
            var l = Ui.Label("T", im.transform, Loc.T("ui.heroes"), 40, Cream, TextAnchor.MiddleLeft).Shade(3); l.Bold(); l.resizeTextMinSize = 24; l.rectTransform.Place(0.35f, 0.12f, 1, 0.88f); l.Inside();
            SkillBadge(im);
        }

        /// <summary>Первый бой после покупки: карточка героя вспыхивает и показывает название нового навыка.</summary>
        void AnnounceSkills()
        {
            if (learned.Count == 0 || b == null || !b.L.heroes || ModalOpen) return;
            float delay = 0;
            foreach (int hero in learned.Distinct())
            {
                var card = heroes[hero]; var name = Db.D.HeroSkills[hero][Mathf.Clamp(meta.skills[hero] - 1, 0, Db.D.HeroSkills[hero].Count - 1)].name;
                vfx.Tween(card.card, 0.01f, _ => { }, () =>
                {
                    card.Pulse(); sfx.Play("ready");
                    var at = vfx.At(card.card); vfx.Shock(at, card.color, 320); vfx.Burst(at, hero, 16);
                    vfx.Number(at + Vector2.up * 150, name, Gold, 34, 2.2f);
                }, delay);
                delay += 0.6f;
            }
            learned.Clear();
        }
    }
}
