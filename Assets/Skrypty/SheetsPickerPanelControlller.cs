using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SheetsPickerPanelController : MonoBehaviour
{
    [Header("UI")]
    public RectTransform libraryContent;         // ElementPane/Scroll/Viewport/Content
    public GameObject itemButtonPrefab;          // Button z dzieckiem "Icon", oraz "Label (1)/Label" na badge
    public Button btnClose;
    public Button btnClear;
    public Button btnApply;
    public TMP_InputField folderInput;           // opcjonalny input na folder

    [Header("Source")]
    [Tooltip("Folder względny względem Assets/Resources, np. 'Sheets/TestHero'.")]
    public string resourcesFolder = "Sheets";

    [Header("Item layout")]
    public Vector2 itemMinSize = new(160, 220);

    [Header("Grid")]
    public GridLayoutGroup grid;                 // na libraryContent
    public Vector2 gridCellSize = new(260f, 340f);
    public Vector2 gridSpacing = new(12f, 12f);
    public Vector2 iconPadding = new(12f, 12f);

    [Header("Library (left)")]
    public ScrollRect libraryScroll;             // ElementPane/Scroll

    [Header("Sequence (right) – source of truth")]
    public ScrollRect sequenceScroll;            // OrderPane/Scroll
    public RectTransform sequenceContent;        // OrderPane/Scroll/Viewport/Content

    [Header("Drag Layer")]
    [Tooltip("Pusta warstwa (RectTransform) nad UI, do unoszenia kafelków przy drag.")]
    public RectTransform dragLayer;

    [Header("Prefabs")]
    public GameObject sequenceItemPrefab;        // <- przypnij w Inspectorze (Twój SequenceItemPrefab)

    // runtime
    private ISheetsPickerCaller _caller;
    private readonly List<Sprite> _all = new();
    private readonly List<Sprite> _selected = new();

    // === API ===
    public void Open(ISheetsPickerCaller caller, string initialFolder)
    {
        _caller = caller;

        if (!string.IsNullOrWhiteSpace(initialFolder))
            resourcesFolder = initialFolder;

        if (folderInput)
            folderInput.SetTextWithoutNotify(resourcesFolder);

        gameObject.SetActive(true);
        BringToFront();
        RebuildList();
        PrefillRightFromCaller();   // <-- prefill z aktora
    }

    void Awake()
    {
        if (btnClose) btnClose.onClick.AddListener(() => gameObject.SetActive(false));
        if (btnClear) btnClear.onClick.AddListener(ClearSelection);
        if (btnApply) btnApply.onClick.AddListener(ApplySelection);

        if (folderInput)
            folderInput.onSubmit.AddListener(_ =>
            {
                if (!string.IsNullOrWhiteSpace(folderInput.text))
                    resourcesFolder = folderInput.text.Trim();
                RebuildList();
            });

        // Jeżeli nie przypięte w Inspektorze — spróbujmy odnaleźć
        if (!libraryContent && libraryScroll) libraryContent = libraryScroll.content;
        if (!sequenceContent && sequenceScroll) sequenceContent = sequenceScroll.content;

        // Fallback DragLayer
        if (!dragLayer)
        {
            var go = new GameObject("DragLayer", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(transform, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

            var cv = go.GetComponent<Canvas>();
            cv.overrideSorting = true;
            cv.sortingOrder = 9999; // nad UI panelu
            go.GetComponent<CanvasGroup>().blocksRaycasts = false;

            dragLayer = rt;
        }
    }

    void OnEnable()
    {
        if (grid)
        {
            grid.cellSize = gridCellSize;
            grid.spacing = gridSpacing;
        }

        if (folderInput && !string.IsNullOrWhiteSpace(folderInput.text))
            resourcesFolder = folderInput.text.Trim();

        foreach (var g in GetComponentsInChildren<CanvasGroup>(true))
        {
            g.alpha = 1f; g.interactable = true; g.blocksRaycasts = true;
        }

        RebuildList();
        BringToFront();
    }

    void BringToFront() => transform.SetAsLastSibling();

    [ContextMenu("Rebuild List Now")]
    public void RebuildList()
    {
        // 0) Grid – nadpisz z Inspektora
        if (grid != null)
        {
            grid.cellSize = gridCellSize;
            grid.spacing = gridSpacing;
        }

        // 1) sanity
        if (libraryContent == null || itemButtonPrefab == null)
        {
            Debug.LogWarning("[SheetsPicker] Brak libraryContent lub itemButtonPrefab.");
            return;
        }

        // 2) wyczyść UI + listy
        for (int i = libraryContent.childCount - 1; i >= 0; i--)
            Destroy(libraryContent.GetChild(i).gameObject);
        _all.Clear();
        _selected.Clear();

        // 3) ustal folder z inputu (jeśli jest)
        if ((resourcesFolder == null || resourcesFolder.Trim().Length == 0) && folderInput != null)
        {
            var txt = folderInput.text;
            if (!string.IsNullOrWhiteSpace(txt))
                resourcesFolder = txt.Trim();
        }

        // 4) wczytaj sprites z Resources (+ sub-sprite’y)
        var singles = Resources.LoadAll<Sprite>(resourcesFolder);
        if (singles != null && singles.Length > 0)
            foreach (var sp in singles) if (sp) _all.Add(sp);

        var textures = Resources.LoadAll<Texture2D>(resourcesFolder);
        if (textures != null && textures.Length > 0)
        {
            foreach (var tex in textures)
            {
                if (!tex) continue;
                var subs = Resources.LoadAll<Sprite>(resourcesFolder + "/" + tex.name);
                if (subs != null && subs.Length > 0)
                    foreach (var sp in subs) if (sp) _all.Add(sp);
            }
        }

        if (_all.Count == 0)
        {
            Debug.LogWarning("[SheetsPicker] Brak sprite’ów w Resources/" + resourcesFolder);
            return;
        }

        // 5) zbuduj kafelki biblioteki
        for (int i = 0; i < _all.Count; i++)
        {
            var s = _all[i];
            if (!s) continue;

            var go = Instantiate(itemButtonPrefab, libraryContent);
            go.name = "Sheet." + s.name;

            // CanvasGroup — odczaruj prefab
            var cg = EnsureComponent<CanvasGroup>(go) ?? go.AddComponent<CanvasGroup>();
            cg.alpha = 1f; cg.interactable = true; cg.blocksRaycasts = true;

            // Root: Button + Image
            var btn = go.GetComponent<Button>();
            var rootImg = EnsureComponent<Image>(go) ?? go.AddComponent<Image>();
            rootImg.raycastTarget = true;
            rootImg.type = Image.Type.Sliced;
            rootImg.color = new Color(1f, 1f, 1f, 0.08f);
            if (btn != null && btn.targetGraphic == null) btn.targetGraphic = rootImg;

            // DRAG — podłącz
            BindDragOnItem(go);

            // UI kafelka
            var iconTf = go.transform.Find("Icon");
            var iconImg = iconTf ? iconTf.GetComponent<Image>() : null;
            var labelTMP = go.GetComponentInChildren<TMP_Text>(true);

            if (iconImg)
            {
                iconImg.sprite = s;
                iconImg.preserveAspect = true;
                iconImg.color = Color.white;
                iconImg.raycastTarget = false;

                var iconRT = iconImg.transform as RectTransform;
                if (iconRT != null)
                {
                    iconRT.anchorMin = Vector2.zero;
                    iconRT.anchorMax = Vector2.one;
                    iconRT.offsetMin = iconPadding;
                    iconRT.offsetMax = new Vector2(-iconPadding.x, -iconPadding.y);
                }
            }
            if (labelTMP) labelTMP.text = s ? s.name : "Page";

            // payload do draga
            var drag = go.GetComponent<SheetItemDrag>();
            if (drag)
            {
                drag.iconImage = iconImg;
                drag.labelTMP = labelTMP;
                drag.assetNameOrPath = s ? s.name : (labelTMP ? labelTMP.text : go.name);
            }

            // rozmiar kafelki — LE pomaga Gridowi
            var rt = go.transform as RectTransform;
            if (rt != null)
            {
                var le = EnsureComponent<LayoutElement>(go) ?? go.AddComponent<LayoutElement>();
                le.minWidth = gridCellSize.x;
                le.minHeight = gridCellSize.y;
                le.preferredWidth = gridCellSize.x;
                le.preferredHeight = gridCellSize.y;

                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }

            // Badge (opcjonalnie)
            var badge = FindBadge(go.transform);
            if (badge != null)
            {
                badge.text = "";
                badge.raycastTarget = false;
            }

            // Klik — toggle zaznaczenia + kolor + numer
            if (btn != null)
            {
                btn.onClick.AddListener(() =>
                {
                    ToggleSelection(s);
                    bool isSel = _selected.Contains(s);
                    rootImg.color = isSel ? new Color(0f, 0.6f, 1f, 0.18f)
                                          : new Color(1f, 1f, 1f, 0.08f);
                    if (badge != null)
                        badge.text = isSel ? (_selected.IndexOf(s) + 1).ToString() : "";
                });
            }
        }
    }

    void ToggleSelection(Sprite s)
    {
        if (!s) return;

        if (!_selected.Contains(s)) _selected.Add(s);
        else _selected.Remove(s);

        // odśwież wizual lewego panelu
        for (int i = 0; i < libraryContent.childCount; i++)
        {
            var rt = libraryContent.GetChild(i);
            if (!rt) continue;

            var img = rt.GetComponent<Image>();
            var badge = FindBadge(rt);

            // sprite z kafelka:
            Sprite spr = null;
            var iconTf = rt.Find("Icon");
            if (iconTf)
            {
                var iconImg = iconTf.GetComponent<Image>();
                if (iconImg) spr = iconImg.sprite;
            }

            bool isSel = (spr != null) && _selected.Contains(spr);
            if (img) img.color = isSel ? new Color(0f, 0.6f, 1f, 0.18f) : new Color(1f, 1f, 1f, 0.08f);
            if (badge) badge.text = isSel ? (_selected.IndexOf(spr) + 1).ToString() : "";
        }
    }

    void ClearSelection()
    {
        _selected.Clear();
        ClearLibrarySelectionUI();
        ClearSequenceUI();

        // (zachowawczo) jeszcze raz resetuj kolory/numerki w lewym
        for (int i = 0; i < libraryContent.childCount; i++)
        {
            var rt = libraryContent.GetChild(i);
            if (!rt) continue;

            var img = rt.GetComponent<Image>();
            if (img) img.color = new Color(1f, 1f, 1f, 0.08f);

            var badge = FindBadge(rt);
            if (badge) badge.text = "";
        }
    }

    /// <summary>
    /// APPLY = prawy panel jest źródłem prawdy.
    /// Czyta kolejność elementów z prawego contentu i nadpisuje sheety aktora.
    /// </summary>
    void ApplySelection()
    {
        if (_caller == null) { gameObject.SetActive(false); return; }

        var sprites = ReadSequenceSprites() ?? new List<Sprite>();
        _caller.SetSheets(sprites.ToArray(), /*resourceFolder*/ null);

        gameObject.SetActive(false);
    }

    // ==== PREFILL / POPULATE PRAWEGO PANELU ====
    void PrefillRightFromCaller()
    {
        if (_caller == null || sequenceContent == null)
        {
            Debug.Log("[SheetsPicker] PrefillRightFromCaller: brak _caller lub sequenceContent.");
            return;
        }

        var pages = _caller.GetCurrentSheets();
        if (pages == null || pages.Length == 0)
        {
            Debug.Log("[SheetsPicker] Prefill: caller zwrócił 0 stron — prawy panel pozostaje pusty.");
            ClearSequenceUI(); // żeby nie zostały śmieci ze starej instancji
            return;
        }

        Debug.Log($"[SheetsPicker] Prefill: wczytuję {pages.Length} stron do prawego panelu.");
        PopulateSequence(pages);
    }


    void PopulateSequence(Sprite[] pages)
    {
        // wyczyść prawy panel
        for (int i = sequenceContent.childCount - 1; i >= 0; i--)
            Destroy(sequenceContent.GetChild(i).gameObject);

        if (pages == null || pages.Length == 0 || sequenceItemPrefab == null) return;

        for (int i = 0; i < pages.Length; i++)
            CreateSequenceItem(pages[i], /*insertIndex:*/ i);
    }

    void CreateSequenceItem(Sprite sprite, int insertIndex = -1)
    {
        if (!sequenceContent || sequenceItemPrefab == null) return;

        var item = Instantiate(sequenceItemPrefab, sequenceContent);
        if (insertIndex >= 0) item.transform.SetSiblingIndex(insertIndex);

        // Widok (ikona + tytuł)
        var view = item.GetComponent<SeqItemView>();
        if (view != null)
            view.Setup(sprite, sprite ? sprite.name : "Page", /*id*/ sprite ? sprite.name : null);

        // Reorder (runtime wiring)
        var re = item.GetComponent<SeqItemReorder>() ?? item.AddComponent<SeqItemReorder>();
        re.sequenceContent = sequenceContent;
        re.dragLayer = dragLayer;
        re.parentScroll = sequenceScroll;
        re.dropZoneRect = sequenceScroll ? sequenceScroll.viewport : sequenceContent;

        // łapanie myszą
        var cg = item.GetComponent<CanvasGroup>() ?? item.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = true;

        var rootImg = item.GetComponent<Image>();
        if (rootImg) rootImg.raycastTarget = true;

        LayoutRebuilder.ForceRebuildLayoutImmediate(sequenceContent);
    }

    // --- helpers ---
    TMP_Text FindBadge(Transform root)
    {
        if (!root) return null;

        var tr = root.Find("Badge");
        if (tr)
        {
            var t = tr.GetComponent<TMP_Text>();
            if (t) return t;
        }
        tr = root.Find("Label (1)/Label");
        if (tr)
        {
            var t = tr.GetComponent<TMP_Text>();
            if (t) return t;
        }
        tr = root.Find("Label/Label");
        if (tr)
        {
            var t = tr.GetComponent<TMP_Text>();
            if (t) return t;
        }
        return null;
    }

    static T EnsureComponent<T>(GameObject go) where T : Component
    {
        if (!go.TryGetComponent<T>(out var c)) c = go.AddComponent<T>();
        return c;
    }

    public void BindDragOnItem(GameObject itemGO)
    {
        if (!itemGO) return;

        var drag = itemGO.GetComponent<SheetItemDrag>();
        if (!drag) drag = itemGO.AddComponent<SheetItemDrag>();

        drag.dragLayer = dragLayer;
        drag.libraryContent = libraryContent;
        drag.sequenceContent = sequenceContent;
        drag.scrollRect = libraryScroll;

        drag.returnOnDropOutside = true;
        drag.scaleOnDrag = 1.05f;
    }

    /// <summary>Zbiera Sprites z dzieci prawego panelu (Sequence) od góry do dołu.</summary>
    List<Sprite> ReadSequenceSprites()
    {
        var list = new List<Sprite>();
        if (!sequenceContent) return list;

        for (int i = 0; i < sequenceContent.childCount; i++)
        {
            var child = sequenceContent.GetChild(i);
            var view = child.GetComponent<SeqItemView>();
            if (!view) continue;

            var sp = view.icon ? view.icon.sprite : null;
            if (sp) list.Add(sp);
        }
        return list;
    }

    void ClearLibrarySelectionUI()
    {
        _selected.Clear();

        if (!libraryContent) return;

        for (int i = 0; i < libraryContent.childCount; i++)
        {
            var rt = libraryContent.GetChild(i);
            if (!rt) continue;

            var img = rt.GetComponent<Image>();
            if (img) img.color = new Color(1f, 1f, 1f, 0.08f);

            var badge = FindBadge(rt);
            if (badge) badge.text = "";
        }
    }

    void ClearSequenceUI()
    {
        if (!sequenceContent) return;

        for (int i = sequenceContent.childCount - 1; i >= 0; i--)
            Destroy(sequenceContent.GetChild(i).gameObject);

        LayoutRebuilder.ForceRebuildLayoutImmediate(sequenceContent);
        Canvas.ForceUpdateCanvases();
    }
}
