using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class ActorBarController : MonoBehaviour
{
    [Header("UI")]
    public ScrollRect scroll;          // Scroll View (ScrollRect)
    public RectTransform content;      // Scroll View/Viewport/Content
    public GameObject actorCardPrefab; // PREFAB: ActorCardSlot (root) -> ActorCard (child with ActorCard.cs)

    [Header("Actor Sheet (spawn/reuse)")]
    [Tooltip("Prefab panelu ActorSheetPanel w Resources.")]
    public string actorSheetResourcePath = "Prefabs/UI/ActorSheetPanel";
    [Tooltip("Nazwa Canvasu docelowego. Jeśli pusta – weź pierwszy Canvas w scenie.")]
    public string modalCanvasName = "ModalCanvas";

    [System.Serializable]
    public class ActorInfo
    {
        public string actorName;
        public int hp = 10, hpMax = 10;
        public Sprite portrait;
        public Sprite[] sheetPages;
        public string sheetResourceFolder;
    }

    [Header("Demo (opcjonalnie)")]
    public bool useDemoOnStart = true;
    public ActorInfo[] demo;

    // runtime
    readonly List<GameObject> _cardGOs = new();
    public readonly List<ActorInfo> actors = new();

    // JEDNA instancja panelu (cache)
    ActorSheetPanelController _sheetPanel;

    void Start()
    {
        if (!actorCardPrefab)
        {
            Debug.LogError("[ActorBar] Brak actorCardPrefab (ActorCardSlot).");
            return;
        }
        if (!scroll) Debug.LogWarning("[ActorBar] Brak ScrollRect.");
        if (!content) Debug.LogWarning("[ActorBar] Brak Content (Viewport/Content).");

        if (scroll)
        {
            scroll.horizontal = true;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.inertia = true;
        }

        ClearBar();
        if (useDemoOnStart && demo != null && demo.Length > 0)
        {
            actors.AddRange(demo);
            BuildAll();
        }
    }

    // ---- Public API ---------------------------------------------------------

    public void SetActors(IEnumerable<ActorInfo> list)
    {
        ClearBar();
        actors.Clear();
        if (list != null) actors.AddRange(list);
        BuildAll();
    }

    public void AddActor(ActorInfo a)
    {
        if (a == null) return;
        actors.Add(a);
        CreateCard(a);
    }

    public void ClearBar()
    {
        if (content)
        {
            for (int i = content.childCount - 1; i >= 0; i--)
                Destroy(content.GetChild(i).gameObject);
        }
        _cardGOs.Clear();
    }

    // Wywoływane przez ActorCard.OnPointerClick
    public void OpenActorSheet(ActorInfo a)
    {
        var sheet = GetOrCreateActorSheetPanel_Reused();
        if (!sheet)
        {
            Debug.LogWarning("[ActorBar] Nie udało się utworzyć/znaleźć ActorSheetPanel.");
            return;
        }

        // pokaż
        sheet.gameObject.SetActive(true);
        var panel = sheet.GetComponent<UIPanel>();
        if (panel) panel.Show(true);

        // wypełnij danymi aktora
        sheet.Setup(a);
    }

    // ---- Inspector helpers (opcjonalne) ------------------------------------

    [ContextMenu("Populate Demo Now")]
    void PopulateDemoNow()
    {
        if (demo == null || demo.Length == 0) return;
        SetActors(demo);
    }

    [ContextMenu("Clear Bar Now")]
    void ClearBarNow()
    {
        SetActors((IEnumerable<ActorInfo>)null);
    }

    // ---- Internal -----------------------------------------------------------

    void BuildAll()
    {
        foreach (var a in actors)
            CreateCard(a);
    }

    // ActorBarController.cs
    ActorCard CreateCard(ActorInfo a)
    {
        var go = Instantiate(actorCardPrefab, content);
        go.name = $"Actor.{a.actorName}";
        _cardGOs.Add(go);

        var card = go.GetComponent<ActorCard>() ?? go.GetComponentInChildren<ActorCard>(true);
        if (!card)
        {
            Debug.LogWarning("[ActorBar] actorCardPrefab nie ma ActorCard.cs (nawet w dzieciach).");
            return null;
        }

        // 1) KONTEKST z roota – wymagany na prefabie
        var ctx = go.GetComponent<SimpleActorContextProvider>();
        if (ctx == null)
        {
            Debug.LogWarning($"[ActorBar] Brak SimpleActorContextProvider na roocie '{go.name}'. Dodaj go do prefab'u.");
        }
        else
        {
            ctx.SetActorId(a.actorName);
        }

        // 2) Teraz dopiero Bind (sinki znajdą ActorId przez GetComponentInParent)
        card.Bind(a, this);

        // 3) Dociągnij wartości do sinków
#if UNITY_2022_3_OR_NEWER
        var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(UnityEngine.FindObjectsInactive.Include);
#else
    var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif
        bridge?.RefreshSinks(a.actorName);

        return card;
    }


    ActorSheetPanelController GetOrCreateActorSheetPanel_Reused()
    {
        // 1) jeśli mamy zcache’owaną referencję – zwróć
        if (_sheetPanel != null) return _sheetPanel;

        // 2) spróbuj znaleźć istniejącą instancję w scenie (aktywna lub nie)
#if UNITY_2023_1_OR_NEWER
        _sheetPanel = UnityEngine.Object.FindFirstObjectByType<ActorSheetPanelController>(FindObjectsInactive.Include);
#else
        // starsze unity nie przeszukuje obiektów nieaktywnych FindObjectOfType
        var all = Resources.FindObjectsOfTypeAll<ActorSheetPanelController>();
        if (all != null && all.Length > 0) _sheetPanel = all[0];
#endif
        if (_sheetPanel != null) return _sheetPanel;

        // 3) jeśli nie ma – zinstancjuj z Resources
        var prefab = Resources.Load<GameObject>(actorSheetResourcePath);
        if (!prefab)
        {
            Debug.LogError("[ActorBar] Nie znaleziono prefabiu ActorSheetPanel pod Resources/" + actorSheetResourcePath);
            return null;
        }

        Transform parent = null;
        if (!string.IsNullOrEmpty(modalCanvasName))
        {
            var mc = GameObject.Find(modalCanvasName);
            if (mc) parent = mc.transform;
        }
        if (!parent)
        {
#if UNITY_2023_1_OR_NEWER
            var anyCanvas = UnityEngine.Object.FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);
#else
            var anyCanvas = UnityEngine.Object.FindObjectOfType<Canvas>();
#endif
            if (anyCanvas) parent = anyCanvas.transform;
        }

        var go = Instantiate(prefab, parent, false);
        go.name = "ActorSheetPanel";

        _sheetPanel = go.GetComponent<ActorSheetPanelController>();
        if (!_sheetPanel) Debug.LogError("[ActorBar] Prefab ActorSheetPanel nie ma ActorSheetPanelController.");

        return _sheetPanel;
    }
}
