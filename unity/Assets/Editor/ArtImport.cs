using UnityEditor;

namespace Keepers.EditorTools
{
    /// <summary>Картинки из Resources/Art импортируются сразу как спрайты.</summary>
    public sealed class ArtImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/Art/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            if (assetPath.Contains("/UI/button")) ti.spriteBorder = UnityEngine.Vector4.one * 60; // кнопки тянутся без искажения углов
            ti.mipmapEnabled = !assetPath.Contains("/Bg/");
            ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
