// Assets/Skrypty/ExportActorService.cs
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

public static class ExportActorService
{
    // Strażnik re-entrancy (jeden export danego aktora naraz)
    static readonly HashSet<string> _exportsInProgress = new HashSet<string>();

    // Opis 1 rekordu layoutu (dopasowany do FieldRecord)
    static string DescribeFieldRecord(FieldRecord fr)
    {
        if (fr == null) return "<null>";
        string pos = $"pos=({fr.anchoredPosition.x:F1},{fr.anchoredPosition.y:F1})";
        string size = $"size=({fr.sizeDelta.x:F1},{fr.sizeDelta.y:F1})";
        string anchors = $"anchor=({fr.anchorMin.x:F2},{fr.anchorMin.y:F2})-({fr.anchorMax.x:F2},{fr.anchorMax.y:F2})";
        string pivot = $"pivot=({fr.pivot.x:F2},{fr.pivot.y:F2})";
        string extra = $"fs={fr.fontSize}, inter={fr.interactable}, ro={fr.readOnly}, wrap={fr.textWrappingMode}, mat={fr.materialName}";
        return $"id='{fr.id}', type='{fr.type}', page={fr.pageIndex}, {pos}, {size}, {anchors}, {pivot}, {extra}";
    }

    // Dla kompatybilności (stare wywołania)
    public static bool ExportActor(string actorName, SheetOverlayController openOverlay = null)
        => ExportActor(actorName, useSnapshotLayout: true, openOverlay: openOverlay, templateName: null);

    /// <summary>
    /// Eksportuje aktora do: _GameSaves/Sheets/&lt;ActorName&gt;/
    /// Zapisuje: actor.json, values.json (+ opcjonalnie layout.json) oraz assets/(portrait, sheets)
    /// </summary>
    public static bool ExportActor(
        string actorName,
        bool useSnapshotLayout,
        SheetOverlayController openOverlay = null,
        string templateName = null
    )
    {
        if (string.IsNullOrWhiteSpace(actorName))
        {
            Debug.LogWarning("[ExportActor] Brak nazwy aktora.");
            return false;
        }

        lock (_exportsInProgress)
        {
            if (_exportsInProgress.Contains(actorName))
            {
                Debug.LogWarning($"[ExportActor] Export already running for '{actorName}'. Skipping.");
                return false;
            }
            _exportsInProgress.Add(actorName);
        }

        try
        {
            // 0) Prefsy z pliku (z okna Settings)
            var prefs = JsonIO.Load<UserPrefs>(PathConfig.UserPrefsFileFullPath) ?? new UserPrefs();

            // 1) DTO z GameState (jeśli istnieje)
            ActorDTO dto = null;
            var gs = GameState.Instance;
            if (gs != null) dto = gs.FindActorDTOByName(actorName);

            // 2) Runtime z Registry – fallback na wypadek braku DTO
#if UNITY_2022_3_OR_NEWER
            var registry = UnityEngine.Object.FindFirstObjectByType<ActorsRegistry>();
#else
            var registry = UnityEngine.Object.FindObjectOfType<ActorsRegistry>();
#endif
            var runtime = registry ? registry.FindByName(actorName) : null;

            // ===== 3) VALUES – zbierz (overlay/dto/runtime/defaulty), a potem "upsert" rdzeniowych kluczy =====
            var values = SheetValuesUtil.CollectValues(
                runtime: runtime,
                dto: dto,
                overlay: openOverlay,
                defaultHp: 10,
                defaultHpMax: 10,
                defaultInitiative: 0
            );

            EnsureCoreKeys(values, actorName, dto, runtime);

            Debug.Log($"[ExportActor] Values merged: {values.Count}");
            if (values.Count > 0)
            {
                int shown = 0;
                foreach (var kv in values)
                {
                    Debug.Log($"[ExportActor]   {kv.Key} = {kv.Value}");
                    if (++shown >= 5) { Debug.Log("[ExportActor]   ..."); break; }
                }
            }

            // 4) Strony (pages) – runtime -> dto
            Sprite[] pages = null;
            if (runtime != null)
                pages = SheetUtils.GetPages(runtime.sheetPages, runtime.sheetResourceFolder);
            if ((pages == null || pages.Length == 0) && dto != null)
                pages = SheetUtils.GetPages(dto.sheetPages, dto.sheetResourceFolder);

            // 5) Portret – runtime -> dto -> (opcjonalnie) ścieżka do pliku
            Sprite portraitSprite = (runtime && runtime.portrait) ? runtime.portrait : (dto != null ? dto.portrait : null);
            string portraitPathFromDto = (dto != null) ? dto.portraitPath : null;

            // ===== 6) LAYOUT snapshot (overlay > dto), tylko gdy useSnapshotLayout =====
            List<FieldRecord> snapshot = null;
            string layoutSource = "none";

            if (useSnapshotLayout)
            {
                if (openOverlay != null && openOverlay.gameObject.activeInHierarchy)
                {
                    try
                    {
                        snapshot = openOverlay.GetFieldRecords();
                        layoutSource = "overlay";
                        Debug.Log($"[ExportActor] Layout from OVERLAY: {(snapshot != null ? snapshot.Count : 0)} fields");
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[ExportActor] Overlay.GetFieldRecords() failed: {e.Message}");
                    }
                }

                if ((snapshot == null || snapshot.Count == 0) && dto != null && dto.sheetLayoutRecords != null)
                {
                    snapshot = dto.sheetLayoutRecords;
                    layoutSource = "dto";
                    Debug.Log($"[ExportActor] Layout from DTO: {(snapshot != null ? snapshot.Count : 0)} fields");
                }
            }
            else
            {
                Debug.Log("[ExportActor] useSnapshotLayout = false (layoutMode: template)");
            }

            // 7) Ścieżki docelowe + foldery
            string actorFolder = PathConfig.ActorFolder(prefs, actorName);
            string assetsFolder = PathConfig.ActorAssetsFolder(prefs, actorName);
            string sheetsFolder = PathConfig.ActorSheetsAssetsFolder(prefs, actorName);
            PathConfig.EnsureFolder(actorFolder);
            PathConfig.EnsureFolder(assetsFolder);
            PathConfig.EnsureFolder(sheetsFolder);

            // 8) Portret → assets/portrait.png
            string portraitAbs = PathConfig.ActorPortraitFile(prefs, actorName);
            string portraitRel = MakeRelToActorFolder(prefs, actorName, portraitAbs);
            bool hasPortrait = false;

            if (portraitSprite != null)
            {
                hasPortrait = SaveSpriteAsPng_Robust(portraitSprite, portraitAbs);
            }
            else if (!string.IsNullOrWhiteSpace(portraitPathFromDto) && File.Exists(portraitPathFromDto))
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(portraitAbs));
                    File.Copy(portraitPathFromDto, portraitAbs, overwrite: true);
                    hasPortrait = true;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[ExportActor] Copy portrait failed: {e.Message}");
                }
            }

            // 9) Strony (PNG) → assets/sheets
            var pageRelList = new List<string>();
            if (pages != null && pages.Length > 0)
            {
                for (int i = 0; i < pages.Length; i++)
                {
                    var abs = PathConfig.ActorPagePngFile(prefs, actorName, i + 1);
                    if (SaveSpriteAsPng_Robust(pages[i], abs))
                        pageRelList.Add(MakeRelToActorFolder(prefs, actorName, abs));
                }
            }

