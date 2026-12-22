using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Keepers.Game
{
    /// <summary>Из чего состоят эффекты. Порядок — порядок слоёв: дым внизу, свет сверху.</summary>
    public enum Bit { Smoke, Rock, Leaf, Ice, Splash, Drop, Swirl, Fire, Impact, Blast, Ring, Glow, Streak, Flare }

    /// <summary>
    /// Частицы Unity поверх интерфейса. На каждый вид одна система: все его частицы рисуются одним вызовом,
    /// а память выделяется один раз. Координаты и размеры — в единицах холста, как у остальных эффектов.
    /// </summary>
    public sealed class Particles : MonoBehaviour
    {
        /// <summary>Свойства вида, общие для всех его частиц.</summary>
        sealed class Look
        {
            public string sheet; public int cols = 1, rows = 1;
            public float add, bright = 1, gravity, drag, spin, noise;
            public bool film;                             // раскадровка идёт по времени жизни, иначе каждой частице достаётся случайный кадр
            public bool tumble;                           // раскадровка крутится по кругу: лист кувыркается
            public float stretch;                         // вытянуть по скорости: искры и капли
            public float grow0 = 1, grow1 = 1;            // размер в начале и в конце жизни
            public float fadeIn = 0.05f, fadeOut = 0.6f;  // доли жизни: когда проявилась и с какого мига гаснет
            public int max = 120;
        }

        static readonly Look[] Looks = new Look[Enum.GetValues(typeof(Bit)).Length];

        static Particles()
        {
            void Set(Bit kind, Look look) => Looks[(int)kind] = look;
            Set(Bit.Smoke, new Look { sheet = "smoke", cols = 6, rows = 6, film = true, drag = 2.5f, spin = 40, grow0 = 0.45f, grow1 = 1.5f, fadeIn = 0.12f, fadeOut = 0.35f });
            Set(Bit.Rock, new Look { sheet = "rocks", cols = 4, rows = 4, gravity = 1900, spin = 420, grow1 = 0.7f, fadeOut = 0.75f });
            Set(Bit.Leaf, new Look { sheet = "leaves", cols = 4, rows = 4, tumble = true, gravity = 260, drag = 2.2f, spin = 160, noise = 120, grow1 = 0.8f, fadeOut = 0.7f });
            Set(Bit.Ice, new Look { sheet = "ice", cols = 4, rows = 4, add = 0.25f, bright = 1.1f, gravity = 1500, spin = 480, grow1 = 0.6f, fadeOut = 0.7f });
            Set(Bit.Splash, new Look { sheet = "splash", cols = 6, rows = 6, film = true, bright = 1.3f, fadeIn = 0, fadeOut = 0.9f });
            Set(Bit.Drop, new Look { sheet = "drops", cols = 4, rows = 4, bright = 1.25f, gravity = 1500, stretch = 0.018f, grow1 = 0.55f, fadeOut = 0.75f, max = 200 });
            Set(Bit.Swirl, new Look { sheet = "swirl", add = 0.85f, spin = 0, grow0 = 0.4f, grow1 = 1.25f, fadeIn = 0.15f, fadeOut = 0.4f });
            Set(Bit.Fire, new Look { sheet = "fire", cols = 8, rows = 8, film = true, add = 0.55f, bright = 1.25f, fadeIn = 0, fadeOut = 0.92f });
            Set(Bit.Impact, new Look { sheet = "impact", cols = 6, rows = 6, film = true, add = 0.45f, bright = 1.5f, spin = 50, fadeIn = 0, fadeOut = 0.85f });
            Set(Bit.Blast, new Look { sheet = "blast", cols = 8, rows = 8, film = true, bright = 1.15f, fadeIn = 0, fadeOut = 0.95f, grow0 = 0.9f, grow1 = 1.1f, max = 40 });
            Set(Bit.Ring, new Look { sheet = "ring", add = 0.9f, grow0 = 0.15f, grow1 = 1.1f, fadeIn = 0, fadeOut = 0.2f });
            Set(Bit.Glow, new Look { sheet = "glow", add = 1, grow0 = 0.7f, grow1 = 1.3f, fadeIn = 0.08f, fadeOut = 0.25f });
            Set(Bit.Streak, new Look { sheet = "glow", add = 1, bright = 1.6f, gravity = 500, drag = 1.6f, noise = 90, stretch = 0.05f, grow1 = 0.3f, max = 300 });
            Set(Bit.Flare, new Look { sheet = "flare", add = 1, bright = 1.3f, drag = 2.5f, spin = 90, grow0 = 0.3f, grow1 = 0.5f, fadeIn = 0.2f, fadeOut = 0.45f, max = 200 });
        }

        readonly ParticleSystem[] systems = new ParticleSystem[Looks.Length];
        ParticleSystem.EmitParams one;

        void Awake()
        {
            var shader = Resources.Load<Shader>("Art/Fx/Particle");
            for (int i = 0; i < Looks.Length; i++) systems[i] = Build((Bit)i, Looks[i], shader);
        }

        ParticleSystem Build(Bit kind, Look look, Shader shader)
        {
            var go = new GameObject(kind.ToString(), typeof(ParticleSystem)); go.transform.SetParent(transform, false);
            var ps = go.GetComponent<ParticleSystem>(); ps.Stop();
            var main = ps.main; main.loop = true; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.Local; main.scalingMode = ParticleSystemScalingMode.Hierarchy; main.maxParticles = look.max; main.startSpeed = 0;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var alpha = ps.colorOverLifetime; alpha.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(look.fadeIn > 0 ? 0 : 1, 0), new GradientAlphaKey(1, look.fadeIn), new GradientAlphaKey(1, look.fadeOut), new GradientAlphaKey(0, 1) });
            alpha.color = fade;
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, look.grow0, 0, 2.6f * (look.grow1 - look.grow0)), new Keyframe(1, look.grow1, 0, 0)));
            if (look.gravity != 0) { var f = ps.forceOverLifetime; f.enabled = true; f.space = ParticleSystemSimulationSpace.Local; f.y = -look.gravity; }
            if (look.drag != 0) { var d = ps.limitVelocityOverLifetime; d.enabled = true; d.limit = 100000; d.drag = look.drag; d.multiplyDragByParticleSize = d.multiplyDragByParticleVelocity = false; }
            if (look.spin != 0) { var r = ps.rotationOverLifetime; r.enabled = true; r.z = new ParticleSystem.MinMaxCurve(-look.spin * Mathf.Deg2Rad, look.spin * Mathf.Deg2Rad); }
            if (look.noise != 0) { var n = ps.noise; n.enabled = true; n.strength = look.noise; n.frequency = 0.006f; n.scrollSpeed = 0.6f; n.octaveCount = 1; n.quality = ParticleSystemNoiseQuality.Medium; }
            if (look.cols > 1)
            {
                var film = ps.textureSheetAnimation; film.enabled = true; film.numTilesX = look.cols; film.numTilesY = look.rows; film.animation = ParticleSystemAnimationType.WholeSheet;
                if (look.film) { film.frameOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, 0.999f)); }
                else { film.startFrame = new ParticleSystem.MinMaxCurve(0, 0.999f); film.frameOverTime = look.tumble ? new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, 0.999f)) : new ParticleSystem.MinMaxCurve(0); }
            }

            var draw = go.GetComponent<ParticleSystemRenderer>();
            draw.sharedMaterial = new Material(shader) { mainTexture = Resources.Load<Texture2D>("Art/Fx/" + look.sheet) };
            draw.sharedMaterial.SetFloat("_Add", look.add); draw.sharedMaterial.SetFloat("_Bright", look.bright);
            draw.minParticleSize = 0; draw.maxParticleSize = 10; draw.sortingOrder = 1 + (int)kind;
            if (look.stretch > 0) { draw.renderMode = ParticleSystemRenderMode.Stretch; draw.velocityScale = look.stretch; draw.lengthScale = 1.2f; }
            ps.Play(); return ps;
        }

        /// <summary>Выпустить одну частицу.</summary>
        public void Emit(Bit kind, Color color, Vector2 at, Vector2 velocity, float size, float life, float angle = 0)
        {
            one.position = at; one.velocity = velocity; one.startColor = color; one.startSize = size; one.startLifetime = life; one.rotation = angle;
            systems[(int)kind].Emit(one, 1);
        }

        void OnDestroy() { foreach (var s in systems) if (s != null) Destroy(s.GetComponent<ParticleSystemRenderer>().sharedMaterial); }

        public static float Turn => Random.Range(0f, 360f);
    }
}
