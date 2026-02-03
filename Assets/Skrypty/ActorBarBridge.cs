using System.Collections.Generic;
using UnityEngine;

public class ActorBarBridge : MonoBehaviour
{
    [Header("Refs")]
    public ActorsRegistry registry;           // przypnij ActorsRegistry ze sceny
    public ActorBarController actorBar;       // przypnij ActorBarController (na ActorBar)

    [Header("Options")]
    public bool syncOnStart = true;           // zrób sync przy starcie
    public bool syncOnEnable = false;         // opcjonalnie przy ponownym aktywowaniu GO

    void Start()
    {
        if (syncOnStart) SyncFromRegistry();
    }

    void OnEnable()
    {
        if (syncOnEnable) SyncFromRegistry();
    }

    /// <summary>Rêczne wywo³anie, gdy zmienisz listê aktorów (np. po Add/Remove/Edit).</summary>
    [ContextMenu("Sync From Registry Now")]
    public void SyncFromRegistry()
    {
        if (!actorBar)
        {
            Debug.LogWarning("[ActorBarBridge] Brak actorBar referencji.");
            return;
        }

        List<ActorBarController.ActorInfo> list = new List<ActorBarController.ActorInfo>();

        if (registry != null && registry.actors != null)
        {
            foreach (var rt in registry.actors)
            {
                if (!rt) continue;
                list.Add(Map(rt));
            }
        }
        else
        {
            Debug.Log("[ActorBarBridge] Registry puste lub brak aktorów – czy to zamierzone?");
        }

        actorBar.SetActors(list);
    }

    // Prosty adapter: ActorRuntime -> ActorBarController.ActorInfo
    ActorBarController.ActorInfo Map(ActorRuntime rt)
    {
        var info = new ActorBarController.ActorInfo();

        // nazwa
        string nm = rt.gameObject ? rt.gameObject.name : "Actor";
        try
        {
            // jeœli ActorRuntime trzyma w³asne pole/propkê na nazwê – weŸ j¹
            var t = rt.GetType();
            var f = t.GetField("displayName") ?? t.GetField("actorName");
            var p = t.GetProperty("displayName") ?? t.GetProperty("actorName");
            if (f != null) nm = f.GetValue(rt) as string ?? nm;
            else if (p != null) nm = p.GetValue(rt, null) as string ?? nm;
        }
        catch { /* ignore */ }
        info.actorName = string.IsNullOrWhiteSpace(nm) ? "Actor" : nm;

        // HP
        int hp = 0, hpMax = 0;
        try
        {
            var t = rt.GetType();
            var fHp = t.GetField("hp") ?? t.GetField("_hp");
            var fHpMax = t.GetField("hpMax") ?? t.GetField("_hpMax");
            var pHp = t.GetProperty("hp") ?? t.GetProperty("HP");
            var pHpMax = t.GetProperty("hpMax") ?? t.GetProperty("HPMax");
            if (fHp != null) hp = (int)fHp.GetValue(rt);
            else if (pHp != null) hp = (int)pHp.GetValue(rt, null);
            if (fHpMax != null) hpMax = (int)fHpMax.GetValue(rt);
            else if (pHpMax != null) hpMax = (int)pHpMax.GetValue(rt, null);
        }
        catch { /* ignore */ }
        info.hp = hp;
        info.hpMax = Mathf.Max(hpMax, 1);

        // portret
        try
        {
            var t = rt.GetType();
            var fPortrait = t.GetField("portrait") ?? t.GetField("_portrait");
            var pPortrait = t.GetProperty("portrait") ?? t.GetProperty("Portrait");
            if (fPortrait != null) info.portrait = fPortrait.GetValue(rt) as Sprite;
            else if (pPortrait != null) info.portrait = pPortrait.GetValue(rt, null) as Sprite;
        }
        catch { /* ignore */ }

        // karty postaci (opcjonalnie – jeœli kiedyœ dodasz)
        try
        {
            var t = rt.GetType();
            var fSheets = t.GetField("sheetPages") ?? t.GetField("_sheetPages");
            var pSheets = t.GetProperty("sheetPages");
            if (fSheets != null) info.sheetPages = fSheets.GetValue(rt) as Sprite[];
            else if (pSheets != null) info.sheetPages = pSheets.GetValue(rt, null) as Sprite[];

            var fFolder = t.GetField("sheetResourceFolder") ?? t.GetField("_sheetResourceFolder");
            var pFolder = t.GetProperty("sheetResourceFolder");
            if (fFolder != null) info.sheetResourceFolder = fFolder.GetValue(rt) as string;
            else if (pFolder != null) info.sheetResourceFolder = pFolder.GetValue(rt, null) as string;
        }
        catch { /* ignore */ }

        return info;
    }
}
