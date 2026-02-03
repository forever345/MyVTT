using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ActorSheetPanelController : MonoBehaviour
{
    [Header("Header UI")]
    public TMP_Text title;

    [Header("Page")]
    public RectTransform pageRoot;   // PageRoot (A4 sizing)
    public Image pageImage;          // dziecko PageRoot z Image
    public TMP_Text pageCounter;

    [Header("Overlays")]
    public RectTransform overlaysRoot;           // NOWE: przypnij OverlaysRoot (rodzeństwo PageImage)
    public SheetOverlayController overlay;       // NOWE: kontroler pól (podałeś już plik)

    [Header("Navigation")]
    public Button btnPrev;
    public Button btnNext;
    public Button btnClose;
    public Button btnApply;   // zapis wartości do DTO bez zamykania
    public Button btnOK;      // zapis + zamknij

    private ActorSheetPanelController _sheetInstance;

    // runtime
    readonly List<Sprite> _pages = new();
    readonly List<Texture2D> _ownedTempTextures = new(); // tekstury stworzone z PNG (TEMP)
    int _i = 0;
    ActorBarController.ActorInfo _current;

    List<FieldRecord> _tempLayout;
    Dictionary<string, string> _tempValues;

    const string LOG = "[ActorSheet] ";
    void Log(string msg) => Debug.Log(LOG + msg);

    void Awake()
    {
        if (btnPrev) btnPrev.onClick.AddListener(Prev);
        if (btnNext) btnNext.onClick.AddListener(Next);
        if (btnClose) btnClose.onClick.AddListener(CloseSelf);
        if (btnApply) btnApply.onClick.AddListener(SaveValuesToDTO);
        if (btnOK) btnOK.onClick.AddListener(ApplyAndClose);

        // upewnij się, że overlay zna swoje rooty
        if (overlay)
        {
            if (!overlay.overlaysRoot && overlaysRoot) overlay.overlaysRoot = overlaysRoot;
            if (!overlay.pageRoot && pageRoot) overlay.pageRoot = pageRoot;
        }
    }
    public void Setup(ActorBarController.ActorInfo actor)
    {
        _current = actor;
        if (title) title.text = actor?.actorName ?? "Actor";

        _pages.Clear();

        // 1) Spróbuj TEMP
        var tempPages = TempActorService.LoadPagesFromTemp(actor?.actorName, out var _paths, out var created);
        if (tempPages != null && tempPages.Length > 0)
        {
            SetPagesFromTemp(tempPages, created);   // <- to trafi do _ownedTempTextures
        }
        else
        {
            // 2) Fallback: Resources / explicit
            var resPages = SheetUtils.GetPages(actor?.sheetPages, actor?.sheetResourceFolder);
            if (resPages != null) _pages.AddRange(resPages);
            _i = 0;
            ApplyPage(resetScroll: true);
        }

        BuildOverlay();
        LoadValuesFromDTO();
    }

    void BuildOverlay()
    {
        if (!overlay) return;
        overlay.SetupFor(_current, _i); // czyści root i ustawia currentPageIndex

        bool built = false;

        // (A) TEMP layout/values
        if (_tempLayout != null && _tempLayout.Count > 0)
        {
            overlay.RebuildFromRecords(_tempLayout, _tempValues, readOnly: true);
            built = true;
        }
        else
        {
            // (B) Plik szablonu
            var fileAbs = PathConfig.TemplateFileFor(_current.actorName);
            var dtoFromFile = JsonIO.LoadAbs<ActorDTO>(fileAbs);
            if (dtoFromFile != null && dtoFromFile.sheetLayoutRecords != null && dtoFromFile.sheetLayoutRecords.Count > 0)
            {
                overlay.RebuildFromRecords(dtoFromFile.sheetLayoutRecords, dtoFromFile.sheetValues, readOnly: true);
                built = true;
            }
            else
            {
                // (C) Fallback – GameState
                var dto = GameState.Instance ? GameState.Instance.FindActorDTOByName(_current.actorName) : null;
                if (dto != null && dto.sheetLayoutRecords != null && dto.sheetLayoutRecords.Count > 0)
                {
                    overlay.RebuildFromRecords(dto.sheetLayoutRecords, dto.sheetValues, readOnly: true);
                    built = true;
                }
            }
        }

#if UNITY_2022_3_OR_NEWER
        var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(UnityEngine.FindObjectsInactive.Include);
#else
    var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif
        if (built && bridge != null && _current != null && !string.IsNullOrWhiteSpace(_current.actorName))
        {
            bridge.RefreshSinks(_current.actorName);
        }
        // jeśli nie zbudowano – zostaje pusto (SetupFor już wyczyścił)
    }

    void LoadValuesFromDTO()
    {
        if (!overlay || _current == null) return;

        // (A) TEMP values (jeśli mamy)
        if (_tempValues != null && _tempValues.Count > 0)
        {
            overlay.ApplyValues(_tempValues);
            return;
        }

        // (B) Fallback – GameState
        var dto = GameState.Instance ? GameState.Instance.FindActorDTOByName(_current.actorName) : null;
        overlay.ApplyValues(dto != null ? dto.sheetValues : null);
    }

    public void SaveValuesToDTO()
    {
        if (!overlay || _current == null) return;

        var values = overlay.ReadValues(); // z UI
        if (GameState.Instance == null) return;

        GameState.Instance.TouchActorDTO(_current.actorName, dto =>
        {
            if (dto.sheetValues == null) dto.sheetValues = new Dictionary<string, string>();
            foreach (var kv in values)
                dto.sheetValues[kv.Key] = kv.Value;
        });

        // tu możesz zawołać autosave JSON (kiedy będziesz miał JsonIO)
        // JsonIO.Save(GameState.Instance.session, path);
    }

    void ApplyAndClose()
    {
        SaveValuesToDTO();
        CloseSelf();
    }

    void CloseSelf()
    {
        // wyczyść overlay UI (żeby nie trzymać referencji do TMP, listenerów itd.)
        if (overlay) overlay.ClearOverlay();

        // sprzątnij sprity (referencje) i ewentualne tekstury z TEMP
        _pages.Clear();

        if (_ownedTempTextures.Count > 0)
        {
            // Zwalniamy tylko te, które SAMI stworzyliśmy z PNG (nie z Resources).
            foreach (var tex in _ownedTempTextures)
                if (tex) Destroy(tex);
            _ownedTempTextures.Clear();
        }

        // schowaj panel (re-use przy następnym otwarciu)
        gameObject.SetActive(false);
    }

    public void Next()
    {
        if (_pages.Count == 0) return;
        _i = (_i + 1) % _pages.Count;
        ApplyPage(resetScroll: false);
        BuildOverlay();
        LoadValuesFromDTO();
    }

    public void Prev()
    {
        if (_pages.Count == 0) return;
        _i = (_i - 1 + _pages.Count) % _pages.Count;
        ApplyPage(resetScroll: false);
        BuildOverlay();
        LoadValuesFromDTO();
    }

    void ApplyPage(bool resetScroll)
    {
        Log($"ApplyPage idx={_i}, pages={_pages.Count}");
        if (pageImage)
        {
            if (_pages.Count == 0)
            {
                pageImage.sprite = null;
                pageImage.color = new Color(1f, 1f, 1f, 0.12f);
            }
            else
            {
                pageImage.sprite = _pages[_i];
                pageImage.color = Color.white;
            }
        }

        if (pageCounter)
            pageCounter.text = (_pages.Count > 0) ? $"{_i + 1} / {_pages.Count}" : "0 / 0";
    }

    bool TryLoadPagesAndDataFromTemp(string actorName,
                                 out List<Sprite> pages,
                                 out List<FieldRecord> layout,
                                 out Dictionary<string, string> values)
    {
        pages = null;
        layout = null;
        values = null;
        if (string.IsNullOrWhiteSpace(actorName)) return false;

        var manifest = TempActorIO.LoadManifest(actorName);
        if (manifest == null) return false;

        // strony
        var tempPages = TempActorIO.LoadPageSpritesFromManifest(actorName, manifest);
        if (tempPages != null && tempPages.Count > 0)
            pages = tempPages;

        // layout + values
        var lay = TempActorIO.LoadLayout(actorName);
        var val = TempActorIO.LoadValues(actorName);

        layout = (lay != null && lay.Count > 0) ? lay : null;
        values = (val != null && val.Count > 0) ? val : null;

        // sukces jeśli mamy cokolwiek (strony albo layout/values)
        return (pages != null && pages.Count > 0) || layout != null || values != null;
    }

    // WOŁAJ TO TYLKO, GDY ŁADUJESZ Z TEMP (czyli z plików)
    public void SetPagesFromTemp(Sprite[] pages, List<Texture2D> ownedTextures)
    {
        _pages.Clear();
        if (pages != null) _pages.AddRange(pages);
        _ownedTempTextures.Clear();
        if (ownedTextures != null) _ownedTempTextures.AddRange(ownedTextures);
        _i = 0;
        ApplyPage(resetScroll: true);
    }
}
