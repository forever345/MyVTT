using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class InitiativeBarController : MonoBehaviour
{
    private const bool LOG_UI = false;

    // ===== UI =====
    [Header("UI")]
    public Button btnPrev;
    public Button btnNext;
    public Button btnStartStop;     // Start / Stop
    public TMP_Text roundLabel;

    public Button btnRefreshTies;   // "Przetasuj remisy"
    public Toggle tglManualOrder;   // "Tryb ręczny" (drag&drop on/off)

    public ScrollRect scroll;
    public RectTransform content;   // Scroll/Viewport/Content
    public GameObject chipPrefab;   // Prefab z InitChipView (+ InitChipDragHandler)

    // ===== Data =====
    [Header("Data")]
    public ActorsRegistry actorsRegistry;

    // ===== Populate options =====
    [Header("Populate")]
    public bool populateOnStart = true;
    public bool preferRegistryOverDemo = true;
    public bool enableDemoFallback = true;

    // ===== Demo =====
    [Header("Demo (opcjonalnie)")]
    public string[] demoNames = { "Alia", "Borin", "Clerk", "Drake" };
    public int[] demoInit = { 15, 12, 9, 18 };
    public int[] demoHp = { 12, 18, 10, 16 };
    public int[] demoHpMax = { 20, 18, 12, 20 };

    [Header("Order")]
    public bool highestOnLeft = true; // true = najwyższa po lewej; false = po prawej

    // ===== Events =====
    [Serializable]
    public class TurnChangedEvent : UnityEngine.Events.UnityEvent<string, int, int> { } // (name, round, index)
    [Header("Events")]
    public TurnChangedEvent OnTurnChanged;

    // ===== Input =====
    [Header("Input")]
    public bool enableShortcuts = true;
    public bool scrollWithMouseWheel = true;
    [Range(0.01f, 0.5f)] public float wheelScrollSpeed = 0.08f;

    // ===== Fallback style =====
    [Header("Fallback Style")]
    public float activeScale = 1.06f;
    public float normalScale = 1.00f;

    [Header("Manual Toggle Style")]
    public Graphic manualToggleTarget;               // np. Image tła przy toggle
    public Color manualOnColor = new Color(1f, 0.9f, 0.4f, 1f); // lekko żółty
    public Color manualOffColor = Color.white;

    // Idempotencja inicjatywy – ostatnia znana wartość dla aktora
    private readonly Dictionary<string, int> _lastPushedInit = new Dictionary<string, int>(System.StringComparer.Ordinal);

    // ===== Internal =====
    [Serializable]
    public class Entry
    {
        public string name;
        public int initiative;
        public Entry(string name, int initiative) { this.name = name; this.initiative = initiative; }
    }

    class ChipRefs
    {
        public RectTransform rt;
        public InitChipView view;
        public InitChipDragHandler drag;
        public Entry data;
    }

    readonly List<ChipRefs> chips = new();
    int activeIndex = -1;
    int round = 1;
    bool combatActive = false;
    bool manualOrder = false;

    System.Random rng = new System.Random(); // do tasowania remisów

    // ===== Unity =====
    void OnEnable()
    {
#if UNITY_2022_3_OR_NEWER
        var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(UnityEngine.FindObjectsInactive.Include);
#else
        var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif
        if (bridge) bridge.OnActorRenamed += HandleActorRenamed;
    }

    void OnDisable()
    {
#if UNITY_2022_3_OR_NEWER
        var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(UnityEngine.FindObjectsInactive.Include);
#else
        var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif
        if (bridge) bridge.OnActorRenamed -= HandleActorRenamed;
    }

    void Start()
    {
        if (btnPrev) btnPrev.onClick.AddListener(() => Step(-1));
        if (btnNext) btnNext.onClick.AddListener(() => Step(+1));
        if (btnStartStop) btnStartStop.onClick.AddListener(ToggleCombat);

        if (btnRefreshTies) btnRefreshTies.onClick.AddListener(RefreshSortWithRandomTies);
        if (tglManualOrder)
        {
            tglManualOrder.onValueChanged.AddListener(SetManualOrder);
            manualOrder = tglManualOrder.isOn;

            if (manualToggleTarget) manualToggleTarget.color = manualOrder ? manualOnColor : manualOffColor;
            if (tglManualOrder.targetGraphic) tglManualOrder.targetGraphic.color = manualOrder ? manualOnColor : manualOffColor;
        }

        if (populateOnStart)
        {
            var list = BuildEntriesPreferRegistry();
            if (list.Count > 0)
                SetEntries(list);
        }

        UpdateHeaderUI();
    }

    void Update()
    {
        if (!Application.isFocused) return;

        if (scrollWithMouseWheel && scroll != null)
        {
            if (RectTransformUtility.RectangleContainsScreenPoint(scroll.transform as RectTransform, Input.mousePosition))
            {
                float delta = Input.mouseScrollDelta.y;
                if (Mathf.Abs(delta) > 0.01f)
                {
                    float p = scroll.horizontalNormalizedPosition;
                    p -= delta * wheelScrollSpeed;
                    scroll.horizontalNormalizedPosition = Mathf.Clamp01(p);
                }
            }
        }

        if (enableShortcuts && !manualOrder)
        {
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
                Step(-1);

            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
                Step(+1);

            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.S))
                ToggleCombat();
        }
    }

    // ===== Public API =====
    public void SetEntries(List<Entry> entries)
    {
        ClearAllChips();

        foreach (var e in entries)
            CreateChip(e);

        LayoutRebuild();

        activeIndex = (chips.Count > 0) ? 0 : -1;
        round = 1;
        combatActive = false;

        // startowo – sort i randomizacja remisów
        ResortByInitiative(randomizeTies: true);

        UpdateHeaderUI();
        RefreshHighlight();
        EnsureActiveVisible();
    }

    public void AddOrUpdate(Entry e)
    {
        int idx = chips.FindIndex(c => c.data.name == e.name);
        if (idx >= 0)
        {
            chips[idx].data.name = e.name;
            chips[idx].data.initiative = e.initiative;

            // KONWERSJA: ActorRuntime -> ActorInfo
            ActorBarController.ActorInfo actorInfo = null;
            if (actorsRegistry != null)
            {
                var rt = actorsRegistry.GetByName(e.name);
                actorInfo = FromRuntime(rt);
            }

            if (chips[idx].view != null)
            {
                if (actorInfo != null) chips[idx].view.Bind(actorInfo, e.initiative);
                else chips[idx].view.BindLite(e.name, e.initiative, 0, 0);
            }
        }
        else
        {
            CreateChip(e);
            LayoutRebuild();
        }

        if (combatActive && !manualOrder) ResortByInitiative(randomizeTies: true);

        // Idempotentny push (zatrzyma duplikaty)
        MaybePushInitiative(e.name, e.initiative);

        if (LOG_UI) Debug.Log($"[InitBar] Chip spawn/update for '{e.name}' -> init={e.initiative}");

        RefreshHighlight();
    }

    public void Remove(string name)
    {
        int idx = chips.FindIndex(c => c.data.name == name);
        if (idx < 0) return;

        var go = chips[idx].rt ? chips[idx].rt.gameObject : null;
        chips.RemoveAt(idx);
        if (go) Destroy(go);

        if (chips.Count == 0) { activeIndex = -1; round = 1; combatActive = false; }
        else if (activeIndex >= chips.Count) activeIndex = chips.Count - 1;

        LayoutRebuild();
        UpdateHeaderUI();
        RefreshHighlight();
        EnsureActiveVisible();
    }

    public void RemoveActive(bool alsoFromRegistry = true)
    {
        var e = GetActiveEntry();
        if (e == null) return;

        // usuń z paska inicjatywy
        Remove(e.name);

        // usuń z registry (jeśli chcemy i jeśli jest)
        if (alsoFromRegistry && actorsRegistry != null)
            actorsRegistry.RemoveByName(e.name);

        // odśwież UI
        RefreshHighlight();
        EnsureActiveVisible();
        UpdateHeaderUI();
    }

    public void StartCombat()
    {
        if (chips.Count == 0) return;
        combatActive = true;
        round = 1;
        if (!manualOrder) ResortByInitiative(randomizeTies: true);
        activeIndex = 0;
        UpdateHeaderUI();
        RefreshHighlight();
        EnsureActiveVisible();
        FireTurnEvent();
    }

    public void StopCombat()
    {
        combatActive = false;
        UpdateHeaderUI();
    }

    public void ToggleCombat()
    {
        if (combatActive) StopCombat();
        else StartCombat();
    }

    public void Step(int dir)
    {
        if (chips.Count == 0) return;

        int prev = activeIndex;
        activeIndex = (activeIndex + dir + chips.Count) % chips.Count;

        if (combatActive)
        {
            if (dir > 0 && activeIndex == 0) round++;
            else if (dir < 0 && prev == 0) round = Mathf.Max(1, round - 1);
        }

        UpdateHeaderUI();
        RefreshHighlight();
        EnsureActiveVisible();
        FireTurnEvent();
    }

    public Entry GetActiveEntry()
    {
        if (activeIndex < 0 || activeIndex >= chips.Count) return null;
        return chips[activeIndex].data;
    }

    // ===== Populate helpers =====
    List<Entry> BuildEntriesPreferRegistry()
    {
        var list = new List<Entry>();
        bool hasRegistry = (actorsRegistry != null && actorsRegistry.actors != null && actorsRegistry.actors.Count > 0);
        if (preferRegistryOverDemo && hasRegistry) return BuildEntriesFromRegistry();
        if (enableDemoFallback && demoNames != null && demoNames.Length > 0) return BuildEntriesFromDemo();
        return list;
    }

    List<Entry> BuildEntriesFromRegistry()
    {
        var list = new List<Entry>();
        if (actorsRegistry == null || actorsRegistry.actors == null) return list;
        foreach (var a in actorsRegistry.actors)
        {
            if (a == null || string.IsNullOrEmpty(a.name)) continue;
            int init = UnityEngine.Random.Range(1, 21);
            list.Add(new Entry(a.name, init));
        }
        return list;
    }

    List<Entry> BuildEntriesFromDemo()
    {
        var list = new List<Entry>();
        if (demoNames == null) return list;
        for (int i = 0; i < demoNames.Length; i++)
        {
            int init = (i < demoInit.Length) ? demoInit[i] : UnityEngine.Random.Range(1, 21);
            list.Add(new Entry(demoNames[i], init));
        }
        return list;
    }

    [ContextMenu("Populate From Registry (Replace)")]
    public void PopulateFromRegistry()
    {
        var list = BuildEntriesFromRegistry();
        SetEntries(list);
    }

    // ===== Internals =====
    void CreateChip(Entry e)
    {
        var go = Instantiate(chipPrefab, content.transform);
        go.name = $"Chip.{e.name}";

        var chip = new ChipRefs
        {
            rt = go.GetComponent<RectTransform>(),
            view = go.GetComponent<InitChipView>(),
            drag = go.GetComponent<InitChipDragHandler>(),
            data = e
        };

        if (chip.drag != null)
        {
            chip.drag.Bind(this);                  // <- USTAW owner + content + CanvasGroup
            chip.drag.enabled = manualOrder;       // <- spójny stan z toggle
        }

        // 1) KONTEKST AKTORA
        var ctx = go.GetComponent<SimpleActorContextProvider>() ?? go.AddComponent<SimpleActorContextProvider>();
        ctx.SetActorId(e.name);

        // 1a) DOPISZ actorId do lokalnych sinków (żeby nie zostały z actor='')
        foreach (var s in go.GetComponentsInChildren<TMPTextSinkEndpoint>(true))
            s.SetActor(e.name);

        // 2) (opcjonalne) bind runtime
        ActorBarController.ActorInfo actorInfo = null;
        if (actorsRegistry != null)
        {
            var rt = actorsRegistry.GetByName(e.name);
            actorInfo = FromRuntime(rt);
        }
        if (chip.view != null)
        {
            if (actorInfo != null) chip.view.Bind(actorInfo, e.initiative);
            else
            {
                int hp = 0, max = 0;
                int iDemo = System.Array.IndexOf(demoNames, e.name);
                if (iDemo >= 0)
                {
                    if (iDemo < demoHp.Length) hp = demoHp[iDemo];
                    if (iDemo < demoHpMax.Length) max = demoHpMax[iDemo];
                }
                chip.view.BindLite(e.name, e.initiative, hp, max);
            }
        }

        chips.Add(chip);

        // Pchnięcie inicjatywy do SSOT (idempotentnie) + odświeżenie sinków
        MaybePushInitiative(e.name, e.initiative);
    }

    /// <summary>
    /// Odświeża portrety/nazwy/HP chipów na podstawie ActorsRegistry,
    /// zachowując kolejność, activeIndex, rundę i wartości inicjatywy.
    /// </summary>
    public void RefreshViewsFromRegistry()
    {
        if (actorsRegistry == null) { LayoutRebuild(); return; }

        for (int i = 0; i < chips.Count; i++)
        {
            var c = chips[i];
            if (c == null) continue;

            ActorBarController.ActorInfo actorInfo = null;
            var rt = actorsRegistry.GetByName(c.data.name);
            if (rt != null)
                actorInfo = FromRuntime(rt);

            if (c.view != null)
            {
                if (actorInfo != null)
                    c.view.Bind(actorInfo, c.data.initiative);
                else
                    c.view.BindLite(c.data.name, c.data.initiative, 0, 0);
            }
        }

        LayoutRebuild();
    }

    void RefreshHighlight()
    {
        for (int i = 0; i < chips.Count; i++)
        {
            bool isActive = (i == activeIndex);
            var c = chips[i];
            if (c.view != null) c.view.SetActiveVisual(isActive);
            else c.rt.localScale = Vector3.one * (isActive ? activeScale : normalScale);
        }
    }

    void EnsureActiveVisible()
    {
        if (scroll == null || activeIndex < 0 || activeIndex >= chips.Count) return;
        Canvas.ForceUpdateCanvases();

        var child = chips[activeIndex].rt;
        var viewport = scroll.viewport;
        var contentRT = content;

        float viewportWidth = viewport.rect.width;
        float contentWidth = contentRT.rect.width;
        if (contentWidth <= 0.0001f) return;

        float childCenterX = -child.anchoredPosition.x;
        float targetContentX = Mathf.Clamp(childCenterX - viewportWidth * 0.5f, 0f, Mathf.Max(0.0001f, contentWidth - viewportWidth));
        float t = (contentWidth <= viewportWidth) ? 0f : targetContentX / (contentWidth - viewportWidth);

        scroll.horizontalNormalizedPosition = t;
    }

    public void RefreshSortWithRandomTies()
    {
        if (manualOrder) return; // w trybie ręcznym nie sortujemy automatycznie
        ResortByInitiative(randomizeTies: true);
        RefreshHighlight();
        EnsureActiveVisible();
    }

    void ResortByInitiative(bool randomizeTies)
    {
        // sort malejąco po inicjatywie
        chips.Sort((a, b) => b.data.initiative.CompareTo(a.data.initiative));

        // remisy: potasuj w grupach równych wartości
        if (randomizeTies)
        {
            int i = 0;
            while (i < chips.Count)
            {
                int j = i + 1;
                int ini = chips[i].data.initiative;
                while (j < chips.Count && chips[j].data.initiative == ini) j++;

                if (j - i > 1) ShuffleRange(i, j); // potasuj [i, j)
                i = j;
            }
        }

        // ustaw kolejność w Content
        for (int k = 0; k < chips.Count; k++)
        {
            int sib = highestOnLeft ? k : (chips.Count - 1 - k);
            chips[k].rt.SetSiblingIndex(sib);
        }

        LayoutRebuild();
    }

    void ShuffleRange(int start, int end)
    {
        // Fisher–Yates w [start, end)
        for (int n = end - 1; n > start; n--)
        {
            int k = rng.Next(start, n + 1);
            (chips[n], chips[k]) = (chips[k], chips[n]);
        }
    }

    void LayoutRebuild()
    {
        if (content) LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        Canvas.ForceUpdateCanvases();
    }

    void ClearAllChips()
    {
        foreach (var c in chips)
            if (c != null && c.rt) Destroy(c.rt.gameObject);

        chips.Clear();
        activeIndex = -1;
        round = 1;
        combatActive = false;
    }

    void UpdateHeaderUI()
    {
        if (roundLabel) roundLabel.text = combatActive ? $"Round {round}" : "—";
        if (btnStartStop)
        {
            var t = btnStartStop.GetComponentInChildren<TMP_Text>();
            if (t) t.text = combatActive ? "Stop" : "Start";
        }
    }

    void FireTurnEvent()
    {
        var e = GetActiveEntry();
        if (e != null) OnTurnChanged?.Invoke(e.name, round, activeIndex);
    }

    // ===== Tryb ręczny =====
    public void SetManualOrder(bool on)
    {
        manualOrder = on;

        // włącz/wyłącz drag na chipach
        foreach (var c in chips)
            if (c.drag) c.drag.enabled = manualOrder;

        // po wyjściu z trybu ręcznego można odświeżyć sort (bez losowania remisów)
        if (!manualOrder && combatActive)
        {
            ResortByInitiative(randomizeTies: false);
            RefreshHighlight();
            EnsureActiveVisible();
        }

        // ustaw kolor podświetlenia toggle'a
        if (manualToggleTarget) manualToggleTarget.color = on ? manualOnColor : manualOffColor;
        if (tglManualOrder && tglManualOrder.targetGraphic)
            tglManualOrder.targetGraphic.color = on ? manualOnColor : manualOffColor;
    }

    // Wywoływane przez drag handler po zmianie indeksu
    public void ApplySiblingOrderFromHierarchy()
    {
        // zaktualizuj listę chips wg kolejności w Content
        chips.Sort((a, b) => a.rt.GetSiblingIndex().CompareTo(b.rt.GetSiblingIndex()));
        // przelicz activeIndex
        if (activeIndex >= 0 && activeIndex < chips.Count)
        {
            var active = chips[activeIndex];
            activeIndex = chips.IndexOf(active);
        }
        RefreshHighlight();
    }

    public void RenameEntry(string oldName, string newName)
    {
        if (string.IsNullOrWhiteSpace(oldName) || string.IsNullOrWhiteSpace(newName)) return;

        // znajdź chipa po starej nazwie (po danych Entry)
        int idx = chips.FindIndex(c => c.data.name == oldName);
        if (idx < 0) return;

        var c = chips[idx];

        // 1) podmień nazwę w danych
        c.data.name = newName;

        // 2) zaktualizuj nazwę GameObjectu chipa (dla porządku w hierarchii)
        if (c.rt && c.rt.gameObject)
            c.rt.gameObject.name = $"Chip.{newName}";

        // 3) odśwież widok chipa (spróbuje pobrać ActorInfo z registry)
        ActorBarController.ActorInfo actorInfo = null;
        if (actorsRegistry != null)
        {
            var rt = actorsRegistry.GetByName(newName);
            actorInfo = FromRuntime(rt);
        }

        if (c.view != null)
        {
            if (actorInfo != null)
                c.view.Bind(actorInfo, c.data.initiative); // Bind ustawi też ctx.SetActorId(newName) + RefreshSinks
            else
                c.view.BindLite(newName, c.data.initiative, 0, 0);
        }

        // przepnij też lokalne sinki tekstowe (gdyby były)
        var ctx = c.rt ? c.rt.GetComponent<SimpleActorContextProvider>() : null;
        ctx?.SetActorId(newName);
        foreach (var s in c.rt ? c.rt.GetComponentsInChildren<TMPTextSinkEndpoint>(true) : Array.Empty<TMPTextSinkEndpoint>())
            s.SetActor(newName);

        // 4) jeśli ten chip jest aktywny – wyemituje event z nową nazwą
        if (idx == activeIndex)
            FireTurnEvent();
    }

    // ===== Rename handler z Bridge =====
    private void HandleActorRenamed(string oldId, string newId)
    {
        if (string.IsNullOrWhiteSpace(oldId) || string.IsNullOrWhiteSpace(newId)) return;
        if (string.Equals(oldId, newId, StringComparison.Ordinal)) return;

        // przepnij wpis w pasku
        RenameEntry(oldId, newId);

        // przepnij cache inicjatywy (idempotencja pushów)
        if (_lastPushedInit.TryGetValue(oldId, out var last))
        {
            _lastPushedInit.Remove(oldId);
            _lastPushedInit[newId] = last;
        }

        // opcjonalnie szybkie odświeżenie z registry
        RefreshViewsFromRegistry();

        // zostaw sort/kolejność/rundę bez zmian
        RefreshHighlight();
        EnsureActiveVisible();

#if UNITY_EDITOR
        Debug.Log($"[InitBar] Rename handled: '{oldId}' → '{newId}'");
#endif
    }

    // ===== Mostek push → SSOT + sinks (idempotentny) =====
    void MaybePushInitiative(string actorId, int initiative)
    {
        if (string.IsNullOrWhiteSpace(actorId)) return;

        if (_lastPushedInit.TryGetValue(actorId, out var last) && last == initiative)
        {
            if (LOG_UI) Debug.Log($"[InitBar] Skip duplicate initiative for '{actorId}' ({initiative})");
            return;
        }

#if UNITY_2022_3_OR_NEWER
        var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(UnityEngine.FindObjectsInactive.Include);
#else
        var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif
        if (bridge == null) return;

        // SSOT-first
        bridge.Push(actorId, SheetKeys.Initiative, initiative.ToString(), ValueOrigin.Runtime);
        bridge.RefreshSinks(actorId);

        _lastPushedInit[actorId] = initiative;

        if (LOG_UI) Debug.Log($"[InitBar] Pushed initiative for '{actorId}' -> {initiative}");
    }

    // ===== Adapter: ActorRuntime -> ActorBarController.ActorInfo =====
    static ActorBarController.ActorInfo FromRuntime(ActorRuntime rt)
    {
        if (rt == null) return null;
        var info = new ActorBarController.ActorInfo();

        // name
        string nm = rt.gameObject ? rt.gameObject.name : null;
        try
        {
            var t = rt.GetType();
            var f = t.GetField("displayName") ?? t.GetField("actorName");
            var p = t.GetProperty("displayName") ?? t.GetProperty("actorName");
            if (f != null) nm = f.GetValue(rt) as string ?? nm;
            else if (p != null) nm = p.GetValue(rt, null) as string ?? nm;
        }
        catch { }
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
        catch { }
        info.hp = hp;
        info.hpMax = Mathf.Max(hpMax, 1);

        // portrait
        try
        {
            var t = rt.GetType();
            var fPortrait = t.GetField("portrait") ?? t.GetField("_portrait");
            var pPortrait = t.GetProperty("portrait") ?? t.GetProperty("Portrait");
            if (fPortrait != null) info.portrait = fPortrait.GetValue(rt) as Sprite;
            else if (pPortrait != null) info.portrait = pPortrait.GetValue(rt, null) as Sprite;
        }
        catch { }

        return info;
    }

    // ===== Drobne pomocnicze =====
    static void PushInitiative(string actorId, int ini)
    {
#if UNITY_2022_3_OR_NEWER
        var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(UnityEngine.FindObjectsInactive.Include);
#else
        var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif
        if (bridge == null || string.IsNullOrWhiteSpace(actorId)) return;

        bridge.Push(actorId, SheetKeys.Initiative, ini.ToString(), ValueOrigin.Runtime);
        bridge.RefreshSinks(actorId); // label "{Name}: {Initiative}" zaskoczy od razu
    }
}
