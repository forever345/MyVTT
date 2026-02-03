using System.Collections.Generic;
using UnityEngine;

public class InitiativeBarBridge : MonoBehaviour
{
    [Header("Refs")]
    public InitiativeBarController controller;   // przypnij pasek inicjatywy
    public ActorsRegistry registry;              // przypnij ActorsRegistry

    [Header("Options")]
    public bool rebuildIfEmpty = true;           // jeśli pasek pusty → zbuduj z registry
    public int defaultInitiative = 0;            // inicjatywa dla nowych wpisów przy rebuild

    void Awake()
    {
        if (!controller) controller = GetComponent<InitiativeBarController>();
#if UNITY_2022_3_OR_NEWER
        if (!registry) registry = FindFirstObjectByType<ActorsRegistry>(FindObjectsInactive.Include);
#else
        if (!registry) registry = FindObjectOfType<ActorsRegistry>();
#endif
#if UNITY_2022_3_OR_NEWER
        if (!controller) controller = FindFirstObjectByType<InitiativeBarController>(FindObjectsInactive.Include);
#else
        if (!controller) controller = FindObjectOfType<InitiativeBarController>();
#endif
    }

    /// <summary>Odświeża widoki chipów; jeśli pasek pusty – buduje z Registry.</summary>
    public void Sync()
    {
        if (!controller) return;

        controller.RefreshViewsFromRegistry();

        if (rebuildIfEmpty && controller.content && controller.content.childCount == 0)
            RebuildFromRegistry();
    }

    void RebuildFromRegistry()
    {
        if (!controller || registry == null || registry.actors == null || registry.actors.Count == 0)
            return;

        var list = new List<InitiativeBarController.Entry>();
        foreach (var a in registry.actors)
        {
            if (!a) continue;
            list.Add(new InitiativeBarController.Entry(a.name, defaultInitiative));
        }
        controller.SetEntries(list);
    }

    // opcjonalny helper, jeśli chcesz ręcznie „wymusić” populate z registry
    public void RefreshFromRegistry()
    {
#if UNITY_2022_3_OR_NEWER
        if (!controller) controller = FindFirstObjectByType<InitiativeBarController>(FindObjectsInactive.Include);
#else
        if (!controller) controller = FindObjectOfType<InitiativeBarController>();
#endif
        controller?.PopulateFromRegistry();
    }

    // InitiativeBarBridge.cs (dopisz w klasie)

