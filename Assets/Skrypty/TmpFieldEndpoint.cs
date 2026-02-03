using System;
using TMPro;
using UnityEngine;

public class TMPFieldEndpoint : MonoBehaviour, IActorValueEndpoint, IActorValueSinkPull
{
    [Header("Binding")]
    public string actorId;                  // legacy: małe litery
    public string key;
    public TMP_InputField input;

    [Header("Behavior")]
    public bool sendOnEndEdit = true;
    public bool sendOnValueChange = false;

    public static bool FIELD_VERBOSE = false;

    // === lokalne flagi / stan ===
    bool _updatingFromBridge = false;      // CHANGED: używamy tylko tej flagi
    string _lastTextFromBridge = null;

    // ==== IActorValueEndpoint – wymagane przez Twoje interfejsy ====
    public string ActorId => actorId;
    public event Action<IActorValueEndpoint, string, string, ValueOrigin> OnValueChanged;

    void Awake()
    {
        if (!input) input = GetComponent<TMP_InputField>(); // (zostawiamy tak jak masz)
        // Celowo: bez rejestracji i bez loga tutaj.
    }

    void OnEnable()
    {
        // Najpierw wepnij eventy
        if (input)
        {
            if (sendOnEndEdit) input.onEndEdit.AddListener(OnEndEdit);
            if (sendOnValueChange) input.onValueChanged.AddListener(OnValueChangedCB);
        }

        // Spróbuj pobrać ActorId z kontekstu i dopiero wtedy zarejestruj się w Bridge
        if (string.IsNullOrWhiteSpace(actorId))
        {
            var ctx = GetComponentInParent<IActorContextProvider>();
            if (ctx != null)
            {
                try { actorId = ctx.ActorId; } catch { }
                if (string.IsNullOrWhiteSpace(actorId))
                    try { actorId = ctx.GetActorId(); } catch { }
            }
        }

#if UNITY_2022_3_OR_NEWER
        var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(UnityEngine.FindObjectsInactive.Include);
#else
        var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif
        if (bridge && !string.IsNullOrWhiteSpace(actorId))
            bridge.TryRegister(this); // bez spamu przy pustym ActorId
    }

    void OnDisable()
    {
        if (!input) return;
        input.onEndEdit.RemoveListener(OnEndEdit);
        input.onValueChanged.RemoveListener(OnValueChangedCB);
    }

    void OnDestroy()
    {
        if (!input) return;
        input.onEndEdit.RemoveListener(OnEndEdit);
        input.onValueChanged.RemoveListener(OnValueChangedCB);
    }

    // OnEndEdit + OnValueChangedCB – NIE pchaj, jeśli to świeżo ustawione z Bridge
    void OnEndEdit(string _)
    {
        if (_updatingFromBridge) return;
        if (sendOnValueChange) return; // jeśli masz oba eventy, trzymaj tylko jeden
        Push(ValueOrigin.Runtime);
    }
    void OnValueChangedCB(string _)
    {
        if (_updatingFromBridge) return;
        if (!sendOnValueChange) return;
        Push(ValueOrigin.Runtime);
    }
    public void Push(ValueOrigin origin = ValueOrigin.Runtime)
    {
        if (_updatingFromBridge) return;
        if (string.IsNullOrWhiteSpace(key)) return;

        var aid = ActorId;
        if (string.IsNullOrWhiteSpace(aid))
        {
            var ctx = GetComponentInParent<IActorContextProvider>();
            if (ctx != null)
            {
                try { aid = ctx.ActorId; } catch { }
                if (string.IsNullOrWhiteSpace(aid))
                    try { aid = ctx.GetActorId(); } catch { }
            }
        }
        if (string.IsNullOrWhiteSpace(aid)) return;

        var val = ReadValue(key);

#if UNITY_2022_3_OR_NEWER
        var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(UnityEngine.FindObjectsInactive.Include);
#else
    var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif
        if (bridge == null) return;

        if (FIELD_VERBOSE)
            Debug.Log($"[FieldEP] Local push → actor='{aid}' key='{key}' v='{val}' origin={origin}");

        // To JEDYNY push do SSOT.
        bridge.HandleLocalChange(this, key, val, origin);

        // UWAGA: żadnego OnValueChanged tutaj – żeby kontroler nie duplikował pchnięcia.
    }

