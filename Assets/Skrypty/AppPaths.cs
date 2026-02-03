using System.IO;
using UnityEngine;

/// Centralne miejsce na œcie¿ki zapisu/odczytu.
public static class AppPaths
{
    /// Root na zapisy:
    /// - w Edytorze: obok folderu /Assets, w /_GameSaves
    /// - w buildzie: Application.persistentDataPath
    static string _root;
    public static string Root
    {
        get
        {
#if UNITY_EDITOR
            if (string.IsNullOrEmpty(_root))
            {
                // katalog projektu = rodzic Assets/
                var projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;
                _root = Path.Combine(projectRoot, "_GameSaves");
            }
#else
            if (string.IsNullOrEmpty(_root))
                _root = Application.persistentDataPath;
#endif
            EnsureDir(_root);
            return _root;
        }
        set
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            _root = value;
            EnsureDir(_root);
        }
    }

    /// Zwraca pe³n¹ œcie¿kê do podkatalogu (tworzy go, jeœli nie istnieje)
    public static string EnsureDir(params string[] parts)
    {
        var full = Path.Combine(parts);
        if (!Directory.Exists(full)) Directory.CreateDirectory(full);
        return full;
    }

    /// Katalog na arkusze
    public static string SheetsDir => EnsureDir(Path.Combine(Root, "Sheets"));

    /// Pe³na œcie¿ka do pliku z layoutem i wartoœciami dla danego aktora
    public static string SheetFile(string actorName)
    {
        if (string.IsNullOrWhiteSpace(actorName)) actorName = "Actor";
        return Path.Combine(SheetsDir, actorName.Trim() + ".json");
    }
}