    /// <summary>
    /// Spróbuj usunąć pojedynczy wpis z paska po id (nazwie aktora) i lekko odświeżyć widoki.
    /// Zwraca true, jeśli udało się bez pełnego rebuildu.
    /// </summary>
    public bool TryRemoveEntry(string actorId)
    {
        if (!controller) return false;

        // jeżeli kontroler ma RemoveById — użyj
        var m = controller.GetType().GetMethod("RemoveById",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

        if (m != null)
        {
            m.Invoke(controller, new object[] { actorId });

            // RefreshViewsFromRegistry nie zmienia kolejności/rundy, tylko aktualizuje portrety/HP
            var refresh = controller.GetType().GetMethod("RefreshViewsFromRegistry",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (refresh != null) refresh.Invoke(controller, null);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Wywołaj po usunięciu aktora z Registry.
    /// Jeśli nie da się lokalnie usunąć wpisu, przebuduj pasek z Registry.
    /// </summary>
    public void RemoveAndSync(string actorId)
    {
        if (!controller || string.IsNullOrWhiteSpace(actorId)) return;

        bool removed = false;
        var t = controller.GetType();

        // 1) Spróbuj oficjalnych metod o typowych nazwach
        string[] removeNames = {
        "RemoveById", "RemoveEntry", "RemoveToken", "Remove",
        "DeleteById", "DeleteEntry", "DeleteToken", "Delete"
    };
        foreach (var name in removeNames)
        {
            var m = t.GetMethod(name,
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic,
                binder: null,
                types: new[] { typeof(string) },
                modifiers: null);

            if (m != null)
            {
                try
                {
                    m.Invoke(controller, new object[] { actorId });
                    removed = true;
                    break;
                }
                catch { /* ignore and try next */ }
            }
        }

        // 2) Spróbuj dobrać się do listy entries (List<Entry>) i wyciąć po id
        if (!removed)
        {
            var entriesField = t.GetField("entries",
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic);
            var entriesProp = t.GetProperty("Entries",
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic);

            object entriesObj = entriesField?.GetValue(controller) ?? entriesProp?.GetValue(controller, null);
            if (entriesObj is System.Collections.IList list)
            {
                // znajdź pole/prop "id" w typie Entry
                var itemType = list.GetType().IsGenericType ? list.GetType().GetGenericArguments()[0] : null;
                if (itemType != null)
                {
                    var fId = itemType.GetField("id") ?? itemType.GetField("name");
                    var pId = itemType.GetProperty("id") ?? itemType.GetProperty("name");
                    if (fId != null || pId != null)
                    {
                        for (int i = list.Count - 1; i >= 0; i--)
                        {
                            var item = list[i];
                            string idVal = null;
                            if (fId != null) idVal = fId.GetValue(item) as string;
                            else if (pId != null) idVal = pId.GetValue(item, null) as string;

                            if (string.Equals(idVal, actorId, System.StringComparison.Ordinal))
                            {
                                list.RemoveAt(i);
                                removed = true;
                            }
                        }
                    }
                }
            }
        }

        // 3) Fallback UI-only: usuń dziecko w kontenerze, które reprezentuje aktora
        if (!removed && controller.content)
        {
            // szukamy po nazwie dziecka; jeśli chipy mają komponent z polem "id", można to rozbudować
            for (int i = controller.content.childCount - 1; i >= 0; i--)
            {
                var ch = controller.content.GetChild(i);
                if (string.Equals(ch.name, actorId, System.StringComparison.Ordinal))
                {
                    GameObject.Destroy(ch.gameObject);
                    removed = true;
                }
            }
        }

        // 4) Odśwież UI po usunięciu
        // preferuj „RefreshViewsFromRegistry”, a jeśli nie ma – „PopulateFromRegistry”, „RebuildUI”, „Refresh”
        string[] refreshNames = { "RefreshViewsFromRegistry", "PopulateFromRegistry", "RebuildUI", "Refresh" };
        foreach (var name in refreshNames)
        {
            var m = t.GetMethod(name,
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic);
            if (m != null)
            {
                try { m.Invoke(controller, null); } catch { /* ignore */ }
                break;
            }
        }

#if UNITY_EDITOR
        Debug.Log($"[InitiativeBarBridge] RemoveAndSync('{actorId}') → removed={removed}");
#endif
    }

    public void ForceRebuildFromRegistry(string removeActorId = null)
    {
        if (!controller) return;

        // 1) Spróbuj zdjąć wpis aktora (jeśli podano)
        if (!string.IsNullOrEmpty(removeActorId))
        {
            // Najpierw spróbuj oficjalnych metod kontrolera:
            var t = controller.GetType();
            var mRemove = t.GetMethod("RemoveById",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                     ?? t.GetMethod("RemoveEntry",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                     ?? t.GetMethod("Remove");
            try { mRemove?.Invoke(controller, new object[] { removeActorId }); } catch { /* ignore */ }

            // UI: wyczyść chip dziecka jeśli kontroler trzyma "sieroty"
            if (controller.content)
            {
                for (int i = controller.content.childCount - 1; i >= 0; i--)
                {
                    var ch = controller.content.GetChild(i);
                    if (ch && string.Equals(ch.name, removeActorId, System.StringComparison.Ordinal))
                    {
                        GameObject.Destroy(ch.gameObject);
                    }
                }
            }
        }

        // 2) Spróbuj bezpośrednio przebudować z registry:
        //    preferuj PopulateFromRegistry → jeśli brak, zbuduj listę ręcznie z registry
        var tt = controller.GetType();
        var mPopulate = tt.GetMethod("PopulateFromRegistry",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

        if (mPopulate != null)
        {
            try { mPopulate.Invoke(controller, null); } catch { /* ignore */ }
        }
        else
        {
            // Ręczna przebudowa: SetEntries(List<Entry>) z aktualnych aktorów w registry
            if (!registry)
            {
#if UNITY_2022_3_OR_NEWER
                registry = FindFirstObjectByType<ActorsRegistry>(FindObjectsInactive.Include);
#else
            registry = FindObjectOfType<ActorsRegistry>();
#endif
            }
            if (registry == null || registry.actors == null) return;

            // Postaraj się zachować inicjatywy pozostałych tokenów:
            var currentInit = SnapshotInitiatives();
            var list = new List<InitiativeBarController.Entry>();
            foreach (var a in registry.actors)
            {
                if (!a) continue;
                var id = a.name;
                int ini = 0;
                currentInit.TryGetValue(id, out ini); // jeśli brak w snapshot, zostanie 0
                list.Add(new InitiativeBarController.Entry(id, ini));
            }

            var mSet = tt.GetMethod("SetEntries",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (mSet != null)
            {
                try { mSet.Invoke(controller, new object[] { list }); } catch { /* ignore */ }
            }
            else
            {
                // Fallback UI-only: wyczyść dzieci i odśwież
                if (controller.content)
                {
                    for (int i = controller.content.childCount - 1; i >= 0; i--)
                        GameObject.Destroy(controller.content.GetChild(i).gameObject);
                }
            }
        }

        // 3) Final refresh
        var mRefresh = tt.GetMethod("RefreshViewsFromRegistry",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
            ?? tt.GetMethod("RebuildUI",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
            ?? tt.GetMethod("Refresh",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

        try { mRefresh?.Invoke(controller, null); } catch { /* ignore */ }

#if UNITY_EDITOR
        Debug.Log("[InitiativeBarBridge] ForceRebuildFromRegistry done" + (string.IsNullOrEmpty(removeActorId) ? "" : $" (removed: {removeActorId})"));
#endif
    }

    /// <summary>
    /// Zrzut obecnych inicjatyw z kontrolera (przez refleksję), by je zachować po rebuildzie.
    /// </summary>
    Dictionary<string, int> SnapshotInitiatives()
    {
        var result = new Dictionary<string, int>();
        if (!controller) return result;

        var t = controller.GetType();
        var fEntries = t.GetField("entries",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        var pEntries = t.GetProperty("Entries",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

        var entriesObj = fEntries?.GetValue(controller) ?? pEntries?.GetValue(controller, null);
        if (entriesObj is System.Collections.IEnumerable enumerable)
        {
            foreach (var item in enumerable)
            {
                var it = item.GetType();
                // szukamy id/name + initiative
                var fId = it.GetField("id") ?? it.GetField("name");
                var pId = it.GetProperty("id") ?? it.GetProperty("name");
                var fIni = it.GetField("initiative") ?? it.GetField("init") ?? it.GetField("value");
                var pIni = it.GetProperty("initiative") ?? it.GetProperty("init") ?? it.GetProperty("value");

                string id = (string)(fId?.GetValue(item) ?? pId?.GetValue(item, null) ?? "");
                int ini = 0;
                object iniObj = fIni?.GetValue(item) ?? pIni?.GetValue(item, null);
                if (iniObj is int i) ini = i;

                if (!string.IsNullOrEmpty(id))
                    result[id] = ini;
            }
        }
        return result;
    }

}
