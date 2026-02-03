using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

public class PortraitSinkEndpoint : MonoBehaviour, IActorValueEndpoint
{
    private const bool LOG = false; // ← jedną flagą włączasz/wyłączasz wszystkie logi w tym sinku

    private IActorContextProvider _ctx;

    [Header("Binding")]
    public Image target;
    public string actorId;

    // === IActorValueEndpoint contract ===
    public event Action<IActorValueEndpoint, string, string, ValueOrigin> OnValueChanged;

    void Awake()
    {
        _ctx = GetComponentInParent<IActorContextProvider>(true) ?? GetComponent<IActorContextProvider>();
        if (!target) target = GetComponent<Image>();
        if (LOG) Debug.Log($"[PortraitSink#{GetInstanceID()}] Awake target={(target ? target.name : "null")}");
    }

    public string ActorId
    {
        get
        {
            if (_ctx == null)
                _ctx = GetComponentInParent<IActorContextProvider>(true) ?? GetComponent<IActorContextProvider>();
            return _ctx?.GetActorId() ?? actorId; // kontekst > fallback-serialized
        }
    }

    void OnEnable()
    {
        EnsureActorIdFromContext();

#if UNITY_2022_3_OR_NEWER
        var bridge = FindFirstObjectByType<ActorValueBridge>(FindObjectsInactive.Include);
#else
        var bridge = FindObjectOfType<ActorValueBridge>();
#endif
        if (LOG) Debug.Log($"[PortraitSink#{GetInstanceID()}] OnEnable actorId='{actorId}' bridge={(bridge ? "ok" : "null")}");

        // Jeśli mamy już actorId – rejestruj natychmiast.
        if (bridge && !string.IsNullOrWhiteSpace(actorId))
        {
            TryRegisterNow(bridge, actorId, reason: "OnEnable");
        }
        else
        {
            // Wyścig: spróbuj jeszcze raz w następnej klatce (po bindowaniu kontekstu).
            StartCoroutine(LateRegisterNextFrame());
        }
    }

    System.Collections.IEnumerator LateRegisterNextFrame()
    {
        yield return null; // daj czas, żeby np. ctx.SetActorId(name) już się wykonało
        EnsureActorIdFromContext();

#if UNITY_2022_3_OR_NEWER
        var bridge = FindFirstObjectByType<ActorValueBridge>(FindObjectsInactive.Include);
#else
        var bridge = FindObjectOfType<ActorValueBridge>();
#endif
        if (string.IsNullOrWhiteSpace(actorId) || !bridge)
        {
            if (LOG) Debug.Log($"[PortraitSink#{GetInstanceID()}] LateRegisterNextFrame SKIP (actorId='{actorId}', bridge={(bridge ? "ok" : "null")})");
            yield break;
        }

        TryRegisterNow(bridge, actorId, reason: "LateRegisterNextFrame");
    }

    void TryRegisterNow(ActorValueBridge bridge, string id, string reason)
    {
        if (bridge == null || string.IsNullOrWhiteSpace(id)) return;
        bridge.TryRegister(this);
        if (LOG) Debug.Log($"[PortraitSink#{GetInstanceID()}] Registered for '{id}' ({reason}) → request RefreshSinks");

        // Od razu poproś o aktualny stan (w tym portret).
        bridge.RefreshSinks(id);
    }

    void EnsureActorIdFromContext()
    {
        if (!string.IsNullOrWhiteSpace(actorId)) return;

        var ctx = GetComponentInParent<IActorContextProvider>();
        if (ctx != null)
        {
            var id = ctx.GetActorId();
            if (!string.IsNullOrWhiteSpace(id))
            {
                actorId = id;
                if (LOG) Debug.Log($"[PortraitSink#{GetInstanceID()}] Took actorId from context -> '{actorId}'");
            }
            else
            {
                if (LOG) Debug.Log($"[PortraitSink#{GetInstanceID()}] Context present but returned empty id");
            }
        }
        else
        {
            if (LOG) Debug.Log($"[PortraitSink#{GetInstanceID()}] No context provider in parents");
        }
    }

    public string GetActorId() => actorId;
    public bool CanAccept(string key)
        => string.Equals(SheetKeys.Normalize(key), SheetKeys.Portrait, StringComparison.Ordinal);

