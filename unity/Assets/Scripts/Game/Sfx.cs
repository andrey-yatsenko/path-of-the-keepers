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
        AudioSource src;
        public bool muted;

        void Awake() { src = gameObject.AddComponent<AudioSource>(); src.playOnAwake = false; }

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
            src.pitch = rate * pitch * (1 + Random.Range(-jit, jit));
            src.PlayOneShot(clip, v);
        }
    }
}
