using UnityEditor;

namespace Keepers.EditorTools
{
    /// <summary>Картинки из Resources/Art импортируются сразу как спрайты.</summary>
    public sealed class ArtImport : AssetPostprocessor
    {
        /// <summary>Увеличь, когда меняешь правила ниже: Unity заново импортирует все картинки.</summary>
        public override uint GetVersion() => 10;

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

        /// <summary>Портрет или фигура со сцены боя: таких картинок больше всего, поэтому их сжимаем сильнее деталей кита.</summary>
        bool Character => assetPath.Contains("/Portraits/") || assetPath.Contains("/Foes/") || assetPath.Contains("/Heroes/");

        /// <summary>Чем меньше деталей видно в игре, тем сильнее сжатие: картинки — почти весь вес страницы.</summary>
        TextureImporterFormat WebFormat(bool photo)
        {
            if (Character) return TextureImporterFormat.ASTC_8x8;
            if (!photo) return TextureImporterFormat.ASTC_6x6;
            if (assetPath.Contains("/Bg/chapter")) return TextureImporterFormat.ASTC_12x12; // фон боя притемнён и наполовину закрыт доской
            return assetPath.Contains("/Bg/map_") ? TextureImporterFormat.ASTC_10x10 : TextureImporterFormat.ASTC_8x8;
        }

        /// <summary>
        /// iPhone: те же правила, но мягче, чем в браузере: приложение не качают перед каждым запуском. Мелкие детали кита — почти без потерь,
        /// потому что на них смотрят в упор и весят они мало.
        /// </summary>
        TextureImporterFormat PhoneFormat(bool photo)
        {
            if (assetPath.Contains("/Bg/")) return TextureImporterFormat.ASTC_8x8;
            if (photo || Character) return TextureImporterFormat.ASTC_6x6;
            return assetPath.Contains("/Fx/") ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_4x4;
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
            ti.mipmapEnabled = false; // уменьшаем картинки меньше чем вдвое, а с mip-уровнями Unity их не сжимает
            ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            // Картины без прозрачности сжимаем вдвое сильнее: это почти весь вес игры.
            ti.textureCompression = assetPath.EndsWith(".jpg") ? TextureImporterCompression.Compressed : TextureImporterCompression.CompressedHQ;
            if (assetPath.EndsWith(".jpg")) { ti.crunchedCompression = true; ti.compressionQuality = 85; }
            // Браузер: ASTC телефон показывает как есть. DXT и BC7 на iPhone приходилось распаковывать в память при каждом запуске.
            bool photo = assetPath.EndsWith(".jpg");
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "WebGL", overridden = true, maxTextureSize = 2048,
                format = WebFormat(photo), compressionQuality = 100,
            });
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "iPhone", overridden = true, maxTextureSize = 4096,
                format = PhoneFormat(photo), compressionQuality = 100,
            });
        }
    }
}
