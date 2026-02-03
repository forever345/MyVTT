using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class CompendiumPanelController : MonoBehaviour
{
    [Header("Core / Panel")]
    [SerializeField] private UIPanel panel;                      // CompendiumPanel (UIPanel)
    [SerializeField] private GameObject backdrop;                // opcjonalnie

    [Header("Header")]
    [SerializeField] private GameObject loadingSpinner;          // Header/LoadingSpinner
    [SerializeField] private TMP_Text title;                     // Header/Title
    [SerializeField] private Button btnClose;                    // Header/Btn.Close

    [Header("Body / Left")]
    [SerializeField] private RectTransform leftDrawer;           // Body/LeftDrawer

    [Header("Body / Main Page Viewport")]
    [SerializeField] private ScrollRect scroll;                  // Body/MainPageViewport/ScrollView
    [SerializeField] private RectTransform viewport;             // .../Viewport
    [SerializeField] private RectTransform content;              // .../Content
    [SerializeField] private RectTransform pageRoot;             // .../Content/PageRoot
    [SerializeField] private Image pageImage;                    // .../PageRoot/PageImage  (UI.Image!)
    [SerializeField] private RectTransform overlaysRoot;         // .../PageRoot/OverlaysRoot

    [Header("Toolbox / View Controls")]
    [SerializeField] private Toggle tglLeftDrawer;               // Toolbox/tgl.LeftDrawer
    [SerializeField] private Button btnRstZoom;                  // Toolbox/Btn.RstZoom
    [SerializeField] private Button btnFitWidth;                 // Toolbox/Btn.FitWidth  (na razie Fit Page)
    [SerializeField] private Button btnFitHeight;                // Toolbox/Btn.FitHeight (na razie Fit Page)

    [Header("Toolbox / Sources")]
    [SerializeField] private TMP_InputField inpSearchSources;    // Toolbox/inp.SearchSources
    [SerializeField] private RectTransform searchSourcesField;   // kontener inputa (do ewent. pozycjonowania dropdownu)
    [SerializeField] private GameObject dropdownSources;         // Toolbox/Dropdown.Sources (root)
    [SerializeField] private ScrollRect dropdownSourcesScroll;   // .../ScrollView
    [SerializeField] private RectTransform dropdownSourcesContent;// .../Content
    [SerializeField] private Button btnOpenSource;               // Toolbox/Btn.OpenSource

    [Header("Toolbox / In-PDF Search")]
    [SerializeField] private TMP_InputField inpPageSearchID;     // Toolbox/inp.SearchID (szukanie w PDF – później)

    [Header("Footer / Pager")]
    [SerializeField] private Button btnPrev;                     // Footer/Btn.Prev
    [SerializeField] private TMP_InputField inpPageCounter;      // Footer/PageCounter (TMP_InputField)
    [SerializeField] private Button btnNext;                     // Footer/Btn.Next

    [Header("Helpers")]
    [SerializeField] private SheetZoomController zoomController; // ma sterować ScrollRect + PageRoot
    [SerializeField] private ScrollRectDragPan dragPan;          // wygodny „hand tool”

    [Header("Source / Provider")]
    [SerializeField] private string hardcodedPdfPath = "WFRP2ed/WFRP2ed.pdf"; // na start „na sztywno”
    [SerializeField] private string pdfRoot = @"Z:/UnityProjects/MyVTT/Assets/Resources/CompendiumResources"; // root na przyszłość (Settings)
    [SerializeField] private PdfiumSourceProvider pdfProviderBehaviour; // konkretny typ

    // --- Runtime ---
    private IPdfSourceProvider pdf;
    private string currentSource;        // ścieżka lub ID
    private int page = 1;
    private int pageCount = 0;
    private bool isLoading = false;

    // Prosty cache sprite'ów stron
    private readonly System.Collections.Generic.Dictionary<int, Sprite> pageCache =
        new System.Collections.Generic.Dictionary<int, Sprite>();

    // ================= PUBLIC API (MVP) =================

    public void OpenCurrentHardcoded()
    {
        Open(hardcodedPdfPath, 1);
    }

    public void Open(string sourcePathOrId, int? startPage = null)
    {
        EnsureProvider();

        currentSource = sourcePathOrId;
        if (pdf == null)
        {
            Debug.LogWarning("[Compendium] Brak IPdfSourceProvider – nie mogę załadować PDF.");
            ApplyHeaderText("Compendium (no provider)");
            panel?.Show(true);
            return;
        }

        panel?.Show(true);

        SetLoading(true);
        try
        {
            var meta = pdf.LoadMeta(currentSource);
            ApplyMeta(meta, currentSource);

            page = Mathf.Clamp(startPage ?? 1, 1, Mathf.Max(1, pageCount));
            pageCache.Clear();
            UpdatePagerUI();
            GoToPage(page);

        }
        finally
        {
            // SetLoading(false) wywoła GoToPage po renderze; tutaj pozostaje ON
        }
    }

    public void Close()
    {
        HideDropdownSources();
        panel?.Show(false);
    }

    public void GoToPage(int p)
    {
        if (pdf == null || string.IsNullOrEmpty(currentSource))
        {
            Debug.LogWarning("[Compendium] Brak źródła albo providera.");
            return;
        }

        if (pageCount > 0) p = Mathf.Clamp(p, 1, pageCount);
        if (p == page && pageImage && pageImage.sprite != null) return;

        page = p;
        SetLoading(true);

        // Spróbuj z cache
        if (pageCache.TryGetValue(p, out var cached))
        {
            ApplyPageSprite(cached);
            SetLoading(false);
            UpdatePagerUI();
            return;
        }

        // Render (na razie synchronicznie – docelowo zrobimy async)
        var sprite = pdf.RenderPage(currentSource, page, scale: 1f);
        if (sprite == null)
        {
            Debug.LogWarning($"[Compendium] RenderPage zwrócił null dla p={page}.");
        }
        else
        {
            pageCache[page] = sprite;
            ApplyPageSprite(sprite);
        }

        SetLoading(false);
        UpdatePagerUI();
    }

    public void Next() => GoToPage(page + 1);
    public void Prev() => GoToPage(page - 1);

    public void ResetZoom() => zoomController?.ResetZoom();
    public void FitPage() => zoomController?.FitToViewport(true); // na razie wspólne dla FitWidth/FitHeight

    // ================= UNITY LIFECYCLE =================

    private void Awake()
    {
        if (!panel) panel = GetComponent<UIPanel>();
        BindUI();
        EnsurePageCounterConfig();
        HideDropdownSources();
        SetLoading(false);

        // Left drawer stan początkowy
        if (tglLeftDrawer) ToggleLeftDrawer(tglLeftDrawer.isOn);
        else if (leftDrawer) leftDrawer.gameObject.SetActive(true);
    }

    private void OnEnable()
    {
        SetLoading(false);
    }

    // ================= UI BINDING & HELPERS =================

    private void BindUI()
    {
        if (btnClose) btnClose.onClick.AddListener(Close);

        if (btnPrev) btnPrev.onClick.AddListener(Prev);
        if (btnNext) btnNext.onClick.AddListener(Next);

        if (btnRstZoom) btnRstZoom.onClick.AddListener(ResetZoom);
        if (btnFitWidth) btnFitWidth.onClick.AddListener(FitPage);   // tymczasowo Fit Page
        if (btnFitHeight) btnFitHeight.onClick.AddListener(FitPage);  // tymczasowo Fit Page

        if (tglLeftDrawer) tglLeftDrawer.onValueChanged.AddListener(ToggleLeftDrawer);

        if (btnOpenSource) btnOpenSource.onClick.AddListener(OnClickOpenSource);

        if (inpPageCounter)
        {
            inpPageCounter.onSubmit.AddListener(OnSubmitPageCounter);
            inpPageCounter.onSelect.AddListener(_ =>
            {
                // „Select All” bez SelectAll():
                var len = inpPageCounter.text?.Length ?? 0;
                inpPageCounter.caretPosition = len;
                inpPageCounter.selectionStringAnchorPosition = 0;
                inpPageCounter.selectionStringFocusPosition = len;
                // upewnij się, że pole jest aktywne:
                inpPageCounter.ActivateInputField();
            });
        }


        // Jeśli wolisz onEndEdit – podmień na: inpPageCounter.onEndEdit.AddListener(OnSubmitPageCounter);

        if (inpSearchSources)
        {
            inpSearchSources.onValueChanged.AddListener(OnChangeSearchSources);
            inpSearchSources.onSubmit.AddListener(OnSubmitSearchSources);
        }

        if (inpPageSearchID)
            inpPageSearchID.onSubmit.AddListener(OnSubmitSearchInPdf);
    }

    private void SetLoading(bool on)
    {
        isLoading = on;
        if (loadingSpinner) loadingSpinner.SetActive(on);

        if (btnPrev) btnPrev.interactable = !on && page > 1;
        if (btnNext) btnNext.interactable = !on && (pageCount == 0 || page < pageCount);
        if (inpPageCounter) inpPageCounter.interactable = !on;
    }

    private void ToggleLeftDrawer(bool on)
    {
        if (leftDrawer) leftDrawer.gameObject.SetActive(on);
    }

    private void ApplyHeaderText(string t)
    {
        if (title) title.text = t ?? string.Empty;
    }

    // Odśwież licznik (tekst w inp i stany przycisków)
    private void UpdatePagerUI()
    {
        if (inpPageCounter)
            inpPageCounter.text = Mathf.Max(1, page).ToString();

        UpdatePageCounterPlaceholder();

        if (btnPrev) btnPrev.interactable = !isLoading && page > 1;
        if (btnNext) btnNext.interactable = !isLoading && (pageCount == 0 || page < pageCount);
    }

    private void ApplyPageSprite(Sprite sprite)
    {
        if (pageImage) pageImage.sprite = sprite;
        // ewentualnie reset scrolla lub zachowanie pozycji
    }

    private void ShowDropdownSources()
    {
        if (dropdownSources) dropdownSources.SetActive(true);
    }

    private void HideDropdownSources()
    {
        if (dropdownSources) dropdownSources.SetActive(false);
    }

    private void EnsureProvider()
    {
        if (pdf != null) return;
        if (pdfProviderBehaviour == null)
        {
            Debug.LogError("[Compendium] Brak przypiętego MockImagesSourceProvider.");
            return;
        }
        pdf = (IPdfSourceProvider)pdfProviderBehaviour;
        if (!string.IsNullOrEmpty(pdfRoot))
            pdf.Init(pdfRoot);
    }


    // ================= UI CALLBACKS (stubs) =================

    private void OnClickOpenSource()
    {
        // Na start: otwieramy twardą ścieżkę (jak chciałeś)
        OpenCurrentHardcoded();
        // później: jeśli inpSearchSources ma ścieżkę/slug -> Open(inpSearchSources.text)
    }

    private void OnChangeSearchSources(string text)
    {
        // TODO: filtrowanie dropdownu po katalogu źródeł (później)
        if (!string.IsNullOrEmpty(text)) ShowDropdownSources();
    }

    private void OnSubmitSearchSources(string _)
    {
        // TODO: dopasowanie pełne -> Open(inpSearchSources.text)
    }

    private void OnSubmitSearchInPdf(string query)
    {
        // TODO: pipeline wyszukiwania w bieżącym PDF (później)
    }

    private void OnSubmitPageCounter(string text)
    {
        if (!int.TryParse(text, out var p))
        {
            UpdatePagerUI(); // przywróć wyświetlaną wartość
            return;
        }
        GoToPage(p);
    }

    // Ustaw meta i odśwież licznik
    private void ApplyMeta(PdfMeta meta, string sourcePath)
    {
        pageCount = Mathf.Max(0, meta.pageCount);
        var titleText = string.IsNullOrEmpty(meta.title)
            ? System.IO.Path.GetFileNameWithoutExtension(sourcePath)
            : meta.title;
        ApplyHeaderText(titleText);
        UpdatePagerUI();
    }

    // Konfiguracja pola PageCounter (raz)
    private void EnsurePageCounterConfig()
    {
        if (!inpPageCounter) return;

        // tylko cyfry, jedna linia
        inpPageCounter.contentType = TMP_InputField.ContentType.IntegerNumber;
        inpPageCounter.lineType = TMP_InputField.LineType.SingleLine;

        // odśwież placeholder „/ N”
        UpdatePageCounterPlaceholder();
    }


    // Aktualizacja placeholdera "/ N"
    private void UpdatePageCounterPlaceholder()
    {
        if (!inpPageCounter) return;
        var ph = inpPageCounter.placeholder as TMP_Text;
        if (!ph) return;
        ph.text = (pageCount > 0) ? $" / {pageCount}" : " / ?";
    }

}