#if UNITY_EDITOR
            Debug.Log($"[ExportActor] Saved pages: {pageRelList.Count}");
#endif

            // 10) values.json
            var valuesPath = PathConfig.ActorValuesFile(prefs, actorName);
            JsonIO.SaveDictAbs(valuesPath, values);
            Debug.Log($"[ExportActor] Saved values.json → {valuesPath} (count={values.Count})");

            // 11) layout.json (tylko gdy snapshot)
            string layoutMode = "template";
            if (useSnapshotLayout && snapshot != null && snapshot.Count > 0)
            {
                // podgląd max 3 rekordów layoutu (diagnostyka)
                int preview = Mathf.Min(3, snapshot.Count);
                for (int i = 0; i < preview; i++)
                    Debug.Log($"[ExportActor][layout-preview #{i}] {DescribeFieldRecord(snapshot[i])}");

                var layoutPath = PathConfig.ActorLayoutFile(prefs, actorName);
                JsonIO.SaveAbs(layoutPath, snapshot);
                layoutMode = "snapshot";
                Debug.Log($"[ExportActor] Saved layout.json → {layoutPath} (count={snapshot.Count}, source={layoutSource})");
            }
            else
            {
                Debug.Log($"[ExportActor] No snapshot layout saved. (useSnapshotLayout={useSnapshotLayout}, source={layoutSource})");
            }

            // 12) actor.json (manifest) — zapis 1x
            var manifest = new ActorManifest
            {
                version = 1,
                actorName = actorName,
                templateName = layoutMode == "template" ? (templateName ?? (dto != null ? dto.actorName : null)) : null,
                layoutMode = layoutMode,
                portrait = hasPortrait ? portraitRel : null,
                pages = pageRelList,
                notes = ""
            };

            var manifestPath = PathConfig.ActorManifestFile(prefs, actorName);
            JsonIO.SaveAbs(manifestPath, manifest);
            Debug.Log($"[ExportActor] Saved actor.json → {manifestPath}");

            Debug.Log($"[ExportActor] OK: '{actorName}' → {actorFolder} (values:merged, layoutMode:{layoutMode})");
            return true;
        }
        finally
        {
            lock (_exportsInProgress) _exportsInProgress.Remove(actorName);
        }
    }

    // ===== Helpers =====

    static void UpsertInt(Dictionary<string, string> d, string key, int val)
    {
        if (d == null) return;
        d[key] = val.ToString();
    }

    static void EnsureCoreKeys(Dictionary<string, string> values, string actorName, ActorDTO dto, ActorRuntime runtime)
    {
        if (values == null) return;

        // Name
        if (!values.ContainsKey("Name")) values["Name"] = actorName;

        // HP/MaxHP – preferuj DTO, potem runtime refleksją
        int hp = dto != null ? dto.hp : 0;
        int hpMax = dto != null ? dto.hpMax : 1;

        if (hp == 0 || hpMax <= 1)
        {
            if (runtime != null)
            {
                try
                {
                    var t = runtime.GetType();
                    var fHp = t.GetField("hp") ?? t.GetField("_hp");
                    var pHp = t.GetProperty("hp") ?? t.GetProperty("HP");
                    var fMx = t.GetField("hpMax") ?? t.GetField("_hpMax");
                    var pMx = t.GetProperty("hpMax") ?? t.GetProperty("HPMax");
                    if (fHp != null) hp = (int)fHp.GetValue(runtime); else if (pHp != null) hp = (int)pHp.GetValue(runtime, null);
                    if (fMx != null) hpMax = (int)fMx.GetValue(runtime); else if (pMx != null) hpMax = (int)pMx.GetValue(runtime, null);
                }
                catch { /* ignore */ }
            }
        }

        hpMax = Mathf.Max(1, hpMax);
        hp = Mathf.Clamp(hp, 0, hpMax);

        UpsertInt(values, "HP", hp);
        UpsertInt(values, "MaxHP", hpMax);

        // Initiative – kanonicznie z DTO; (opcjonalnie) dopisz inne źródła, jeśli kiedyś dodasz
        int init = dto != null ? dto.initiative : 0;
        UpsertInt(values, "Initiative", init);
    }

    static bool SaveSpriteAsPng(Sprite sprite, string pathAbs)
    {
        if (!sprite) return false;
        try
        {
            var tex = ExtractReadable(sprite);
            if (!tex) return false;

            var png = tex.EncodeToPNG();
            var dir = Path.GetDirectoryName(pathAbs);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllBytes(pathAbs, png);
            UnityEngine.Object.Destroy(tex);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[ExportActor] SaveSpriteAsPng failed: {e.Message}");
            return false;
        }
    }

    static Texture2D ExtractReadable(Sprite s)
    {
        if (!s || s.texture == null) return null;
        try
        {
            var r = s.rect;
            var src = s.texture;
            var outTex = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false);
            var pixels = src.GetPixels((int)r.x, (int)r.y, (int)r.width, (int)r.height);
            outTex.SetPixels(pixels);
            outTex.Apply(false, false);
            return outTex;
        }
        catch
        {
            return null;
        }
    }

    static string MakeRelToActorFolder(UserPrefs prefs, string actorName, string abs)
    {
        var root = PathConfig.ActorFolder(prefs, actorName);
        try
        {
            var rel = Path.GetRelativePath(root, abs);
            return rel.Replace('\\', '/');
        }
        catch { return abs; }
    }

    static bool SaveSpriteAsPng_Robust(Sprite sprite, string pathAbs)
    {
        if (!sprite) return false;

        try
        {
            var srcTex = sprite.texture;
            if (!srcTex) return false;

            int fullW = srcTex.width;
            int fullH = srcTex.height;

            var rtFull = RenderTexture.GetTemporary(fullW, fullH, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(srcTex, rtFull);

            var prev = RenderTexture.active;
            RenderTexture.active = rtFull;

            var fullReadable = new Texture2D(fullW, fullH, TextureFormat.RGBA32, false);
            fullReadable.ReadPixels(new Rect(0, 0, fullW, fullH), 0, 0);
            fullReadable.Apply(false, false);

            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rtFull);

            var r = sprite.rect;
            Texture2D finalTex;
            if ((int)r.width == fullW && (int)r.height == fullH)
            {
                finalTex = fullReadable;
            }
            else
            {
                finalTex = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false);
                var pixels = fullReadable.GetPixels((int)r.x, (int)r.y, (int)r.width, (int)r.height);
                finalTex.SetPixels(pixels);
                finalTex.Apply(false, false);
                UnityEngine.Object.Destroy(fullReadable);
            }

            var dir = Path.GetDirectoryName(pathAbs);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var png = finalTex.EncodeToPNG();
            File.WriteAllBytes(pathAbs, png);

            UnityEngine.Object.Destroy(finalTex);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[ExportActor] SaveSpriteAsPng_Robust failed: {e.Message}");
            RenderTexture.active = null;
            return false;
        }
    }
}
