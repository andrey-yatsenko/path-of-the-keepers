using UnityEditor;
using UnityEngine;

namespace Keepers.EditorTools
{
    /// <summary>
    /// Звуки короткие и играют из телефона: моно и среднее качество весят вдвое меньше.
    /// AAC Unity понимает только в браузере: в сборке для телефона такие звуки молча пропадают, поэтому везде, кроме WebGL, — Vorbis.
    /// </summary>
    public sealed class AudioImport : AssetPostprocessor
    {
        /// <summary>Увеличь, когда меняешь правила ниже: Unity заново импортирует все звуки.</summary>
        public override uint GetVersion() => 1;

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/sfx/")) return;
            var importer = (AudioImporter)assetImporter; importer.forceToMono = true;
            var set = importer.defaultSampleSettings; set.loadType = AudioClipLoadType.DecompressOnLoad;
            set.compressionFormat = AudioCompressionFormat.Vorbis; set.quality = 0.6f; importer.defaultSampleSettings = set;
            set.compressionFormat = AudioCompressionFormat.AAC; set.quality = 0.4f; importer.SetOverrideSampleSettings("WebGL", set);
        }
    }
}
