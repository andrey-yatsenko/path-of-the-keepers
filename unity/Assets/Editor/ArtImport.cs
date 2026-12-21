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
            ti.mipmapEnabled = !assetPath.Contains("/Bg/");
            ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
