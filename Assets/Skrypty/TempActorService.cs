using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UObject = UnityEngine.Object;

// Dostosowane do ActorManifest:
// [Serializable]
// public class ActorManifest
// {
//     public int version = 1;
//     public string actorName;
//     public string templateName;
//     public string layoutMode; // "template" | "snapshot"
//     public string portrait;   // "assets/portrait.png"
//     public List<string> pages; // ["assets/sheets/page_001.png", ...]
//     public string notes;
// }

public static class TempActorService
{
    /// <summary>
    /// Zapisz aktora do _GameSaves/TempActors/&lt;Actor&gt;:
    /// - actor.json (manifest w Twoim formacie)
    /// - values.json (słownik wartości, jeśli podasz lub jest w DTO)
    /// - layout.json (layout, jeśli podasz lub jest w DTO)
    /// - assets/portrait.png (jeśli jest)
    /// - assets/sheets/page_XX.png (jeśli savePagesPng==true i runtime.sheetPages != null)
    /// </summary>
    // TempActorService.cs  (fragment)

    public static void SaveActorToTemp(
        ActorRuntime rt,
        ActorDTO dto,
        List<FieldRecord> layout,
        Dictionary<string, string> values,
        bool savePagesPng)
    {
        var actorName = rt?.actorName ?? rt?.gameObject?.name ?? dto?.actorName ?? "Actor";
        // JEDYNE źródło prawdy o nazwie → runtime.name lub dto.actorName
        string finalName = rt ? rt.gameObject.name : (dto?.actorName ?? "Actor");
        var dir = PathConfig.TempActorFolder(actorName);
        Directory.CreateDirectory(dir);

        Debug.Log($"[TempActor] SaveActorToTemp name='{finalName}' dir='{dir}' " +
             $"savePagesPng={savePagesPng} layoutCnt={(layout?.Count ?? 0)} valuesCnt={(values?.Count ?? 0)}");

        var assetsDir = Path.Combine(dir, "assets");
        var sheetsDir = Path.Combine(assetsDir, "sheets");
        Directory.CreateDirectory(assetsDir);
        Directory.CreateDirectory(sheetsDir);

        // 1) manifest wczytaj/stwórz
        var mfPath = Path.Combine(dir, "actor.json");
        var mf = File.Exists(mfPath) ? JsonIO.LoadAbs<ActorManifest>(mfPath) : new ActorManifest();
        if (mf.pages == null) mf.pages = new List<string>();
        mf.actorName = actorName; // sync

        // 2) jeśli zapisujemy PNG stron → NAJPIERW WYCZYŚĆ katalog i listę stron (HARD-REPLACE)
        if (savePagesPng)
        {
            try
            {
                foreach (var f in Directory.GetFiles(sheetsDir, "*.png", SearchOption.TopDirectoryOnly))
                    File.Delete(f);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[TempActor] Cannot clear sheets dir: {ex.Message}");
            }
            mf.pages.Clear();
        }

        // 3) portret — NIE nadpisuj, jeśli SSOT już ma ścieżkę (bridge zarządza plikiem)
        bool ssotHasPortrait = false;
        var gs = GameState.Instance;
        if (gs != null)
        {
            var dtoInStore = gs.FindActorDTOByName(finalName);
            if (dtoInStore != null && !string.IsNullOrWhiteSpace(dtoInStore.portraitPath))
                ssotHasPortrait = true;
        }

        if (!ssotHasPortrait && rt?.portrait)
        {
            var portraitRel = "assets/portrait.png";
            var portraitAbs = Path.Combine(dir, portraitRel);
            TrySaveSpriteToPng(rt.portrait, portraitAbs);
            mf.portrait = portraitRel;
        }
        else
        {
            // Jeśli SSOT wskazuje ścieżkę — odzwierciedl ją w manifescie (bez kopiowania)
            if (mf != null && gs != null)
            {
                var dtoInStore = gs.FindActorDTOByName(finalName);
                if (dtoInStore != null && !string.IsNullOrWhiteSpace(dtoInStore.portraitPath))
                    mf.portrait = dtoInStore.portraitPath.Replace('\\', '/'); // zwykle "assets/portrait.png"
            }
        }

        // 4) strony (tylko jeśli prosimy o zapis PNG)
        if (savePagesPng && (rt?.sheetPages != null) && rt.sheetPages.Length > 0)
        {
            for (int i = 0; i < rt.sheetPages.Length; i++)
            {
                var s = rt.sheetPages[i];
                if (!s) continue;
                var rel = $"assets/sheets/{(string.IsNullOrEmpty(s.name) ? $"page_{i + 1}" : s.name)}.png";
                var abs = Path.Combine(dir, rel);
                TrySaveSpriteToPng(s, abs);
                mf.pages.Add(rel.Replace('\\', '/'));
            }
        }

        // 5) values/layout (bez zmian)
        var valuesPath = Path.Combine(dir, "values.json");
        JsonIO.SaveAbs(valuesPath, values ?? new Dictionary<string, string>());

        var layoutPath = Path.Combine(dir, "layout.json");
        if (layout != null) JsonIO.SaveAbs(layoutPath, layout);

        // 6) manifest
        JsonIO.SaveAbs(mfPath, mf);
        Debug.Log($"[TempActor] Saved → {dir}");
    }

