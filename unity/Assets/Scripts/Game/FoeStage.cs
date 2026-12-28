using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;
using static Keepers.Game.Widgets;

namespace Keepers.Game
{
    /// <summary>Сцена над доской: крупный враг. Дышит, морщится и отлетает от удара, замахивается и бросается на отряд, а в конце падает.</summary>
    sealed class FoeStage
    {
        /// <summary>Через сколько секунд после замаха лапа дотягивается до отряда.</summary>
        public const float StrikeHit = 0.3f;
        public const float FallTime = 0.75f;
        const float StrikeTime = 0.62f, HurtTime = 0.45f, EnterTime = 0.55f, WindUp = 0.36f; // WindUp — доля удара, которая уходит на замах
        const float PlaceX = 0.71f, BossScale = 1.1f;
        static readonly Color Halo = new Color(1, 0.93f, 0.78f, 0.2f), Danger = new Color(1, 0.25f, 0.1f, 0.6f), Dazed = new Color(1, 0.82f, 0.3f, 0.75f);
        static readonly int White = Shader.PropertyToID("_White");

        public readonly RectTransform Root;
        /// <summary>Место врага: его трясут эффекты. Позу держит вложенная figure, поэтому тряска и поза не мешают друг другу.</summary>
        public readonly RectTransform Body;
        public readonly Image Face;
        public readonly FoeShield Shield;
        readonly RectTransform stand, figure; readonly Image glow; readonly Material skin;
        string art; bool boss, rage, staggered; float flash, whiteShown, hurt, strike = 1, enter = 1, fall = -1, lean;

        public FoeStage(Transform parent)
        {
            Root = Ui.Rect("Stage", parent).Alone();
            stand = Ui.Rect("Stand", Root);
            stand.sizeDelta = Vector2.zero; // двигается только раскладкой: тряска потом вернёт Body ровно на место
            Body = Ui.Rect("Foe", stand); Body.anchorMin = Body.anchorMax = Body.pivot = new Vector2(0.5f, 0);
            glow = Ui.Img("Glow", Body, Halo, Ui.Glow); glow.rectTransform.Place(-0.35f, -0.25f, 1.35f, 1.35f);
            figure = Ui.Rect("Figure", Body); figure.Place(0, 0, 1, 1); figure.pivot = new Vector2(0.5f, 0);
            Face = Ui.Img("Face", figure, Color.white); Face.rectTransform.Place(0, 0, 1, 1);
            Face.material = skin = Figures.Skin();
            Shield = new FoeShield(Body);
        }

        /// <summary>Низ сцены темнее: на нём плашка с текстом. Кладётся поверх врага и героев, поэтому последним.</summary>
        public void AddShade() =>
            Ui.Img("Shade", Root, new Color(0.02f, 0.03f, 0.03f, 0.75f), Ui.FadeUp).rectTransform.Place(0, 0, 1, 0.42f);

        /// <param name="height">Рост врага.</param>
        /// <param name="floor">На какой высоте он стоит: срез рисунка прячется за плашкой, а морда остаётся на виду.</param>
        public void Fit(float height, float floor)
        {
            stand.anchorMin = stand.anchorMax = new Vector2(PlaceX, 0); stand.anchoredPosition = new Vector2(0, floor);
            Body.sizeDelta = Vector2.one * height;
        }

        /// <summary>Новый враг выходит на сцену. still — уже стоит: экран собрали заново посреди боя.</summary>
        public void Show(Level L, bool still)
        {
            art = L.art; boss = L.boss; rage = staggered = false; hurt = flash = lean = 0; strike = 1; fall = -1; enter = still ? 1 : 0;
            Body.localScale = Vector3.one * (boss ? BossScale : 1);
            Art.Get(Figures.Foe(art, "_rage")); Art.Get(Figures.Foe(art, "_hurt")); // грузим сразу, а не в миг первого удара
            Shield.Show(L); Mood(); Face.color = Color.white;
        }

        /// <summary>Перелом боя: дальше враг злой.</summary>
        public void Enrage() { rage = true; Mood(); }

