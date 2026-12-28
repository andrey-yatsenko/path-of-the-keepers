using UnityEngine;
using UnityEngine.UI;

namespace Keepers.Game
{
    /// <summary>Герой, который выскакивает на сцену напротив врага, делает своё дело и уходит.</summary>
    sealed class HeroActor
    {
        /// <summary>Через сколько секунд герой встал и бьёт.</summary>
        public const float EnterTime = 0.2f;
        const float StayTime = 0.62f, LeaveTime = 0.2f, Life = EnterTime + StayTime + LeaveTime;

        public readonly Image Face;
        readonly RectTransform root; readonly Image streak; readonly Material skin; readonly float place, size;
        float t = Life, floor; Color color;

        public bool Up => t < EnterTime + StayTime;

        /// <param name="place">Середина героя в долях ширины сцены.</param>
        /// <param name="size">Рост в долях роста врага: напарник стоит дальше и меньше.</param>
        public HeroActor(Transform stage, float place, float size)
        {
            this.place = place; this.size = size;
            root = Ui.Rect("Hero", stage); root.anchorMin = root.anchorMax = new Vector2(place, 0); root.pivot = new Vector2(0.5f, 0);
            streak = Ui.Img("Streak", root, Color.clear, Ui.Beam); streak.rectTransform.Place(-0.6f, 0.08f, 1.9f, 0.98f);
            Face = Ui.Img("Face", root, Color.white); Face.rectTransform.Place(0, 0, 1, 1); Face.material = skin = Figures.Skin();
            root.gameObject.SetActive(false);
        }

        /// <summary>Напарник стоит за спиной у того, кто бьёт.</summary>
        public void SetBehind() => root.SetAsFirstSibling();

        public void Fit(float height, float floor) { root.sizeDelta = Vector2.one * (height * size); this.floor = floor; }

        /// <summary>Выходит на сцену. Возвращает, сколько ждать до удара.</summary>
        public float Enter(string art, Color c)
        {
            if (!Art.Set(Face, Figures.Hero(art), null, Color.clear)) return 0;
            color = c; t = 0; root.gameObject.SetActive(true); Pose();
            return EnterTime;
        }

        public void Leave() { if (Up) t = EnterTime + StayTime; }

        public void Tick(float dt)
        {
            if (t >= Life) return;
            t += dt; if (t >= Life) { root.gameObject.SetActive(false); return; }
            Pose();
        }

        void Pose()
        {
            float u = root.sizeDelta.y, act = Mathf.Clamp01((t - EnterTime) / 0.3f), away = Mathf.Clamp01((t - EnterTime - StayTime) / LeaveTime);
            float come = Ease.Back(Mathf.Clamp01(t / EnterTime)), push = Mathf.Sin(act * Mathf.PI);
            float hidden = (place + 0.7f) * u * 2; // отсюда героя не видно за краем экрана
            root.anchoredPosition = new Vector2(Mathf.LerpUnclamped(-hidden, 0, come) + 0.1f * u * push - hidden * Ease.In(away), floor);
            Face.rectTransform.localRotation = Quaternion.Euler(0, 0, -7 * push);
            Face.rectTransform.localScale = Vector3.one * (1 + 0.06f * push);
            streak.color = Vfx.Fade(color, 0.6f * Mathf.Clamp01(t / EnterTime) * (1 - away) * (1 - 0.5f * act));
        }

        public void Dispose() => Object.Destroy(skin);
    }
}
