using System.Collections;
using Keepers.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace Keepers.Game
{
    /// <summary>
    /// Фоновая музыка: одна тема плавно сменяет другую. Файлы лежат в StreamingAssets/music и догружаются,
    /// когда нужны, поэтому игру не задерживают. Громкость и длина круга — в таблице DATA.music.
    /// </summary>
    public sealed class Music : MonoBehaviour
    {
        const float FadeIn = 1.6f, FadeOut = 0.9f;
        const string MuteKey = "keepers.music.muted";

        sealed class Voice { public AudioSource src; public string track; public float target; }

        // Прежний круг дозвучивает хвостом, пока новый уже играет; ещё два голоса — для смены темы.
        readonly Voice[] voices = new Voice[4];
        Voice lead; string wanted; float loop;

        public bool Muted { get; private set; }

        void Awake()
        {
            Muted = PlayerPrefs.GetInt(MuteKey, 0) == 1;
            for (int i = 0; i < voices.Length; i++)
            {
                var src = gameObject.AddComponent<AudioSource>(); src.playOnAwake = false; src.volume = 0; src.priority = 0;
                voices[i] = new Voice { src = src };
            }
        }

        void OnEnable() => AudioSettings.OnAudioConfigurationChanged += Resume;
        void OnDisable() => AudioSettings.OnAudioConfigurationChanged -= Resume;
        void OnApplicationFocus(bool focus) { if (focus) Resume(false); }

        /// <summary>Звонок или смена наушников останавливают звук: продолжаем тему.</summary>
        void Resume(bool deviceChanged) { if (lead != null && !lead.src.isPlaying) lead.src.Play(); }

        public void SetMuted(bool on)
        {
            Muted = on; PlayerPrefs.SetInt(MuteKey, on ? 1 : 0); PlayerPrefs.Save();
            string track = wanted; wanted = null; Play(null); Play(track);
        }

        /// <summary>Какая тема должна звучать; null — тишина. Повторный вызов с той же темой ничего не меняет.</summary>
        public void Play(string track)
        {
            if (track == wanted) return;
            wanted = track; lead = null;
            foreach (var v in voices) v.target = 0;
            if (track != null && !Muted) StartCoroutine(Load(track));
        }

        static string Url(string track)
        {
            string path = $"{Application.streamingAssetsPath}/music/{track}.mp3";
            return path.Contains("://") ? path : "file://" + path;
        }

        IEnumerator Load(string track)
        {
            if (Db.D.Raw["music"]?[track] is not JObject info) yield break;
            using var web = UnityWebRequestMultimedia.GetAudioClip(Url(track), AudioType.MPEG);
#if !UNITY_WEBGL
            ((DownloadHandlerAudioClip)web.downloadHandler).compressed = true; // не распаковываем минуту музыки в память
#endif
            yield return web.SendWebRequest();
            if (web.result != UnityWebRequest.Result.Success) { Debug.LogWarning($"Музыка {track}: {web.error}"); yield break; }
            var clip = DownloadHandlerAudioClip.GetContent(web);
            if (wanted != track || Muted || lead != null) { Destroy(clip); yield break; } // пока грузили, тема сменилась
            loop = (float)info["loop"];
            Begin(clip, track, (float)info["v"], 0);
        }

        void Begin(AudioClip clip, string track, float volume, float from)
        {
            var v = Free(); if (v == null) return;
            v.track = track; v.target = volume; v.src.clip = clip; v.src.volume = from; v.src.Play(); lead = v;
        }

        Voice Free() { foreach (var v in voices) if (v.track == null) return v; return null; }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            foreach (var v in voices)
            {
                if (v.track == null) continue;
                float speed = v.target > 0 ? 1 / FadeIn : 1 / FadeOut;
                v.src.volume = Mathf.MoveTowards(v.src.volume, v.target, dt * speed);
                if (v != lead && (v.src.volume <= 0 || !v.src.isPlaying)) Release(v);
            }
            // Новый круг начинается поверх затихающего хвоста прежнего, поэтому шва не слышно.
            if (lead != null && lead.src.time >= loop) Begin(lead.src.clip, lead.track, lead.target, lead.src.volume);
        }

        void Release(Voice v)
        {
            var clip = v.src.clip; v.src.Stop(); v.src.clip = null; v.track = null;
            foreach (var other in voices) if (other.src.clip == clip) return;
            Destroy(clip);
        }
    }
}