        /// <summary>Враг получил удар: вспыхивает, морщится и отшатывается.</summary>
        public void Hurt() { bool calm = hurt <= 0; hurt = HurtTime; flash = 1; if (calm) Mood(); }

        public void Strike() => strike = 0;

        /// <summary>Последний удар: враг больше не приходит в себя.</summary>
        public void Stagger() { staggered = true; hurt = HurtTime; flash = 1; Mood(); }

        public void Fall() => fall = 0;

        /// <summary>Лицо по состоянию: больно, злой, спокойный.</summary>
        void Mood() => Art.Set(Face, Figures.Foe(art, hurt > 0 || staggered ? "_hurt" : rage ? "_rage" : ""), Ui.Circle, Color.grey);

        public void Tick(Battle b, float dt, float now)
        {
            Shield.Tick(dt, now);
            if (hurt > 0 && !staggered && (hurt -= dt) <= 0) Mood();
            strike = Mathf.Min(1, strike + dt / StrikeTime); enter = Mathf.Min(1, enter + dt / EnterTime);
            if (fall >= 0) fall = Mathf.Min(1, fall + dt / FallTime);
            flash = Mathf.MoveTowards(flash, 0, dt * 6);
            if (flash != whiteShown) { whiteShown = flash; skin.SetFloat(White, 0.8f * flash); }

            bool play = b.status == "play", dazed = play && b.vulnT > 0, danger = play && !dazed && b.L.dmg > 0 && (b.timer <= 1 || b.tele != null);
            lean = Mathf.MoveTowards(lean, danger ? 1 : 0, dt * 3);
            Pose(dazed, now); Light(dazed, danger, now);
        }

        /// <summary>Поза складывается из состояний: выход, угроза, замах, боль, падение. Отряд слева, поэтому вперёд — это влево.</summary>
        void Pose(bool dazed, float now)
        {
            float u = Body.sizeDelta.y; var at = Vector2.zero; float tilt = 0, wide = 1, tall = 1;
            at.x += 1.2f * u * (1 - Ease.Out(enter));
            at += new Vector2(-0.03f * u + 1.5f * Mathf.Sin(now * 31), 0) * lean; tilt += 3 * lean;
            if (strike < 1)
            {
                bool back = strike < WindUp; float k = back ? Ease.Out(strike / WindUp) : 1 - (strike - WindUp) / (1 - WindUp);
                float rush = back ? 0 : Mathf.Sin(k * Mathf.PI * 0.5f) * Mathf.Min(1, (1 - k) * 7);
                at += back ? new Vector2(0.1f, 0.03f) * (u * k) : new Vector2(-0.34f, -0.08f) * (u * rush);
                tilt += back ? -9 * k : 11 * rush; wide += back ? -0.05f * k : 0.24f * rush; tall += back ? 0.05f * k : 0.2f * rush;
            }
            if (hurt > 0)
            {
                float k = staggered ? 0.8f + 0.2f * Mathf.Sin(now * 9) : hurt / HurtTime;
                at += new Vector2(0.09f, 0.01f) * (u * k); tilt -= 8 * k; wide += 0.06f * k; tall -= 0.09f * k;
            }
            if (dazed) tilt += 7 * Mathf.Sin(now * 3.2f);
            if (fall >= 0) { at.y -= 1.1f * u * Ease.In(fall); tilt -= 26 * Ease.InOut(fall); }
            figure.anchoredPosition = at; figure.localRotation = Quaternion.Euler(0, 0, tilt);
            figure.localScale = new Vector3(wide, tall, 1);
        }

        /// <summary>Свет за спиной: спокойный, красный перед ударом, золотой, когда босс оглушён.</summary>
        void Light(bool dazed, bool danger, float now)
        {
            var to = dazed ? Dazed : danger ? Danger : Halo; if (fall >= 0) to.a = 0;
            if (dazed || danger) to.a *= 0.8f + 0.2f * Mathf.Sin(now * 6);
            glow.color = Color.Lerp(glow.color, to, 0.12f);
        }

        public void Dispose() => Object.Destroy(skin);
    }
}
