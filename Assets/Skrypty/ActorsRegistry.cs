using System;
using System.Collections.Generic;
using UnityEngine;

public class ActorsRegistry : MonoBehaviour
{
    [Header("Storage")]
    public List<ActorRuntime> actors = new();     // Aktywna lista aktorów w scenie

    [Header("Spawn (opcjonalnie)")]
    public Transform container;                   // Gdzie instancjonować (jeśli null -> na root sceny)
    public GameObject actorPrefab;                // Prefab zawierający ActorRuntime (opcjonalnie)

    [Header("Sync options")]
    public bool clearOnSync = false;              // Pozostawione dla kompatybilności (np. GameSetup)

    /// <summary> Id/Nazwa aktora aktualnie edytowanego w SheetEditorze. </summary>
    public string CurrentEditingActor { get; set; }

    void Awake()
    {
        if (actors == null) actors = new List<ActorRuntime>();
    }

    // ===================== PUBLIC API =====================

    /// <summary>Dodaj istniejącego ActorRuntime do rejestru (np. gdy pojawił się w scenie).</summary>
    public void Register(ActorRuntime rt)
    {
        if (!rt) return;
        if (actors == null) actors = new List<ActorRuntime>();
        if (!actors.Contains(rt)) actors.Add(rt);
    }

    /// <summary>Usuń ActorRuntime z rejestru (np. gdy został zniszczony).</summary>
    public void Unregister(ActorRuntime rt)
    {
        if (!rt) return;
        if (actors == null) return;
        actors.Remove(rt);
    }

    /// <summary>Usuń wszystkich aktorów (niszczy GO i czyści listę).</summary>
    public void ClearAll()
    {
        if (actors == null) { actors = new List<ActorRuntime>(); return; }
        foreach (var a in actors)
        {
            if (!a) continue;
            Destroy(a.gameObject);
        }
        actors.Clear();
    }

    /// <summary>Spróbuj odnaleźć aktora po nazwie (dokładne porównanie).</summary>
    public ActorRuntime FindByName(string name)
    {
        if (actors == null) return null;
        foreach (var a in actors)
        {
            if (!a) continue;
            var nm = SafeGetDisplayName(a);
            if (string.Equals(nm, name, StringComparison.Ordinal)) return a;
        }
        return null;
    }

    /// <summary>Usuń aktora po nazwie. Zwraca true jeśli usunięto.</summary>
    public bool RemoveByName(string name)
    {
        var a = FindByName(name);
        if (!a) return false;
        Unregister(a);
        Destroy(a.gameObject);
        return true;
    }

    /// <summary>Zapewnij unikalną nazwę (dokleja sufiks .2, .3, ... jeśli potrzeba).</summary>
    // ActorsRegistry.cs
    public string EnsureUniqueName(string desired, string exclude = null)
    {
        if (string.IsNullOrWhiteSpace(desired)) desired = "Actor";

        var existing = new HashSet<string>(StringComparer.Ordinal);
        if (actors != null)
        {
            foreach (var a in actors)
            {
                if (!a) continue;
                var nm = SafeGetDisplayName(a);
                if (string.IsNullOrEmpty(nm)) nm = a.name;
                if (!string.Equals(nm, exclude, StringComparison.Ordinal))
                    existing.Add(nm);
            }
        }

        if (!existing.Contains(desired)) return desired;

        int k = 2;
        while (existing.Contains($"{desired} ({k})")) k++;
        return $"{desired} ({k})";
    }

    /// <summary>Utwórz nowego aktora. Jeśli nie ma prefabu – tworzy prosty GO z ActorRuntime.</summary>
    public ActorRuntime SpawnActor(string name, int hp, int hpMax, Sprite portrait = null)
    {
        string finalName = EnsureUniqueName(string.IsNullOrWhiteSpace(name) ? "Actor" : name.Trim());

        GameObject go;
        if (actorPrefab)
        {
            var parent = container ? container : null;
            go = Instantiate(actorPrefab, parent);
            go.name = finalName;
        }
        else
        {
            go = new GameObject(finalName, typeof(ActorRuntime));
            if (container) go.transform.SetParent(container, false);
        }

        var rt = go.GetComponent<ActorRuntime>();
        if (!rt) rt = go.AddComponent<ActorRuntime>();

        // 1️⃣ Sprawdzenie, czy mamy DTO dla tego aktora
        var dto = GameState.Instance?.FindActorDTOByName(finalName);

        if (dto != null)
        {
            // 2️⃣ Jeśli jest DTO, używamy zapisanych wartości
            rt.actorName = dto.actorName;
            rt.hp = dto.hp;              // jeśli masz w DTO hp, jeśli nie to zostaw domyślne
            rt.hpMax = dto.hpMax;
            rt.portrait = portrait ?? dto.portrait;

            // Opcjonalnie inicjalizacja sheetValues / layout w actor runtime
            rt.sheetResourceFolder = dto.sheetResourceFolder;
            rt.sheetPages = dto.sheetPages;
        }
        else
        {
            // 3️⃣ Brak DTO → używamy podanych parametrów
            ApplyDataToRuntime(rt, finalName, hp, hpMax, portrait);
        }

        // 4️⃣ Rejestracja w ActorsRegistry
        Register(rt);

        return rt;
    }


