// UIRefresh.cs
using UnityEngine;

public static class UIRefresh
{
    public static void RefreshBars()
    {
        // ActorBar (pe³ny re-sync z registry)
#if UNITY_2022_3_OR_NEWER
        var actorBridge = UnityEngine.Object.FindFirstObjectByType<ActorBarBridge>(UnityEngine.FindObjectsInactive.Include);
#else
        var actorBridge = UnityEngine.Object.FindObjectOfType<ActorBarBridge>();
#endif
        if (actorBridge) actorBridge.SyncFromRegistry();

        // InitiativeBar – tylko odœwie¿ widoki (nie ruszaj kolejnoœci/ini)
#if UNITY_2022_3_OR_NEWER
        var initCtrl = UnityEngine.Object.FindFirstObjectByType<InitiativeBarController>(UnityEngine.FindObjectsInactive.Include);
#else
        var initCtrl = UnityEngine.Object.FindObjectOfType<InitiativeBarController>();
#endif
        if (initCtrl) initCtrl.RefreshViewsFromRegistry();
    }
}

