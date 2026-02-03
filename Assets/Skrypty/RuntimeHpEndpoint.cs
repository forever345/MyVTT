using System;
using UnityEngine;

[RequireComponent(typeof(ActorRuntime))]
public class RuntimeHpEndpoint : MonoBehaviour, IActorValueEndpoint
{
    [Tooltip("Wybierz, który klucz reprezentuje ten endpoint: HP lub MaxHP")]
    public string key = "HP"; // "HP" lub "MaxHP"

    [Tooltip("Opcjonalne – nadpisz nazwê aktora, jeœli nie chcesz braæ z ActorRuntime")]
    public string actorIdOverride;

    ActorRuntime _rt;

    bool _updatingFromStore; // pole w klasie

    // === IActorValueEndpoint ===
    public event Action<IActorValueEndpoint, string, string, ValueOrigin> OnValueChanged;

    public string ActorId
        => !string.IsNullOrWhiteSpace(actorIdOverride)
           ? actorIdOverride
           : (_rt ? _rt.actorName : null);

    void Awake()
    {
        _rt = GetComponent<ActorRuntime>();
    }

    void OnEnable()
    {
        // spróbuj zarejestrowaæ siê w mostku (jeœli jest w scenie)
#if UNITY_2022_3_OR_NEWER
        var bridge = FindFirstObjectByType<ActorValueBridge>(FindObjectsInactive.Include);
#else
        var bridge = FindObjectOfType<ActorValueBridge>();
#endif
        bridge?.TryRegister(this);
    }

    void OnDisable()
    {
#if UNITY_2022_3_OR_NEWER
        var bridge = FindFirstObjectByType<ActorValueBridge>(FindObjectsInactive.Include);
#else
        var bridge = FindObjectOfType<ActorValueBridge>();
#endif
        bridge?.TryUnregister(this);
    }

    public bool CanAccept(string k)
        => !string.IsNullOrWhiteSpace(k) && string.Equals(k, key, StringComparison.Ordinal);

    public string ReadValue(string k)
    {
        if (!CanAccept(k) || !_rt) return null;
        if (key == "HP") return _rt.hp.ToString();
        if (key == "MaxHP") return _rt.hpMax.ToString();
        return null;
    }

    // alias do zgodnoœci wstecznej (nie ma origin)
    public string GetValue(string k) => ReadValue(k);

    public void WriteValue(string k, string v, ValueOrigin origin)
    {
        // deleguj do SetValue (alias bez origin)
        SetValue(k, v);
    }

    // alias do zgodnoœci wstecznej (bez origin)
    public void SetValue(string k, string v)
    {
        if (!CanAccept(k) || _rt == null) return;
        if (!int.TryParse(v, out var n)) return;

        _updatingFromStore = true;
        try
        {
            if (k == "HP")
            {
                // Preferuj metodê SetHP(newHp, newMax) jeœli istnieje
                var t = _rt.GetType();
                var m = t.GetMethod("SetHP",
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.NonPublic);

                if (m != null && m.GetParameters().Length == 2)
                {
                    int clampedHp = Mathf.Clamp(n, 0, Math.Max(1, _rt.hpMax));
                    m.Invoke(_rt, new object[] { clampedHp, _rt.hpMax });
                }
                else
                {
                    _rt.hp = Mathf.Clamp(n, 0, Math.Max(1, _rt.hpMax));
                }
            }
            else if (k == "MaxHP")
            {
                int newMax = Mathf.Max(1, n);

                var t = _rt.GetType();
                var m = t.GetMethod("SetHP",
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.NonPublic);

                if (m != null && m.GetParameters().Length == 2)
                {
                    int clampedHp = Mathf.Clamp(_rt.hp, 0, newMax);
                    m.Invoke(_rt, new object[] { clampedHp, newMax });
                }
                else
                {
                    _rt.hpMax = newMax;
                    _rt.hp = Mathf.Clamp(_rt.hp, 0, _rt.hpMax);
                }
            }

            // JEŒLI masz UI (np. TMP_Text/Input itp.) – ustaw tutaj bez emisji zdarzeñ.
            // np. _input.text = ReadValue(k);
        }
        finally
        {
            _updatingFromStore = false;
        }
    }

    // Mo¿esz wywo³aæ to z innych miejsc (np. gdy ActorRuntime sam zmienia HP/MaxHP),
    // ¿eby wypchn¹æ now¹ wartoœæ do mostka/UI.
    public void NotifyRuntimeChanged()
    {
        if (!_rt) return;
        var val = ReadValue(key);
        OnValueChanged?.Invoke(this, key, val, ValueOrigin.Runtime);
    }

    public void Push(ValueOrigin origin = ValueOrigin.Runtime)
    {
        if (_updatingFromStore) return; // bezpieczeñstwo: nigdy nie pushuj podczas odœwie¿ania z SSOT

        // Zak³adam, ¿e ten endpoint ma pojedynczy klucz 'key' (pole klasy), jak u Ciebie w logach.
        if (string.IsNullOrEmpty(key)) return;

        var current = ReadValue(key); // Twoja istniej¹ca metoda – zwraca string z runtime/UI
        OnValueChanged?.Invoke(this, key, current, origin);
    }
}
