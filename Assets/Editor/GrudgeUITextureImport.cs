using UnityEditor;

// GRUDGE - Import settings for the main screen's art in Assets/Resources/UI/.
// Keeps icons sharp and un-resized (no mipmaps, no power-of-two scaling, no compression
// artefacts on thin lines). The marigold toran tile repeats; everything else clamps.
public class GrudgeUITextureImport : AssetPostprocessor
{
    const string Folder = "Assets/Resources/UI/";

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Default;
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = false;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.filterMode = UnityEngine.FilterMode.Bilinear;
        ti.wrapMode = assetPath.Contains("toran_tile") ? UnityEngine.TextureWrapMode.Repeat : UnityEngine.TextureWrapMode.Clamp;
        ti.maxTextureSize = 2048;
    }
}
