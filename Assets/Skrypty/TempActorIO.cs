using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class TempActorIO
{
    // --- Manifests / JSON ---
    public static ActorManifest LoadManifest(string actorName)
    {
        var path = PathConfig.TempActorManifestFile(actorName);
        return JsonIO.LoadAbs<ActorManifest>(path);
    }

    public static Dictionary<string, string> LoadValues(string actorName)
    {
        var path = PathConfig.TempActorValuesFile(actorName);
        return JsonIO.LoadAbs<Dictionary<string, string>>(path) ?? new Dictionary<string, string>();
    }

    public static List<FieldRecord> LoadLayout(string actorName)
    {
        var path = PathConfig.TempActorLayoutFile(actorName);
        return JsonIO.LoadAbs<List<FieldRecord>>(path) ?? new List<FieldRecord>();
    }

    // --- Sprites from disk (PNG/JPG) ---
    public static Sprite LoadSpriteFromFile(string absPath, Vector2? pivot01 = null, float pixelsPerUnit = 100f)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(absPath) || !File.Exists(absPath)) return null;

            var bytes = File.ReadAllBytes(absPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(bytes)) return null; // wczytaj PNG/JPG
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = Path.GetFileName(absPath);

            var rect = new Rect(0, 0, tex.width, tex.height);
            var pivot = pivot01 ?? new Vector2(0.5f, 0.5f); // <-- to ju¿ Vector2, bez .Value
            var sprite = Sprite.Create(tex, rect, pivot, pixelsPerUnit);
            sprite.name = Path.GetFileNameWithoutExtension(absPath);
            return sprite;
        }
        catch
        {
            return null;
        }
    }


    public static string TempAbsPath(string actorName, string relPath)
    {
        // manifest u¿ywa relatywów typu "assets/portrait.png" lub "assets/sheets/xxx.png"
        var root = PathConfig.TempActorFolder(actorName);
        if (string.IsNullOrWhiteSpace(root)) return null;
        relPath = relPath?.Replace('\\', '/');
        if (string.IsNullOrWhiteSpace(relPath)) return null;
        return Path.Combine(root, relPath).Replace('/', Path.DirectorySeparatorChar);
    }

    public static List<Sprite> LoadPageSpritesFromManifest(string actorName, ActorManifest manifest)
    {
        var list = new List<Sprite>();
        if (manifest == null || manifest.pages == null || manifest.pages.Count == 0) return list;

        foreach (var rel in manifest.pages)
        {
            var abs = TempAbsPath(actorName, rel);
            var s = LoadSpriteFromFile(abs);
            if (s) list.Add(s);
        }
        return list;
    }

    public static Sprite LoadPortraitFromManifest(string actorName, ActorManifest manifest)
    {
        if (manifest == null || string.IsNullOrWhiteSpace(manifest.portrait)) return null;
        var abs = TempAbsPath(actorName, manifest.portrait);
        return LoadSpriteFromFile(abs);
    }
}