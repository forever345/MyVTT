using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class JsonIO
{
    static string ResolvePath(string file)
    {
        // pe³na œcie¿ka?
        if (Path.IsPathRooted(file)) return file;

        // potraktuj jako relatywn¹ wobec AppPaths.Root
        return Path.Combine(AppPaths.Root, file);
    }

    [Serializable]
    private class StringStringKV
    {
        public string key;
        public string value;
    }

    public static T Load<T>(string file) where T : class
    {
        var path = ResolvePath(file);
        if (!File.Exists(path)) return null;
        try
        {
            var json = File.ReadAllText(path);
            return JsonUtility.FromJson<T>(json);
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"JsonIO.Load<{typeof(T).Name}> failed: {ex.Message}\nPath: {path}");
            return null;
        }
    }

    public static void Save<T>(string file, T data)
    {
        var path = ResolvePath(file);
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var json = JsonUtility.ToJson(data, true);
            File.WriteAllText(path, json);
#if UNITY_EDITOR
            Debug.Log($"Saved {typeof(T).Name} -> {path}");
#endif
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"JsonIO.Save<{typeof(T).Name}> failed: {ex.Message}\nPath: {path}");
        }
    }

    public static T LoadAbs<T>(string fullPath) where T : class
    {
        if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath)) return null;
        try
        {
            var json = File.ReadAllText(fullPath);
            return JsonUtility.FromJson<T>(json);
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"JsonIO.LoadAbs<{typeof(T).Name}> failed: {ex.Message}");
            return null;
        }
    }

    public static void SaveAbs<T>(string fullPath, T data)
    {
        try
        {
            var dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var json = JsonUtility.ToJson(data, true);
            File.WriteAllText(fullPath, json);
#if UNITY_EDITOR
            Debug.Log($"Saved {typeof(T).Name} -> {fullPath}");
#endif
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"JsonIO.SaveAbs<{typeof(T).Name}> failed: {ex.Message}");
        }
    }

    [Serializable]
    private class StringStringDictWrapper
    {
        public List<StringStringKV> items = new List<StringStringKV>();
    }

    /// <summary>Zapisuje Dictionary<string,string> jako listê par klucz–wartoœæ (JsonUtility-safe).</summary>
    public static void SaveDictAbs(string absPath, Dictionary<string, string> dict)
    {
        if (dict == null) dict = new Dictionary<string, string>();

        var wrap = new StringStringDictWrapper();
        foreach (var kv in dict)
            wrap.items.Add(new StringStringKV { key = kv.Key, value = kv.Value });

        var json = JsonUtility.ToJson(wrap, true);
        EnsureDir(absPath);
        System.IO.File.WriteAllText(absPath, json);
#if UNITY_EDITOR
        Debug.Log($"Saved values-dict -> {absPath} ({wrap.items.Count} items)");
#endif
    }

    /// <summary>Czyta Dictionary<string,string> zapisany SaveDictAbs-em.</summary>
    public static Dictionary<string, string> LoadDictAbs(string absPath)
    {
        try
        {
            if (!System.IO.File.Exists(absPath))
                return new Dictionary<string, string>();

            var json = System.IO.File.ReadAllText(absPath);
            var wrap = JsonUtility.FromJson<StringStringDictWrapper>(json);
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);

            if (wrap?.items != null)
            {
                foreach (var kv in wrap.items)
                {
                    if (kv == null) continue;
                    dict[kv.key ?? ""] = kv.value ?? "";
                }
            }
            return dict;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[JsonIO] LoadDictAbs failed: {e.Message}");
            return new Dictionary<string, string>();
        }
    }

    // Ma³y pomocnik – jeœli nie masz ju¿ takiej metody:
    private static void EnsureDir(string absPath)
    {
        var dir = System.IO.Path.GetDirectoryName(absPath);
        if (!string.IsNullOrEmpty(dir) && !System.IO.Directory.Exists(dir))
            System.IO.Directory.CreateDirectory(dir);
    }
}
