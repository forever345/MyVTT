using System.IO;
using UnityEngine;

public static class PathConfig
{
    // =========================
    // BAZA / ROOTY
    // =========================

    /// <summary>
    /// Root projektu (folder nadrzędny względem Assets).
    /// </summary>
    public static string ProjectRootFullPath
    {
        get
        {
            var assets = Application.dataPath;                 // .../MyProject/Assets
            try { return Directory.GetParent(assets).FullName; }
            catch { return assets; }
        }
    }

    /// <summary>
    /// Główny katalog zapisów w projekcie (żeby nie śmiecić w AppData).
    /// </summary>
    public static string SavesRootFullPath => Path.Combine(ProjectRootFullPath, "_GameSaves");

    /// <summary>
    /// Alias zgodny ze starszym kodem.
    /// </summary>
    public static string ProjectSavesRoot => SavesRootFullPath;

    // =========================
    // DOMYŚLNE LOKACJE / PLIKI
    // =========================

    public static string UserPrefsFileFullPath => Path.Combine(SavesRootFullPath, "UserPrefs.json");

    /// <summary>
    /// Domyślny katalog szablonów (template'ów) kart postaci.
    /// </summary>
    public static string DefaultCharacterTemplatesDirFullPath => Path.Combine(SavesRootFullPath, "CharacterTemplates");

    /// <summary>
    /// Domyślny katalog danych aktorów (runtime wartości + snapshoty).
    /// U Ciebie wcześniej był "Sheets" – zostawiamy nazwę, żeby nic nie pękło.
    /// </summary>
    public static string DefaultActorSheetsDirFullPath => Path.Combine(SavesRootFullPath, "Sheets");

    // === TEMP ACTORS ===
    public static string DefaultTempActorsDirFullPath => Path.Combine(SavesRootFullPath, "TempActors");
    // =========================
    // UTILS (foldery/ścieżki)
    // =========================

    /// <summary>
    /// Jeśli userPath jest niepuste → zwróć absolutną ścieżkę (rozwiąż względną względem projektu).
    /// W przeciwnym razie zwróć fallback (i upewnij się, że folder istnieje).
    /// </summary>
    public static string GetAbs(string userPath, string fallbackAbs)
    {
        if (string.IsNullOrWhiteSpace(userPath))
            return EnsureFolder(fallbackAbs);

        // Absolutna?
        if (Path.IsPathRooted(userPath))
            return EnsureFolder(userPath);

        // Relatywna względem katalogu projektu:
        var abs = Path.Combine(ProjectRootFullPath, userPath.Replace('/', Path.DirectorySeparatorChar));
        return EnsureFolder(abs);
    }

    /// <summary>
    /// Upewnia się, że folder istnieje i zwraca jego ścieżkę.
    /// </summary>
    public static string EnsureFolder(string absPath)
    {
        if (string.IsNullOrWhiteSpace(absPath)) return absPath;
        try
        {
            if (!Directory.Exists(absPath)) Directory.CreateDirectory(absPath);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[PathConfig] EnsureFolder failed for '{absPath}': {ex.Message}");
        }
        return absPath;
    }

