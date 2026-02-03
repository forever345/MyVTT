using System.IO;
using System.Collections.Generic;
using UnityEngine;

public static class ImportActorService
{
    public static bool ImportActorFromFolder(string actorFolderAbs, bool spawnAfterImport)
    {
        if (string.IsNullOrWhiteSpace(actorFolderAbs) || !Directory.Exists(actorFolderAbs)) return false;

        var manifest = JsonIO.LoadAbs<ActorManifest>(Path.Combine(actorFolderAbs, "actor.json"));
        if (manifest == null || string.IsNullOrWhiteSpace(manifest.actorName)) return false;

        string name = manifest.actorName;

        // --- values + layout ---
        var valuesPath = Path.Combine(actorFolderAbs, "values.json");
        var values = JsonIO.LoadDictAbs(valuesPath) ?? new Dictionary<string, string>();

        var layoutPath = Path.Combine(actorFolderAbs, "layout.json");
        var layout = File.Exists(layoutPath)
            ? JsonIO.LoadAbs<List<FieldRecord>>(layoutPath)
            : null; // może być null, jeśli layoutMode=template

        // --- portrait ---
        string portraitAbs = null;
        if (!string.IsNullOrWhiteSpace(manifest.portrait))
            portraitAbs = Path.Combine(actorFolderAbs, manifest.portrait.Replace('\\', '/'));

        // --- pages (PNG) ---
        Sprite[] pages = null;
        if (manifest.pages != null && manifest.pages.Count > 0)
        {
            var list = new List<Sprite>();
            foreach (var rel in manifest.pages)
            {
                var abs = Path.Combine(actorFolderAbs, rel.Replace('\\', '/'));
                var sp = LoadSpriteAbs(abs);
                if (sp) list.Add(sp);
            }
            pages = list.ToArray();
        }

        // --- GameState / Registry ---
        var gs = GameState.Instance;
        if (gs == null) return false;

#if UNITY_2022_3_OR_NEWER
        var reg = UnityEngine.Object.FindFirstObjectByType<ActorsRegistry>();
#else
        var reg = UnityEngine.Object.FindObjectOfType<ActorsRegistry>();
#endif
        string finalName = reg ? reg.EnsureUniqueName(name) : name;

        // (A) Zmapuj kluczowe pola z values do liczb (jeśli są)
        int parsedHp = GetInt(values, "HP", defaultValue: -1);
        int parsedHpMax = GetInt(values, "MaxHP", defaultValue: -1);
        int parsedInit = GetInt(values, "Initiative", defaultValue: -1);

        // (B) Utrwal DTO
        gs.TouchActorDTO(finalName, dto =>
        {
            dto.actorName = finalName;
            dto.portraitPath = portraitAbs;
            dto.sheetValues = values;              // raw values do UI
            dto.sheetLayoutRecords = layout;       // może być null
            dto.portrait = LoadSpriteAbs(portraitAbs);
            dto.sheetPages = pages;
            dto.sheetResourceFolder = null;        // nie Resources

            // — hp / hpMax / initiative: jeśli są w values → wstaw do DTO
            if (parsedHp >= 0) dto.hp = parsedHp;
            if (parsedHpMax >= 0) dto.hpMax = Mathf.Max(1, parsedHpMax);
            if (parsedInit >= 0) dto.initiative = parsedInit;
        });

        gs.SaveSession();

        // (C) Spawn (opcjonalnie) z sensownymi fallbackami:
        if (spawnAfterImport && reg != null)
        {
            // fallback z DTO jeśli nie było w values
            var dto = gs.FindActorDTOByName(finalName);

            int hpToUse = parsedHp >= 0 ? parsedHp : (dto != null ? dto.hp : 0);
            int hpMaxToUse = parsedHpMax >= 0 ? parsedHpMax : (dto != null ? dto.hpMax : 1);
            hpMaxToUse = Mathf.Max(1, hpMaxToUse);
            hpToUse = Mathf.Clamp(hpToUse, 0, hpMaxToUse);

            var rt = reg.SpawnActor(finalName, hp: hpToUse, hpMax: hpMaxToUse, portrait: LoadSpriteAbs(portraitAbs));
            if (rt != null)
            {
                // wstrzyknij strony
                rt.sheetPages = pages;
                rt.sheetResourceFolder = null;

                // dopisz liczby także przez refleksję (gdy runtime ma własne pola/propy)
                ApplyInt(rt, "hp", "HP", hpToUse);
                ApplyInt(rt, "hpMax", "HPMax", hpMaxToUse);

                // Initiative → pasek inicjatywy: z values lub z DTO
                int initToUse = parsedInit >= 0 ? parsedInit : (dto != null ? dto.initiative : 0);
#if UNITY_2022_3_OR_NEWER
                var initBar = UnityEngine.Object.FindFirstObjectByType<InitiativeBarController>(UnityEngine.FindObjectsInactive.Include);
#else
                var initBar = UnityEngine.Object.FindObjectOfType<InitiativeBarController>();
#endif
                if (initBar)
                    initBar.AddOrUpdate(new InitiativeBarController.Entry(finalName, initToUse));
            }

            UIRefresh.RefreshBars();
        }

        return true;
    }

    static Sprite LoadSpriteAbs(string abs)
    {
        if (string.IsNullOrWhiteSpace(abs) || !File.Exists(abs)) return null;
        try
        {
            var bytes = File.ReadAllBytes(abs);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(bytes)) return null;
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }
        catch { return null; }
    }

    static bool TryParseInt(Dictionary<string, string> dict, string key, out int val)
    {
        val = 0;
        return dict != null && dict.TryGetValue(key, out var s) && int.TryParse(s, out val);
    }

    static int GetInt(Dictionary<string, string> dict, string key, int defaultValue = 0)
    {
        if (dict != null && dict.TryGetValue(key, out var s) && int.TryParse(s, out var v))
            return v;
        return defaultValue;
    }

    static void ApplyInt(object target, string fieldName, string propName, int value)
    {
        if (target == null) return;
        var t = target.GetType();

        var f = t.GetField(fieldName) ?? t.GetField("_" + fieldName);
        if (f != null && f.FieldType == typeof(int))
        {
            f.SetValue(target, value);
            return;
        }

        var p = t.GetProperty(fieldName) ?? t.GetProperty(propName);
        if (p != null && p.PropertyType == typeof(int) && p.CanWrite)
        {
            p.SetValue(target, value, null);
        }
    }
}
