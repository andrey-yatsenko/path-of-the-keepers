using UnityEditor;

namespace Keepers.EditorTools
{
    /// <summary>Картинки из Resources/Art импортируются сразу как спрайты.</summary>
    public sealed class ArtImport : AssetPostprocessor
    {
        /// <summary>Увеличь, когда меняешь правила ниже: Unity заново импортирует все картинки.</summary>
        public override uint GetVersion() => 8;

        /// <summary>Края 9-slice для деталей UI-кита: слева, снизу, справа, сверху.</summary>
        static UnityEngine.Vector4 KitBorder(string n)
        {
            if (n.StartsWith("btn_")) return new UnityEngine.Vector4(32, 30, 32, 30);
            switch (n)
            {
                case "panel_parchment": return new UnityEngine.Vector4(84, 82, 84, 124);
                case "board": return new UnityEngine.Vector4(50, 50, 50, 50);
                case "speech_bubble": return new UnityEngine.Vector4(56, 48, 24, 24);
                default: return UnityEngine.Vector4.zero;
            }
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/Art/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            if (assetPath.Contains("/UI/button")) ti.spriteBorder = UnityEngine.Vector4.one * 60; // кнопки тянутся без искажения углов
            if (assetPath.Contains("/Kit/")) ti.spriteBorder = KitBorder(System.IO.Path.GetFileNameWithoutExtension(assetPath));
            if (assetPath.Contains("/Bg/map_")) ti.maxTextureSize = 4096; // карта шире экрана, ей нужны все точки
            if (assetPath.Contains("/Heroes/")) ti.maxTextureSize = 512;
            ti.mipmapEnabled = false; // уменьшаем картинки меньше чем вдвое, а с mip-уровнями Unity их не сжимает
            ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            // Картины без прозрачности сжимаем вдвое сильнее: это почти весь вес игры.
            ti.textureCompression = assetPath.EndsWith(".jpg") ? TextureImporterCompression.Compressed : TextureImporterCompression.CompressedHQ;
            if (assetPath.EndsWith(".jpg")) { ti.crunchedCompression = true; ti.compressionQuality = 85; }
            // Браузер: ASTC телефон показывает как есть. DXT и BC7 на iPhone приходилось распаковывать в память при каждом запуске.
            bool photo = assetPath.EndsWith(".jpg"), hero = assetPath.Contains("/Heroes/");
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "WebGL", overridden = true, maxTextureSize = hero ? 512 : assetPath.Contains("/Portraits/") ? 256 : 2048,
                // Фон боя притемнён и наполовину закрыт доской, ему хватает самого сильного сжатия.
                format = !photo || hero ? TextureImporterFormat.ASTC_6x6 : assetPath.Contains("/chapter") ? TextureImporterFormat.ASTC_12x12 : TextureImporterFormat.ASTC_8x8, compressionQuality = 100,
            });
        }

        /// <summary>Звуки короткие и играют из телефона: моно и среднее качество весят вдвое меньше.</summary>
        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/sfx/")) return;
            var ai = (AudioImporter)assetImporter; ai.forceToMono = true;
            var set = ai.defaultSampleSettings; set.quality = 0.4f; set.compressionFormat = UnityEngine.AudioCompressionFormat.AAC; ai.defaultSampleSettings = set;
        }
    }
}