    // ===== API wołane przez Bridge (pull → UI) =====
    public void SetValue(string key, string value)
    {
        // 0) Akceptujemy tylko portret
        var kn = SheetKeys.Normalize(key);
        if (kn != SheetKeys.Portrait) return;

        // 1) Ustal actorId (najpierw endpoint, potem kontekst)
        var ep = this as IActorValueEndpoint;
        var ctx = GetComponentInParent<IActorContextProvider>(true) ?? GetComponent<IActorContextProvider>();
        var aid = !string.IsNullOrWhiteSpace(ep?.ActorId) ? ep.ActorId : ctx?.GetActorId();

#if UNITY_EDITOR
        if (VTTDebug.UI_TRACE)
        {
            string caller =
                GetComponentInParent<InitChipView>(true) ? "InitChip" :
                GetComponentInParent<ActorCard>(true) ? "ActorCard" :
                GetComponentInParent<ManageActorsPanelController>(true) ? "ManageActors" :
                GetComponentInParent<EditActorPanelController>(true) ? "EditActor" :
                "Other";

            VTTDebug.Log($"[PortraitSink] SetValue key='{kn}' actorId='{aid}' path='{value}' caller='{caller}' ctx='{ctx?.GetType().Name}' GO='{gameObject.name}'");
        }
#endif

        // 2) Szybkie gardy
        if (!isActiveAndEnabled) return;
        if (target == null) return;
        if (string.IsNullOrWhiteSpace(aid))
        {
            VTTDebug.Warn($"[PortraitSink] Skip SetValue (no actorId) path='{value}' on '{name}'");
            return;
        }
        if (string.IsNullOrWhiteSpace(value)) // nie ma ścieżki -> nic nie rób
            return;

        // 3) Rozwiąż sprite względem AKTUALNEGO actorId
        var spr = ResolveSprite(aid, value);

        // 4) Obiekt mógł zostać zniszczony w trakcie
        if (this == null || target == null) return;

        // 5) Nie ustawiaj ponownie tego samego sprite’a
        if (ReferenceEquals(target.sprite, spr)) return;

        target.sprite = spr;

#if UNITY_EDITOR
        if (VTTDebug.UI_TRACE)
            VTTDebug.Log($"[PortraitSink#{GetInstanceID()}] applied sprite='{spr?.name ?? "null"}' to '{target.gameObject.name}' for actor='{aid}'");
#endif
    }

    public void PullFromStore(string actor, string key, IActorStore store)
    {
        if (target == null) return;
        if (!string.Equals(actorId ?? "", actor ?? "", StringComparison.Ordinal)) return;
        if (!CanAccept(key)) return;

        if (store.TryGet(actor, key, out var relPath))
        {
            var spr = ResolveSprite(actor, relPath);
            target.sprite = spr;
            if (LOG) Debug.Log($"[PortraitSink#{GetInstanceID()}] PullFromStore actor='{actor}' path='{relPath}' sprite='{spr?.name ?? "null"}'");
        }
    }

    public string GetValue(string key)
        => target && target.sprite ? target.sprite.name : "";

    public string ReadValue(string key) => GetValue(key);

    public void WriteValue(string key, string value, ValueOrigin origin)
    {
        // portret w tym sinku nie jest edytowalny – traktuj jak SetValue (UI only)
        SetValue(key, value);
    }

    // ===== Helpers =====
    Sprite ResolveSprite(string actor, string relOrPath)
    {
        if (string.IsNullOrWhiteSpace(relOrPath)) return null;

        // 0) ABSOLUTNA ŚCIEŻKA? → wczytaj bezpośrednio
        if (Path.IsPathRooted(relOrPath) && File.Exists(relOrPath))
            return LoadSpriteFromFile(relOrPath);

        // 1) TEMP ACTORS (PRIORYTET)
        var abs = TryBuildTempPath(actor, relOrPath);
        if (!string.IsNullOrEmpty(abs) && File.Exists(abs))
            return LoadSpriteFromFile(abs);

        // 2) RESOURCES (fallback)
        var resPath = Path.ChangeExtension(relOrPath.Replace('\\', '/'), null); // bez rozszerzenia
        var fromResources = Resources.Load<Sprite>(resPath);
        if (fromResources) return fromResources;

        return null;
    }


    string TryBuildTempPath(string actor, string rel)
    {
        if (string.IsNullOrWhiteSpace(actor) || string.IsNullOrWhiteSpace(rel)) return null;
        var projRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        var abs = Path.GetFullPath(Path.Combine(projRoot, "_GameSaves", "TempActors", actor, rel.Replace('/', Path.DirectorySeparatorChar)));
        return abs;
    }

    Sprite LoadSpriteFromFile(string path)
    {
        try
        {
            var bytes = File.ReadAllBytes(path);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(bytes)) return null;
            tex.Apply();
            var spr = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            spr.name = Path.GetFileNameWithoutExtension(path);
            return spr;
        }
        catch { return null; }
    }
}
