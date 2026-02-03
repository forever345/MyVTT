#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public class AutoSpriteImporter : AssetPostprocessor
{
    // Pod jakie œcie¿ki stosowaæ auto-ustawienia:
    static bool IsTargetPath(string path)
    {
        // dopasuj do swoich katalogów
        return path.StartsWith("Assets/Resources/Sheets/")
            || path.StartsWith("Assets/Resources/Portraits/");
    }

    void OnPreprocessTexture()
    {
        if (!IsTargetPath(assetPath)) return;

        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;

        ti.sRGBTexture = true;
        ti.mipmapEnabled = false;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Bilinear;

        // Jakoœæ
        ti.textureCompression = TextureImporterCompression.Uncompressed; // najwy¿sza jakoœæ
        ti.maxTextureSize = 4096; // lub 8192 jeœli potrzebujesz

        // Opcjonalnie: nazwa sprita = nazwa pliku
        ti.spritePixelsPerUnit = 100; // bez znaczenia dla UI, ale ustawmy sensownie
    }
}
#endif