    /// <summary>Jeśli lista jest pusta – odbuduj z obiektów w scenie.</summary>
    public void RebuildFromSceneIfEmpty()
    {
        if (actors != null && actors.Count > 0) return;
        RebuildFromScene();
    }

    /// <summary>Przeskanuj scenę i zbuduj listę na podstawie istniejących ActorRuntime.</summary>
    public void RebuildFromScene()
    {
        var found = UnityEngine.Object.FindObjectsByType<ActorRuntime>(FindObjectsSortMode.None);
        actors = new List<ActorRuntime>(found);
        Debug.Log($"[ActorsRegistry] Rebuilt from scene: {actors.Count} actor(s).");
    }

    // ====== COMPATIBILITY ALIASES (dla istniejących skryptów) ======
    public void RegisterRuntime(ActorRuntime rt) => Register(rt);
    public void UnregisterRuntime(ActorRuntime rt) => Unregister(rt);
    public ActorRuntime GetByName(string name) => FindByName(name);

    // ===================== INTERNAL HELPERS =====================

    string SafeGetDisplayName(ActorRuntime rt)
    {
        if (!rt) return null;
        try
        {
            var t = rt.GetType();
            var f = t.GetField("displayName") ?? t.GetField("actorName");
            var p = t.GetProperty("displayName") ?? t.GetProperty("actorName");
            if (f != null)
            {
                var v = f.GetValue(rt) as string;
                if (!string.IsNullOrWhiteSpace(v)) return v;
            }
            if (p != null)
            {
                var v = p.GetValue(rt, null) as string;
                if (!string.IsNullOrWhiteSpace(v)) return v;
            }
        }
        catch { /* ignore */ }

        return rt.gameObject.name;
    }

    void ApplyDataToRuntime(ActorRuntime rt, string name, int hp, int hpMax, Sprite portrait)
    {
        if (!rt) return;

        rt.gameObject.name = name;
        try
        {
            var t = rt.GetType();
            var f = t.GetField("displayName") ?? t.GetField("actorName");
            var p = t.GetProperty("displayName") ?? t.GetProperty("actorName");
            if (f != null) f.SetValue(rt, name);
            else if (p != null) p.SetValue(rt, name, null);
        }
        catch { /* ignore */ }

        try
        {
            var t = rt.GetType();
            var mSetHP = t.GetMethod("SetHP");
            if (mSetHP != null)
            {
                var pars = mSetHP.GetParameters();
                if (pars.Length == 2 && pars[0].ParameterType == typeof(int) && pars[1].ParameterType == typeof(int))
                {
                    mSetHP.Invoke(rt, new object[] { hp, hpMax });
                }
                else if (pars.Length == 1 && pars[0].ParameterType == typeof(int))
                {
                    mSetHP.Invoke(rt, new object[] { hp });
                }
            }
            else
            {
                var mSetStats = t.GetMethod("SetStats");
                if (mSetStats != null && mSetStats.GetParameters().Length >= 2)
                {
                    mSetStats.Invoke(rt, new object[] { hp, hpMax });
                }
                else
                {
                    var fHp = t.GetField("hp") ?? t.GetField("_hp");
                    var fHpMax = t.GetField("hpMax") ?? t.GetField("_hpMax");
                    var pHp = t.GetProperty("hp") ?? t.GetProperty("HP");
                    var pHpMax = t.GetProperty("hpMax") ?? t.GetProperty("HPMax");

                    if (fHp != null) fHp.SetValue(rt, hp);
                    if (fHpMax != null) fHpMax.SetValue(rt, hpMax);
                    if (pHp != null) pHp.SetValue(rt, hp, null);
                    if (pHpMax != null) pHpMax.SetValue(rt, hpMax, null);
                }
            }
        }
        catch { /* ignore */ }

        if (portrait)
        {
            try
            {
                var t = rt.GetType();
                var fPortrait = t.GetField("portrait") ?? t.GetField("_portrait");
                var pPortrait = t.GetProperty("portrait") ?? t.GetProperty("Portrait");
                if (fPortrait != null && fPortrait.FieldType == typeof(Sprite)) fPortrait.SetValue(rt, portrait);
                else if (pPortrait != null && pPortrait.PropertyType == typeof(Sprite)) pPortrait.SetValue(rt, portrait, null);
            }
            catch { /* ignore */ }
        }
    }

    public bool RenameActorRuntime(string oldName, string newName)
    {
        var rt = GetByName(oldName);
        if (!rt) return false;
        rt.name = newName;     // atrybut GO
        try
        {
            var f = rt.GetType().GetField("displayName") ?? rt.GetType().GetField("actorName");
            var p = rt.GetType().GetProperty("displayName") ?? rt.GetType().GetProperty("actorName");
            if (f != null) f.SetValue(rt, newName);
            else if (p != null) p.SetValue(rt, newName, null);
        }
        catch { }
        return true;
    }

    // (opcjonalnie) mała pomocnicza:
    public string ResolveActorIdForUI()
    {
        if (!string.IsNullOrWhiteSpace(CurrentEditingActor)) return CurrentEditingActor;
        // fallback: jeśli na scenie jest dokładnie jeden aktor – użyj jego
        if (actors != null)
        {
            int valid = 0; string last = null;
            foreach (var a in actors) { if (a) { valid++; last = a.name; } }
            if (valid == 1) return last;
        }
        return null;
    }
}
