// Assets/Skrypty/TMPTextSinkEndpoint.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public class TMPTextSinkEndpoint : MonoBehaviour, IActorValueEndpoint
{
    [Header("UI")]
    [SerializeField] private TMP_Text target;

    [Header("Dane")]
    [SerializeField] public string actorId = "";          // public – dla zgodności wstecznej
    [SerializeField] private List<string> keys = new List<string> { "Name" };
    [SerializeField] private string format = "{Name}";

    [Header("Bridge (instancja)")]
    [Tooltip("Przeciągnij instancję ActorValueBridge ze sceny.")]
    [SerializeField] private ActorValueBridge bridge;

    [Header("Zachowanie")]
    [Tooltip("Po rejestracji poproś bridge o odświeżenie wartości.")]
    [SerializeField] private bool requestRefreshOnRegister = true;

    [Header("Origin ustawiany przez SetValue()")]
    [Tooltip("Jaką wartość ValueOrigin przekazywać z SetValue().")]
    [SerializeField] private ValueOrigin defaultOrigin = default;

    // ====== Public API zgodne ze starym kodem ======

    public TMP_Text Target
    {
        get => target;
        set { target = value; RenderLabel(); }
    }

    /// <summary>
    /// Publiczna kolekcja kluczy. Zwracamy żywą listę (można wywołać Add/Remove).
    /// Setter przyjmuje zarówno string[], List&lt;string&gt;, jak i dowolne IList&lt;string&gt;.
    /// </summary>
    public IList<string> Keys
    {
        get => keys;
        set
        {
            if (value == null)
            {
                keys = new List<string>();
            }
            else
            {
                // Kopia do List<string>, nawet jeśli value jest tablicą
                keys = new List<string>(value);
            }
            RebuildCacheForKeys();
            RenderLabel();
        }
    }

    public string Format
    {
        get => format;
        set => SetFormat(value);
    }

    // ====== IActorValueEndpoint ======

    public string ActorId
    {
        get => actorId;
        set
        {
            actorId = value ?? string.Empty;
            TryRegister();
            RenderLabel();
        }
    }

    public event Action<IActorValueEndpoint, string, string, ValueOrigin> OnValueChanged;

    // ====== Wewnętrzny stan ======
    private readonly Dictionary<string, string> cache = new Dictionary<string, string>();
    private bool registered;

    private static readonly Regex TrailingPunctRegex =
        new Regex(@"[\s:,\-–—/\\\|\(\)\[\]\{\}]+$", RegexOptions.Compiled);

    private void Reset()
    {
        target = GetComponent<TMP_Text>();
    }

    private void Awake()
    {
        if (!target) target = GetComponent<TMP_Text>();
        RebuildCacheForKeys();
    }

    private void OnEnable()
    {
        TryRegister();
        RenderLabel();
    }

    private void OnDisable()
    {
        registered = false;
    }

    /// <summary>Ustaw aktora z zewnątrz (np. z kontekstu/sceny).</summary>
    public void SetActor(string id)
    {
        ActorId = id ?? string.Empty;
    }

    private void TryRegister()
    {
        if (registered) return;
        if (string.IsNullOrEmpty(actorId)) return;
        if (!bridge) return;

        bridge.TryRegister(this);
        registered = true;

        if (requestRefreshOnRegister)
            bridge.RefreshSinks(actorId);
    }

    // ---------- IActorValueEndpoint: implementacje ----------

    public bool CanAccept(string key)
    {
        if (string.IsNullOrEmpty(key) || keys == null) return false;
        // keys to List<string> – działa Contains
        return keys.Contains(key);
    }

    public string ReadValue(string key) => GetValue(key);

    public void WriteValue(string key, string value, ValueOrigin origin)
    {
        if (string.IsNullOrEmpty(key)) return;

        cache[key] = value ?? string.Empty;

        RenderLabel();

        // Jeżeli chcesz również powiadamiać słuchaczy:
        // OnValueChanged?.Invoke(this, key, cache[key], origin);
    }

    public string GetValue(string key)
    {
        if (string.IsNullOrEmpty(key)) return string.Empty;
        return cache.TryGetValue(key, out var v) ? (v ?? string.Empty) : string.Empty;
    }

    public void SetValue(string key, string value)
    {
        WriteValue(key, value, defaultOrigin);
    }

    // ---------- Pomocnicze ----------

    private void RebuildCacheForKeys()
    {
        // dbamy o spójność cache z listą keys (zachowując stare wartości jeśli istnieją)
        var snapshot = new Dictionary<string, string>(cache);
        cache.Clear();

        if (keys == null) return;

        for (int i = 0; i < keys.Count; i++)
        {
            var k = keys[i];
            if (string.IsNullOrEmpty(k)) continue;
            cache[k] = snapshot.TryGetValue(k, out var v) ? (v ?? "") : "";
        }
    }

    private void RenderLabel()
    {
        if (!target) return;

        string text;
        if (string.IsNullOrWhiteSpace(format))
        {
            if (keys == null || keys.Count == 0)
            {
                text = "";
            }
            else
            {
                var parts = new List<string>(keys.Count);
                for (int i = 0; i < keys.Count; i++)
                {
                    var k = keys[i];
                    parts.Add(GetValue(k));
                }
                text = string.Join(" ", parts);
            }
        }
        else
        {
            text = format;
            if (keys != null)
            {
                for (int i = 0; i < keys.Count; i++)
                {
                    var k = keys[i];
                    var v = GetValue(k);
                    text = text.Replace("{" + k + "}", v);
                }
            }
            text = Cleanup(text);
        }

        target.text = text;
    }

    private static string Cleanup(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        s = Regex.Replace(s, @"\s{2,}", " ");   // podwójne spacje
        s = TrailingPunctRegex.Replace(s, "");  // końcowa interpunkcja po pustych wstawkach
        return s.Trim();
    }

    // --------- Ułatwienia edycyjne / zgodność ---------

    /// <summary>Wygodny setter akceptujący listę stringów.</summary>
    public void SetKeys(IList<string> newKeys)
    {
        Keys = newKeys ?? Array.Empty<string>();
    }

    /// <summary>Wygodny setter akceptujący params-tablicę.</summary>
    public void SetKeys(params string[] newKeys)
    {
        Keys = newKeys ?? Array.Empty<string>();
    }

    public void SetFormat(string newFormat)
    {
        format = newFormat ?? "";
        RenderLabel();
    }
}
