using System.Collections;
using System.Linq;
using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;
using static Keepers.Game.Palette;

namespace Keepers.Game
{
    /// <summary>Гибель врага: он падает со сцены, а после босса наверх вылетает трофей.</summary>
    public sealed partial class BattleView
    {
        const float TrophyRise = 0.6f, TrophyStay = 1.1f, TrophySize = 420;

        IEnumerator FoeFalls()
        {
            int blows = b.L.boss ? 5 : 2;
            for (int k = 0; k < blows; k++)
            {
                var at = vfx.At(foeFace) + Random.insideUnitCircle * 130;
                vfx.Shock(at, Gold, 260); vfx.Burst(at, Rune.Star, 14, 1.6f); vfx.Shake(foeBody, 16, 0.2f); sfx.Play("hit"); stage.Hurt();
                yield return new WaitForSeconds(0.14f);
            }
            stage.Stagger(); stage.Fall();
            yield return new WaitForSeconds(FoeStage.FallTime * 0.8f);
            var ground = vfx.At(foeBody) + Vector2.down * foeBody.rect.height * 0.3f; float side = foeBody.rect.width * 0.3f;
            for (int k = -1; k <= 1; k++) vfx.Dust(ground + Vector2.right * side * k, new Color(0.62f, 0.55f, 0.47f, 0.6f), 240, 3);
            sfx.Play("boom"); Haptics.Heavy(); vfx.Shake(boardFrame, b.L.boss ? 24 : 12, 0.35f);
        }

        /// <summary>Трофей босса вылетает из пыли на середину сцены и сияет. У Похода трофеев нет.</summary>
        IEnumerator TrophyRises()
        {
            var trophy = Db.D.BossTrophies.FirstOrDefault(x => x.track == run.track);
            if (trophy == null || !b.L.boss || run.level != Meta.Count(run.track) - 1) { yield return new WaitForSeconds(0.9f); yield break; }
            var from = vfx.At(foeBody) + Vector2.down * 160; var to = vfx.At(stage.Root) + Vector2.down * 40;
            var item = vfx.Prop("Trophies/" + trophy.id, from, TrophySize, new Vector2(0.5f, 0.5f)); item.localScale = Vector3.zero;
            sfx.Play("magic"); vfx.Shock(from, Gold, 520);
            yield return Over(TrophyRise, t =>
            {
                item.anchoredPosition = Vector2.Lerp(from, to, Ease.Out(t)) + Vector2.up * (120 * Mathf.Sin(t * Mathf.PI));
                item.localScale = Vector3.one * Mathf.LerpUnclamped(0.2f, 1, Ease.Back(t));
                item.localRotation = Quaternion.Euler(0, 0, 200 * (1 - Ease.Out(t)));
            });
            sfx.Play("ready", 1.2f); Haptics.Medium(); vfx.Shock(to, Gold, 900); vfx.Burst(to, Rune.Star, 26, 2);
            Banner(trophy.name, Gold);
            yield return Over(TrophyStay, t => item.localScale = Vector3.one * (1 + 0.05f * Mathf.Sin(t * Mathf.PI * 3)));
            vfx.Tween(item, 0.25f, t => vfx.SetAlpha(item, 1 - t), () => Destroy(item.gameObject));
        }

        void OnDestroy()
        {
            stage?.Dispose();
            if (actors != null) foreach (var a in actors) a.Dispose();
        }
    }
}
