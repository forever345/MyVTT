// Assets/Editor/ProjectSnapshot.cs
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.IO;
using System.Linq;

public static class ProjectSnapshot
{
    [MenuItem("Tools/Project/Export Snapshot")]
    public static void Export()
    {
        var docDir = "Assets/_Doc";
        if (!Directory.Exists(docDir)) Directory.CreateDirectory(docDir);
        var path = Path.Combine(docDir, "ProjectSnapshot.md");

        //string Header(string txt) => $"\n# {txt}\n";
        string Sub(string txt) => $"\n## {txt}\n";

        // Scenes
        var scenes = AssetDatabase.FindAssets("t:Scene")
            .Select(AssetDatabase.GUIDToAssetPath)
            .OrderBy(p => p).ToArray();

        // Prefabs
        var prefabs = AssetDatabase.FindAssets("t:Prefab")
            .Select(AssetDatabase.GUIDToAssetPath)
            .OrderBy(p => p).ToArray();

        // Scripts
        var scripts = AssetDatabase.FindAssets("t:Script")
            .Select(AssetDatabase.GUIDToAssetPath)
            .OrderBy(p => p).ToArray();

        // Panels (heurystyka po nazwie)
        var panels = scripts.Where(p => p.EndsWith("PanelController.cs")).ToArray();

        // Œcie¿ki (z UserPrefsStore/PathConfig – nie wywali siê, jeœli nie ma tych klas)
        string charTemplates = "(n/a)";
        string actorSheets = "(n/a)";
        try
        {
            // Upewnij siê, ¿e UserPrefsStore.Load() wywo³ywany jest na starcie gry; w edytorze mo¿emy mieæ pusty stan.
            var prefs = JsonIO.Load<UserPrefs>(PathConfig.UserPrefsFileFullPath) ?? new UserPrefs();

            var templatesAbs = PathConfig.GetAbs(
                prefs.characterTemplatesDir,
                PathConfig.DefaultCharacterTemplatesDirFullPath);

            var actorAbs = PathConfig.GetAbs(
                prefs.actorSheetsDir,
                PathConfig.DefaultActorSheetsDirFullPath);

            // (opcjonalnie zadbaj, by foldery istnia³y)
            PathConfig.EnsureFolder(templatesAbs);
            PathConfig.EnsureFolder(actorAbs);
            charTemplates = templatesAbs;
            actorSheets = actorAbs;
        }
        catch { /* brak klas – pomijamy */ }

        using (var w = new StreamWriter(path, false))
        {
            w.WriteLine("# Project Snapshot");
            w.WriteLine($"Generated: {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            w.WriteLine("\n> Wklej proszê ten plik na czat, ¿ebym mia³ sta³y obraz projektu.");

            w.WriteLine(Sub("Paths"));
            w.WriteLine($"- CharacterTemplatesDir: `{charTemplates}`");
            w.WriteLine($"- ActorSheetsDir: `{actorSheets}`");

            w.WriteLine(Sub("Scenes"));
            foreach (var s in scenes) w.WriteLine($"- {s}");

            w.WriteLine(Sub("Prefabs"));
            foreach (var p in prefabs) w.WriteLine($"- {p}");

            w.WriteLine(Sub("Panels (*PanelController.cs)"));
            foreach (var p in panels) w.WriteLine($"- {p}");

            w.WriteLine(Sub("Scripts"));
            foreach (var s in scripts) w.WriteLine($"- {s}");
        }

        AssetDatabase.Refresh();
        Debug.Log($"[Snapshot] Saved -> {path}");
    }
}
#endif
