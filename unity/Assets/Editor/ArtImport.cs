using UnityEditor;

namespace Keepers.EditorTools
{
    /// <summary>Картинки из Resources/Art импортируются сразу как спрайты.</summary>
    public sealed class ArtImport : AssetPostprocessor
    {
        /// <summary>Увеличь, когда меняешь правила ниже: Unity заново импортирует все картинки.</summary>
        public override uint GetVersion() => 4;

        /// <summary>Края 9-slice для деталей UI-кита: слева, снизу, справа, сверху.</summary>
        static UnityEngine.Vector4 KitBorder(string n)
        {
            if (n.StartsWith("btn_")) return new UnityEngine.Vector4(32, 30, 32, 30);
            switch (n)
            {
                case "panel_parchment": return new UnityEngine.Vector4(84, 82, 84, 108);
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
        }
    }
}