    /// <summary>
    /// Prosta sanitacja nazw plików/folderów (bez niedozwolonych znaków).
    /// </summary>
    public static string SanitizeFileName(string name)
    {
        if (string.IsNullOrEmpty(name)) return "Unnamed";
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c.ToString(), "_");
        return name.Trim();
    }

    /// <summary>
    /// Pomocniczy alias (często używany do folderów) — deleguje do SanitizeFileName.
    /// </summary>
    public static string Sanitize(string name) => SanitizeFileName(name);

    /// <summary>
    /// Otwiera folder/plik w eksploratorze (edytor i build).
    /// </summary>
    public static void RevealInExplorer(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
#if UNITY_EDITOR
        UnityEditor.EditorUtility.RevealInFinder(path);
#else
        try
        {
            if (Application.platform == RuntimePlatform.WindowsPlayer)
            {
                System.Diagnostics.Process.Start("explorer.exe", "/e," + path.Replace("/", "\\"));
            }
            else if (Application.platform == RuntimePlatform.OSXPlayer)
            {
                System.Diagnostics.Process.Start("open", path);
            }
            else
            {
                System.Diagnostics.Process.Start(path);
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[PathConfig] RevealInExplorer failed: {ex.Message}");
        }
#endif
    }

    public static string NormalizeSlashes(string path)
    {
        if (string.IsNullOrEmpty(path)) return path;
        path = path.Replace('\\', '/');
        // (opcjonalnie) zredukuj powtórzone slashe, ale zostaw "X:/" nietknięte
        while (path.Contains("//"))
            path = path.Replace("//", "/");
        return path;
    }

    // =========================
    // TEMPLATES (szablony kart)
    // =========================

    /// <summary>
    /// ABS ścieżka do pliku template'u o nazwie aktora (stary alias – zostawiamy dla kompatybilności).
    /// UWAGA: kierujemy na katalog TEMPLATES (CharacterTemplates), nie ActorSheets.
    /// </summary>
    public static string TemplateFileFor(string actorName, string dirAbs = null)
    {
        var dir = string.IsNullOrWhiteSpace(dirAbs) ? DefaultCharacterTemplatesDirFullPath : dirAbs;
        EnsureFolder(dir);
        var safe = SanitizeFileName(string.IsNullOrWhiteSpace(actorName) ? "Actor" : actorName);
        return Path.Combine(dir, safe + ".json");
    }

    /// <summary>
    /// ABS ścieżka do pliku template'u wg UserPrefs.characterTemplatesDir (z fallbackiem).
    /// </summary>
    public static string TemplateFileFor(string actorName)
    {
        var prefs = JsonIO.Load<UserPrefs>(UserPrefsFileFullPath) ?? new UserPrefs();

        // baza: z ustawień, a gdy pusto → domyślna
        var baseDir = string.IsNullOrWhiteSpace(prefs.characterTemplatesDir)
                      ? DefaultCharacterTemplatesDirFullPath
                      : GetAbs(prefs.characterTemplatesDir, DefaultCharacterTemplatesDirFullPath);

        EnsureFolder(baseDir);

        var safe = SanitizeFileName(string.IsNullOrWhiteSpace(actorName) ? "Actor" : actorName.Trim());
        return Path.Combine(baseDir, safe + ".json");
    }

    // =========================
    // ACTOR SHEETS (runtime dane aktorów)
    // =========================

    /// <summary>
    /// Root katalogu aktorów wg prefs.actorSheetsDir (z fallbackiem na domyślny).
    /// </summary>
    public static string GetActorSheetsRoot(UserPrefs prefs)
    {
        // Jeśli prefs.actorSheetsDir jest względne → zamieniamy na ABS, względem projektu.
        var root = string.IsNullOrWhiteSpace(prefs?.actorSheetsDir)
                   ? DefaultActorSheetsDirFullPath
                   : GetAbs(prefs.actorSheetsDir, DefaultActorSheetsDirFullPath);
        return EnsureFolder(root);
    }

    /// <summary>
    /// Folder jednego aktora (sanityzowana nazwa).
    /// </summary>
    public static string ActorFolder(UserPrefs prefs, string actorName) =>
        Path.Combine(GetActorSheetsRoot(prefs), Sanitize(actorName));

    /// <summary>
    /// Plik manifestu aktora (actor.json).
    /// </summary>
    public static string ActorManifestFile(UserPrefs prefs, string actorName) =>
        Path.Combine(ActorFolder(prefs, actorName), "actor.json");

    /// <summary>
    /// Plik values.json (wartości pól).
    /// </summary>
    public static string ActorValuesFile(UserPrefs prefs, string actorName) =>
        Path.Combine(ActorFolder(prefs, actorName), "values.json");

    /// <summary>
    /// Plik layout.json (snapshot layoutu — opcjonalny).
    /// </summary>
    public static string ActorLayoutFile(UserPrefs prefs, string actorName) =>
        Path.Combine(ActorFolder(prefs, actorName), "layout.json");

    /// <summary>
    /// Folder assets/ w katalogu aktora (portret + strony).
    /// </summary>
    public static string ActorAssetsFolder(UserPrefs prefs, string actorName) =>
        Path.Combine(ActorFolder(prefs, actorName), "assets");

    /// <summary>
    /// Plik portretu (PNG) w assets/.
    /// </summary>
    public static string ActorPortraitFile(UserPrefs prefs, string actorName) =>
        Path.Combine(ActorAssetsFolder(prefs, actorName), "portrait.png");

    /// <summary>
    /// Folder assets/sheets/ na png stron.
    /// </summary>
    public static string ActorSheetsAssetsFolder(UserPrefs prefs, string actorName) =>
        Path.Combine(ActorAssetsFolder(prefs, actorName), "sheets");

    /// <summary>
    /// Ścieżka do konkretnej strony PNG (1-based): assets/sheets/page_XXX.png
    /// </summary>
    public static string ActorPagePngFile(UserPrefs prefs, string actorName, int pageIndex1Based) =>
        Path.Combine(ActorSheetsAssetsFolder(prefs, actorName), $"page_{pageIndex1Based:000}.png");

    // Sprzątniecie całego katalogu temp (opcjonalnie, możesz wołać przy starcie gry)
    // === TEMP ACTORS ===

    public static void CleanTempActorsRoot()
    {
        var root = DefaultTempActorsDirFullPath;
        try
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
        catch { /* ignore */ }
        EnsureFolder(root);
    }

    public static string TempActorFolder(string actorName)
    {
        var root = EnsureFolder(DefaultTempActorsDirFullPath);
        var safe = SanitizeFileName(string.IsNullOrWhiteSpace(actorName) ? "Actor" : actorName);
        return EnsureFolder(Path.Combine(root, safe));
    }

    public static string TempActorAssetsFolder(string actorName)
    {
        return EnsureFolder(Path.Combine(TempActorFolder(actorName), "assets"));
    }

    public static string TempActorSheetsFolder(string actorName)
    {
        return EnsureFolder(Path.Combine(TempActorAssetsFolder(actorName), "sheets"));
    }

    public static string TempActorManifestFile(string actorName)
    {
        return Path.Combine(TempActorFolder(actorName), "actor.json");
    }

    public static string TempActorValuesFile(string actorName)
    {
        return Path.Combine(TempActorFolder(actorName), "values.json");
    }

    public static string TempActorLayoutFile(string actorName)
    {
        return Path.Combine(TempActorFolder(actorName), "layout.json");
    }

    public static string TempActorPortraitFile(string actorName)
    {
        return Path.Combine(TempActorAssetsFolder(actorName), "portrait.png");
    }

    public static string TempActorPagePngFile(string actorName, int pageIndex, string pageName = null)
    {
        var sheetsDir = TempActorSheetsFolder(actorName);
        string safe = string.IsNullOrWhiteSpace(pageName) ? $"page_{pageIndex:D2}" : SanitizeFileName(pageName);
        return Path.Combine(sheetsDir, safe + ".png");
    }

}
