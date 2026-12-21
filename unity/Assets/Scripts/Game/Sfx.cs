using System.Collections.Generic;
using Keepers.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Keepers.Game
{
    /// <summary>Звуки по таблице DATA.sfx (событие → файл, громкость, разброс высоты), файлы в Resources/sfx.</summary>
    public sealed class Sfx : MonoBehaviour
    {
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly AudioSource[] pool = new AudioSource[8]; // у каждого звука своя высота, поэтому источников несколько
        int next;
        public bool muted;

        const string MuteKey = "keepers.muted";
        public void SetMuted(bool on) { muted = on; PlayerPrefs.SetInt(MuteKey, on ? 1 : 0); PlayerPrefs.Save(); }

        void Awake() { muted = PlayerPrefs.GetInt(MuteKey, 0) == 1; for (int i = 0; i < pool.Length; i++) { pool[i] = gameObject.AddComponent<AudioSource>(); pool[i].playOnAwake = false; } }

        /// <summary>В браузере звук распаковывается не сразу: готовим все заранее, чтобы первый не пропал.</summary>
        public void Prepare()
        {
            if (clips.Count > 0 || Db.D?.Raw?["sfx"] is not JObject o) return;
            foreach (var p in o.Properties()) foreach (var f in p.Value["f"] is JArray a ? a : new JArray(p.Value["f"])) { var c = Clip((string)f); if (c != null) c.LoadAudioData(); }
        }

        AudioClip Clip(string file)
        {
            if (!clips.TryGetValue(file, out var c)) clips[file] = c = Resources.Load<AudioClip>("sfx/" + file);
            return c;
        }

        /// <summary>pitch — множитель высоты (например, выше с каждым каскадом).</summary>
        public void Play(string ev, float pitch = 1f)
        {
            if (muted || Db.D?.Raw?["sfx"]?[ev] is not JObject e) return;
            var f = e["f"];
            string file = f is JArray arr ? (string)arr[Random.Range(0, arr.Count)] : (string)f;
            var clip = Clip(file); if (clip == null) return;
            float v = e["v"] != null ? (float)e["v"] : 0.6f;
            float rate = e["rate"] != null ? (float)e["rate"] : 1f;
            float jit = e["jit"] != null ? (float)e["jit"] : 0f;
            var src = pool[next = (next + 1) % pool.Length];
            src.pitch = rate * pitch * (1 + Random.Range(-jit, jit));
            src.PlayOneShot(clip, v);
        }
    }
}