    public bool CanAccept(string k)
    {
        bool ok = string.Equals(k ?? "", key ?? "", StringComparison.Ordinal);
        if (FIELD_VERBOSE) Debug.Log($"[FieldEP] CanAccept('{k}') -> {ok}");
        return ok;
    }

    // SetValue – TYLKO UI, bez write-back do Bridge!
    public void SetValue(string k, string v)
    {
        if (!CanAccept(k)) return;
        if (!input) return;

        var before = input.text;

        _updatingFromBridge = true;
        input.SetTextWithoutNotify(v ?? "");
        _lastTextFromBridge = input.text;
        _updatingFromBridge = false;

        if (FIELD_VERBOSE)
            Debug.Log($"[FieldEP] SetValue ← key='{k}' before='{before}' after='{input.text}'");

        // CHANGED: NIE emitujemy OnValueChanged przy aktualizacji z Bridge.
        // (To właśnie uruchamiało OnEndpointValueChanged i kaskady z pustymi wartościami)
    }

    public string ReadValue(string k) => GetValue(k);

    public string GetValue(string k)
        => (input && string.Equals(k ?? "", key ?? "", StringComparison.Ordinal))
            ? input.text
            : null;

    public void WriteValue(string k, string v, ValueOrigin origin) => SetValue(k, v);

    // PullFromStore – TYLKO UI, bez write-back i bez eventu
    public void PullFromStore(string actor, string k, IActorStore store)
    {
        if (!input) return;

        // resolve actorId (local → provider)
        string aid = actorId;
        if (string.IsNullOrWhiteSpace(aid))
        {
            var ctx = GetComponentInParent<IActorContextProvider>();
            if (ctx != null)
            {
                try { aid = ctx.ActorId; } catch { }
                if (string.IsNullOrWhiteSpace(aid))
                    try { aid = ctx.GetActorId(); } catch { }
            }
        }

        if (!string.Equals(aid ?? "", actor ?? "", StringComparison.Ordinal)) return;
        if (!CanAccept(k)) return;

        if (TryStoreGet(store, actor, k, out var v))
        {
            if (string.IsNullOrEmpty(v))
                return; // nie wpisuj pustek

            var before = input.text;
            _updatingFromBridge = true;
            input.SetTextWithoutNotify(v);
            _lastTextFromBridge = input.text;
            _updatingFromBridge = false;

            if (!string.Equals(before ?? "", input.text ?? "", System.StringComparison.Ordinal))
                OnValueChanged?.Invoke(this, k, input.text, ValueOrigin.Bridge);
        }

    }

    static bool TryStoreGet(IActorStore store, string actor, string key, out string value)
    {
        value = null; if (store == null) return false;

        var m = store.GetType().GetMethod("TryGet",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
            null,
            new Type[] { typeof(string), typeof(string), typeof(string).MakeByRefType() },
            null);

        if (m != null)
        {
            object[] args = new object[] { actor, key, null };
            bool ok = (bool)m.Invoke(store, args);
            if (ok) value = (string)args[2];
            return ok;
        }

        var m2 = store.GetType().GetMethod("Get",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
            null,
            new Type[] { typeof(string), typeof(string) },
            null);

        if (m2 != null)
        {
            var res = m2.Invoke(store, new object[] { actor, key });
            value = res as string;
            return value != null;
        }

        return false;
    }

    void EnsureActorIdFromContext()
    {
        if (!string.IsNullOrWhiteSpace(actorId)) return;
        var ctx = GetComponentInParent<IActorContextProvider>();
        if (ctx != null)
        {
            try
            {
                var id = ctx.GetActorId();
                if (string.IsNullOrWhiteSpace(id))
                {
                    // niektóre implementacje mają też property ActorId
                    id = (ctx as SimpleActorContextProvider)?.ActorId;
                }
                if (!string.IsNullOrWhiteSpace(id))
                    actorId = id;
            }
            catch { /* ignore */ }
        }
    }
}
