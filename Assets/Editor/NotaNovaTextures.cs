using UnityEditor;

// Keep the exported UI layers pixel-exact
class NotaNovaTextures : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Contains("Resources/NotaNova/")) return;
        var t = (TextureImporter)assetImporter;
        t.npotScale = TextureImporterNPOTScale.None;
        t.textureCompression = TextureImporterCompression.Uncompressed;
        t.mipmapEnabled = false;
        // the animation frames are compressed to keep memory reasonable
        if (assetPath.Contains("/anim/")) t.textureCompression = TextureImporterCompression.CompressedHQ;
        if (assetPath.Contains("/cursor/"))
        {
            // Cursor.SetCursor needs a readable, uncompressed cursor texture
            t.textureType = TextureImporterType.Cursor;
            t.isReadable = true;
            t.alphaIsTransparency = true;
        }
        t.wrapMode = UnityEngine.TextureWrapMode.Clamp;
    }
}