    // ===== helpers =====
    static bool TrySaveSpriteToPng(Sprite sprite, string outFullPath, int ppu = 100)
    {
        if (!sprite || sprite.texture == null)
        {
            Debug.LogWarning("[TempActor] Save PNG failed: null sprite/texture");
            return false;
        }

        var rect = sprite.rect;
        int w = Mathf.RoundToInt(rect.width);
        int h = Mathf.RoundToInt(rect.height);
        if (w <= 0 || h <= 0)
        {
            Debug.LogWarning("[TempActor] Save PNG failed: invalid sprite size");
            return false;
        }

        var prevActive = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        try
        {
            RenderTexture.active = rt;

            GL.PushMatrix();
            // Odwrócony układ Y, żeby uniknąć pionowego flipu po ReadPixels
            GL.LoadPixelMatrix(0, w, h, 0);

            var dst = new Rect(0, 0, w, h);

            // Normalizowane UV dla sub-recta sprita
            var uv = sprite.textureRect;
            var src = new Rect(
                uv.x / sprite.texture.width,
                uv.y / sprite.texture.height,
                uv.width / sprite.texture.width,
                uv.height / sprite.texture.height
            );

            Graphics.DrawTexture(dst, sprite.texture, src, 0, 0, 0, 0);
            GL.PopMatrix();

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply(false, false);

            // --- Gdyby obraz nadal był obrócony o 180°, odkomentuj flipX=true ---
            // FlipTexture(tex, flipX: true, flipY: false);

            var dir = System.IO.Path.GetDirectoryName(outFullPath);
            if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);

            var bytes = tex.EncodeToPNG();
            System.IO.File.WriteAllBytes(outFullPath, bytes);

            UnityEngine.Object.Destroy(tex);

            Debug.Log($"[TempActor] Saved PNG -> {outFullPath}");
            return true;
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[TempActor] Save PNG failed: {ex.Message} ({sprite.name})");
            return false;
        }
        finally
        {
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(rt);
        }
    }




    public static void SaveLayoutToTemp(string actorName, List<FieldRecord> layout)
    {
        if (string.IsNullOrWhiteSpace(actorName) || layout == null) return;
        var dir = PathConfig.TempActorFolder(actorName);
        var file = System.IO.Path.Combine(dir, "layout.json");
        JsonIO.SaveAbs(file, layout);
    }

    public static List<FieldRecord> LoadLayoutFromTemp(string actorName)
    {
        if (string.IsNullOrWhiteSpace(actorName)) return null;
        var dir = PathConfig.TempActorFolder(actorName);
        var file = System.IO.Path.Combine(dir, "layout.json");
        return System.IO.File.Exists(file) ? JsonIO.LoadAbs<List<FieldRecord>>(file) : null;
    }

    public static void SaveValuesToTemp(string actorName, Dictionary<string, string> values)
    {
        if (string.IsNullOrWhiteSpace(actorName) || values == null) return;
        var dir = PathConfig.TempActorFolder(actorName);
        var file = System.IO.Path.Combine(dir, "values.json");
        JsonIO.SaveAbs(file, values);
    }

    public static Dictionary<string, string> LoadValuesFromTemp(string actorName)
    {
        if (string.IsNullOrWhiteSpace(actorName)) return null;
        var dir = PathConfig.TempActorFolder(actorName);
        var file = System.IO.Path.Combine(dir, "values.json");
        return System.IO.File.Exists(file) ? JsonIO.LoadAbs<Dictionary<string, string>>(file) : null;
    }

    /// <summary>
    /// Ładuje strony aktora z TEMP (_GameSaves/TempActors/&lt;actor&gt;/assets/sheets)
    /// wg listy ścieżek w actor.json (manifest.pages). Zwraca tablicę Sprite.
    /// </summary>
    public static Sprite[] LoadPagesFromTemp(string actorName,
                                         out List<string> relativePaths,
                                         out List<Texture2D> createdTextures)
    {
        relativePaths = new List<string>();
        createdTextures = new List<Texture2D>();

        if (string.IsNullOrWhiteSpace(actorName))
            return System.Array.Empty<Sprite>();

        var dir = PathConfig.TempActorFolder(actorName);
        var manifestPath = System.IO.Path.Combine(dir, "actor.json");
        if (!System.IO.File.Exists(manifestPath))
        {
            Debug.Log($"[TempActor] LoadPages: no manifest for '{actorName}'");
            return System.Array.Empty<Sprite>();
        }

        var mf = JsonIO.LoadAbs<ActorManifest>(manifestPath);

        // jeśli manifest.pages puste → przeskanuj katalog /assets/sheets
        List<string> rels = (mf?.pages != null && mf.pages.Count > 0)
            ? new List<string>(mf.pages)
            : ScanSheetsRel(dir); // <- zakładam, że masz tę pomocniczą jak wcześniej

        if (rels.Count == 0)
        {
            Debug.Log($"[TempActor] LoadPages: manifest has no pages for '{actorName}'");
            return System.Array.Empty<Sprite>();
        }

        var outList = new List<Sprite>();
        foreach (var rel in rels)
        {
            if (string.IsNullOrWhiteSpace(rel)) continue;

            var full = System.IO.Path.Combine(dir, rel.Replace('\\', '/'));
            full = PathConfig.NormalizeSlashes(full);

            // wczytaj PNG -> Texture2D -> Sprite
            try
            {
                if (!System.IO.File.Exists(full))
                {
                    Debug.LogWarning($"[TempActor] LoadPages: file not found '{full}'");
                    continue;
                }

                var bytes = System.IO.File.ReadAllBytes(full);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(bytes, markNonReadable: false))
                {
                    Debug.LogWarning($"[TempActor] LoadPages: LoadImage failed '{full}'");
                    UnityEngine.Object.Destroy(tex);
                    continue;
                }

                var sp = Sprite.Create(tex,
                                       new Rect(0, 0, tex.width, tex.height),
                                       new Vector2(0.5f, 0.5f),
                                       100f);
                sp.name = System.IO.Path.GetFileNameWithoutExtension(full);

                outList.Add(sp);
                createdTextures.Add(tex); // zapamiętaj, żeby móc zwolnić na Close
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[TempActor] LoadPages: exception for '{full}': {ex.Message}");
            }
        }

        relativePaths = rels;
        return outList.ToArray();
    }

    /// <summary>
    /// Wygodna wersja bez 'out'.
    /// </summary>
    public static Sprite[] LoadPagesFromTemp(string actorName)
    => LoadPagesFromTemp(actorName, out _, out _);

    // skrót: aktor -> Sprite[] + relatywne ścieżki (ignoruje textures)
    public static Sprite[] LoadPagesFromTemp(string actorName, out List<string> relativePaths)
        => LoadPagesFromTemp(actorName, out relativePaths, out _);

    // Prosty loader z pliku PNG -> Sprite (jeśli nie masz już identycznego helpera w tej klasie)
    static Sprite LoadSpriteFromFile(string fullPath, float ppu = 100f)
    {
        try
        {
            if (!File.Exists(fullPath)) return null;
            var bytes = File.ReadAllBytes(fullPath);

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(bytes, markNonReadable: false)) return null;

            var rect = new Rect(0, 0, tex.width, tex.height);
            var pivot = new Vector2(0.5f, 0.5f);
            var sp = Sprite.Create(tex, rect, pivot, ppu);
            sp.name = Path.GetFileNameWithoutExtension(fullPath);
            return sp;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[TempActor] LoadSpriteFromFile error: {ex.Message} ({fullPath})");
            return null;
        }
    }

    static List<string> ScanSheetsRel(string actorDir)
    {
        var rels = new List<string>();
        var sheetsDir = Path.Combine(actorDir, "assets/sheets");
        if (!Directory.Exists(sheetsDir)) return rels;

        var files = Directory.GetFiles(sheetsDir, "*.png", SearchOption.TopDirectoryOnly);
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);
        foreach (var full in files)
        {
            var rel = full.Replace(actorDir, "").Replace('\\', '/').TrimStart('/');
            if (!rel.StartsWith("assets/")) rel = "assets/" + rel;  // sanity
            rels.Add(rel);
        }
        return rels;
    }

    public static (ActorManifest manifest, Dictionary<string, string> values, List<FieldRecord> layout)
        LoadActorFromTemp(string actorName)
    {
        ActorManifest m; Dictionary<string, string> v; List<FieldRecord> l;
        LoadActorFromTemp(actorName, out m, out v, out l);
        return (m, v, l);
    }

    // wersja z out – jeśli wolisz
    public static void LoadActorFromTemp(
        string actorName,
        out ActorManifest manifest,
        out Dictionary<string, string> values,
        out List<FieldRecord> layout)
    {
        manifest = null;
        values = null;
        layout = null;

        if (string.IsNullOrWhiteSpace(actorName)) return;

        var dir = PathConfig.TempActorFolder(actorName);
        var manifestPath = Path.Combine(dir, "actor.json");
        if (File.Exists(manifestPath)) manifest = JsonIO.LoadAbs<ActorManifest>(manifestPath);

        var valuesPath = Path.Combine(dir, "values.json");
        if (File.Exists(valuesPath)) values = JsonIO.LoadAbs<Dictionary<string, string>>(valuesPath);

        var layoutPath = Path.Combine(dir, "layout.json");
        if (File.Exists(layoutPath)) layout = JsonIO.LoadAbs<List<FieldRecord>>(layoutPath);
    }

    static void FlipTexture(Texture2D tex, bool flipX, bool flipY)
    {
        if (!flipX && !flipY) return;
        var w = tex.width;
        var h = tex.height;
        var pixels = tex.GetPixels();

        System.Func<int, int, int> idx = (x, y) => y * w + x;
        if (flipY)
        {
            for (int y = 0; y < h / 2; y++)
            {
                int yOpp = h - 1 - y;
                for (int x = 0; x < w; x++)
                {
                    var i1 = idx(x, y);
                    var i2 = idx(x, yOpp);
                    var tmp = pixels[i1];
                    pixels[i1] = pixels[i2];
                    pixels[i2] = tmp;
                }
            }
        }
        if (flipX)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w / 2; x++)
                {
                    int xOpp = w - 1 - x;
                    var i1 = idx(x, y);
                    var i2 = idx(xOpp, y);
                    var tmp = pixels[i1];
                    pixels[i1] = pixels[i2];
                    pixels[i2] = tmp;
                }
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, false);
    }

    /// <summary>
    /// Zmień nazwę aktora w _GameSaves/TempActors:
    /// - przenieś folder
    /// - zaktualizuj actor.json (actorName)
    /// Jeżeli docelowy katalog istnieje, zostanie nadpisany.
    /// </summary>
    public static bool RenameTempActorFolder(string oldName, string newName)
    {
        if (string.IsNullOrWhiteSpace(oldName) || string.IsNullOrWhiteSpace(newName))
            return false;

        var oldDir = PathConfig.TempActorFolder(oldName);
        var newDir = PathConfig.TempActorFolder(newName);

        if (!Directory.Exists(oldDir)) return false;
        if (PathConfig.NormalizeSlashes(oldDir) == PathConfig.NormalizeSlashes(newDir)) return true;

        // jeśli docelowy istnieje – usuń (albo zmerguj wg potrzeb)
        if (Directory.Exists(newDir))
            Directory.Delete(newDir, true);

        Directory.Move(oldDir, newDir);

        // patch manifestu
        var mfPath = Path.Combine(newDir, "actor.json");
        var mf = JsonIO.LoadAbs<ActorManifest>(mfPath);
        if (mf != null)
        {
            mf.actorName = newName;
            JsonIO.SaveAbs(mfPath, mf);
        }

        return true;
    }
    public static void RenameTempFolderIfNameChanged(string oldName, string newName)
    {
        if (string.IsNullOrWhiteSpace(oldName) || string.IsNullOrWhiteSpace(newName)) return;
        if (string.Equals(oldName, newName, System.StringComparison.Ordinal)) return;

        var oldDir = PathConfig.TempActorFolder(oldName);
        var newDir = PathConfig.TempActorFolder(newName);

        Debug.Log($"[TempActor] RENAME REQ old='{oldName}' new='{newName}' | oldDir='{oldDir}' newDir='{newDir}' " +
                  $"existsOld={System.IO.Directory.Exists(oldDir)} existsNew={System.IO.Directory.Exists(newDir)}");

        if (!System.IO.Directory.Exists(oldDir)) return;

        if (System.IO.Directory.Exists(newDir))
            System.IO.Directory.Delete(newDir, true); // nadpisujemy

        System.IO.Directory.Move(oldDir, newDir);

        Debug.Log($"[TempActor] RENAME DONE oldDir->newDir");
    }



    public static void DeleteTempActor(string actorName)
    {
        if (string.IsNullOrWhiteSpace(actorName)) return;
        var dir = PathConfig.TempActorFolder(actorName);
        if (System.IO.Directory.Exists(dir))
        {
            try
            {
                System.IO.Directory.Delete(dir, true);
                Debug.Log($"[TempActor] Deleted temp folder: {dir}");
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[TempActor] Delete failed: {ex.Message} ({dir})");
            }
        }
    }
    public static bool SavePortraitFromSprite(string actorName, Sprite sprite)
    {
        if (string.IsNullOrWhiteSpace(actorName) || sprite == null) return false;

        var dir = PathConfig.TempActorFolder(actorName);
        var portraitRel = "assets/portrait.png";
        var portraitAbs = System.IO.Path.Combine(dir, portraitRel).Replace('\\', '/');

        try
        {
            var folder = System.IO.Path.GetDirectoryName(portraitAbs);
            if (!System.IO.Directory.Exists(folder))
                System.IO.Directory.CreateDirectory(folder);

            return TrySaveSpriteToPng(sprite, portraitAbs);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[TempActor] SavePortraitFromSprite failed: {ex.Message}");
            return false;
        }
    }

    public static void DeleteTempFor(string actorName)
    {
        if (string.IsNullOrWhiteSpace(actorName)) return;
        try
        {
            var dir = PathConfig.TempActorFolder(actorName);
            if (System.IO.Directory.Exists(dir))
                System.IO.Directory.Delete(dir, true);
            Debug.Log($"[TempActor] Deleted TEMP folder: {dir}");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[TempActor] DeleteTempFor failed: {e.Message}");
        }
    }

}
