using UnityEngine;

public class SimpleActorContextProvider : MonoBehaviour, IActorContextProvider
{
    [SerializeField] private string _actorId;

    public string ActorId => _actorId;

    public void SetActorId(string id)
    {
        _actorId = id;
#if UNITY_EDITOR
        Debug.Log($"[Ctx] SetActorId('{_actorId}') on {name}");
#endif
    }

    public string GetActorId() => _actorId;

    void OnEnable()
    {
#if UNITY_2022_3_OR_NEWER
        var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(UnityEngine.FindObjectsInactive.Include);
#else
        var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif
        if (bridge != null)
            bridge.OnActorRenamed += HandleActorRenamed;
    }

    void OnDisable()
    {
#if UNITY_2022_3_OR_NEWER
        var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(UnityEngine.FindObjectsInactive.Include);
#else
        var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif
        if (bridge != null)
            bridge.OnActorRenamed -= HandleActorRenamed;
    }

    private void HandleActorRenamed(string oldId, string newId)
    {
        VTTDebug.Log($"[Ctx] Rename notice on '{name}': '{oldId}' -> '{newId}', myIdBefore='{_actorId}'");

        if (string.Equals(_actorId, oldId, System.StringComparison.Ordinal))
            SetActorId(newId);
        VTTDebug.Log($"[Ctx] MyIdAfter='{_actorId}' on '{name}'");
    }
}
