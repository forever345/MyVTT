using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SheetEditorPanelController : MonoBehaviour
{

    [Header("Debug")]
    public bool debugUi = false;
    // LOGI
    const string LOG = "[SheetEditor] ";
    void Log(string msg) => Debug.Log(LOG + msg);
    void Warn(string msg) => Debug.LogWarning(LOG + msg);
    void Err(string msg) => Debug.LogError(LOG + msg);

    [Header("Header UI")]
    public TMP_Text title;

    [Header("Page")]
    public RectTransform pageRoot;   // PageRoot (A4 sizing)
    public Image pageImage;          // PageImage (dziecko PageRoot)
    public TMP_Text pageCounter;

    [Header("Overlays")]
    public RectTransform overlaysRoot;         // OverlaysRoot (Stretch)
    public SheetOverlayController overlay;     // Kontroler pól

    [Header("Navigation & Actions")]
    public Button btnPrev;
    public Button btnNext;
    public Button btnClose;
    public Button btnApply;   // zapis wartości do DTO bez zamykania
    public Button btnOK;      // zapis + zamknij
    public Button btnCancel;

    [Header("Target (runtime actor panel)")]
    public ActorSheetPanelController actorPanel;

    // runtime
    readonly List<Sprite> _pages = new List<Sprite>();
    int _i = 0;

    ActorRuntime _targetRuntime;
    ActorBarController.ActorInfo _info;

    void OnEnable()
    {
        if (debugUi) Debug.Log($"[SheetEditor] OnEnable on GO='{gameObject.name}'");
    }

    void Awake()
    {
        if (debugUi) Debug.Log($"[SheetEditor] Awake on GO='{gameObject.name}'");
        if (btnPrev) btnPrev.onClick.AddListener(Prev);
        if (btnNext) btnNext.onClick.AddListener(Next);
        if (btnClose) btnClose.onClick.AddListener(CloseSelf);
        if (btnApply) btnApply.onClick.AddListener(SaveValuesToDTO);
        if (btnOK) btnOK.onClick.AddListener(ApplyAndClose);
        if (btnCancel) btnCancel.onClick.AddListener(CancelAndClose);

        // upewnij się, że overlay zna swoje rooty
        if (overlay != null)
        {
            if (overlay.overlaysRoot == null && overlaysRoot != null) overlay.overlaysRoot = overlaysRoot;
            if (overlay.pageRoot == null && pageRoot != null) overlay.pageRoot = pageRoot;
        }
        ValidateWiring();
    }

    // API: odpalane z EditActorPanelController.OpenSheetEditor()
    public void OpenFor(ActorRuntime actorRuntime)
    {
        Debug.Log($"[SheetEditor] OpenFor: actorRuntime={(actorRuntime ? actorRuntime.name : "NULL")}");

        _targetRuntime = actorRuntime;
        _info = actorRuntime ? actorRuntime.ToActorInfo() : null;

        // KONTEKST DLA WSZYSTKICH endpointów na tym panelu:
        var ctx = GetComponent<SimpleActorContextProvider>();
        if (ctx) ctx.SetActorId(_targetRuntime ? _targetRuntime.actorName : null);

        BuildPagesAndOverlay();

#if UNITY_2022_3_OR_NEWER
        var bridge = FindFirstObjectByType<ActorValueBridge>(FindObjectsInactive.Include);
#else
        var bridge = FindObjectOfType<ActorValueBridge>();
#endif
        if (bridge && _targetRuntime)
            bridge.RefreshSinks(_targetRuntime.actorName);

        GetComponent<UIPanel>()?.Show(true);
    }

    void BuildPagesAndOverlay()
    {
        var actorName = _targetRuntime ? _targetRuntime.actorName : (_info != null ? _info.actorName : null);
        Log($"BuildPagesAndOverlay for '{actorName}'");

        if (title) title.text = !string.IsNullOrEmpty(actorName) ? actorName : "Actor";

        // 1) SPRÓBUJ TEMP: _GameSaves/TempActors/<actor>/assets/sheets/*.png wg actor.json
        List<Sprite> tempPages;
        bool tempOk = TryLoadPagesFromTemp(actorName, out tempPages);
        _pages.Clear();
        if (tempOk && tempPages != null && tempPages.Count > 0)
        {
            _pages.AddRange(tempPages);
            Log($"Loaded {_pages.Count} page(s) from TEMP.");
        }
        else
        {
            // 2) Fallback – runtime explicit / Resources folder
            var arr = ResolvePagesFor(_targetRuntime, _info);
            if (arr != null && arr.Length > 0)
            {
                _pages.AddRange(arr);
                Log($"Loaded {_pages.Count} page(s) from runtime/resources fallback.");
            }
            else
            {
                Warn("No pages found (TEMP and fallback both empty).");
            }
        }

        _i = 0;
        ApplyPage(resetScroll: true);

        // 3) Pola — setup + wczytanie layout/values: *** DTO → TEMP → fallback ***
        if (overlay) overlay.SetupFor(_info, _i);

        TryLoadDTOOrTempOrFallback(actorName);
    }

    // ===== TEMP: Pages =====
    [System.Serializable]
    class _MiniManifest
    {
        public string actorName;
        public string portrait;      // "assets/portrait.png"
        public List<string> pages;   // np. ["assets/sheets/12.png", ...]
    }

    bool TryLoadPagesFromTemp(string actorName, out List<Sprite> pages)
    {
        pages = null;
        if (string.IsNullOrWhiteSpace(actorName)) return false;

        var actorDir = PathConfig.TempActorFolder(actorName);  // .../_GameSaves/TempActors/<actor>
        var manifestPath = Path.Combine(actorDir, "actor.json");
        if (!File.Exists(manifestPath))
        {
            Log($"No actor.json in TEMP for '{actorName}'");
            return false;
        }

        var manifest = JsonIO.LoadAbs<_MiniManifest>(manifestPath);
        if (manifest == null || manifest.pages == null || manifest.pages.Count == 0)
        {
            Log($"Manifest pages empty for '{actorName}'");
            return false;
        }

        var list = new List<Sprite>();
        foreach (var rel in manifest.pages)
        {
            if (string.IsNullOrWhiteSpace(rel)) continue;
            var full = Path.Combine(actorDir, rel.Replace('\\', '/'));
            full = PathConfig.NormalizeSlashes(full);

            var sp = LoadSpriteFromFile(full);
            if (sp != null) list.Add(sp);
            else Debug.LogWarning($"[SheetEditor] Failed to load page PNG: {full}");
        }

        if (list.Count > 0) { pages = list; return true; }
        return false;
    }

    Sprite LoadSpriteFromFile(string fullPath, float ppu = 100f)
    {
        try
        {
            if (!File.Exists(fullPath)) return null;
            var bytes = File.ReadAllBytes(fullPath);

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(bytes, markNonReadable: false)) return null;

            var rect = new Rect(0, 0, tex.width, tex.height);
            var pivot = new Vector2(0.5f, 0.5f);
            var sp = Sprite.Create(tex, rect, pivot, ppu);
            sp.name = Path.GetFileNameWithoutExtension(fullPath);
            return sp;
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[SheetEditor] LoadSpriteFromFile error: {ex.Message} ({fullPath})");
            return null;
        }
    }

    // ===== DTO → TEMP → fallback (jedna metoda do użycia przy starcie, Next/Prev i Cancel) =====
    void TryLoadDTOOrTempOrFallback(string actorName)
    {
        if (LoadLayoutAndValuesFromDTO_First()) return;

        if (!LoadLayoutAndValuesFromTempDirect(actorName))
            LoadLayoutAndValues_Fallback();
    }

    // ===== DTO (priorytet 1) =====
    bool LoadLayoutAndValuesFromDTO_First()
    {
        if (_info == null || overlay == null) return false;

        var store = ActorValueBridge.Store;
        var dto = store?.Find(_info.actorName);
        var layout = dto?.sheetLayoutRecords;

        if (layout != null && layout.Count > 0)
        {
            var values = dto.sheetValues; // może być null
            Log($"Primary: DTO layout={layout.Count}, values={values?.Count ?? 0}");
            overlay.RebuildFromRecords(layout, values, readOnly: false);
            return true;
        }

        Log("Primary: DTO empty (no layout).");
        return false;
    }

    // ===== TEMP: Layout + Values (priorytet 2) =====
    bool LoadLayoutAndValuesFromTempDirect(string actorName)
    {
        if (overlay == null || string.IsNullOrWhiteSpace(actorName)) return false;

        var dir = PathConfig.TempActorFolder(actorName);
        var layoutPath = Path.Combine(dir, "layout.json");
        var valuesPath = Path.Combine(dir, "values.json");

        var layout = JsonIO.LoadAbs<List<FieldRecord>>(layoutPath);
        var values = JsonIO.LoadAbs<Dictionary<string, string>>(valuesPath);

        if (layout != null && layout.Count > 0)
        {
            Log($"LoadLayoutAndValuesFromTempDirect: layout={layout.Count}, values={values?.Count ?? 0}");
            overlay.RebuildFromRecords(layout, values, readOnly: false);
            return true;
        }

        Log("LoadLayoutAndValuesFromTempDirect: no layout in TEMP.");
        return false;
    }

    // ===== Fallback (priorytet 3 – dawny mechanizm) =====
    void LoadLayoutAndValues_Fallback()
    {
        if (!overlay || _info == null)
        {
            Warn($"Fallback: overlay={overlay != null}, _info={_info != null}");
            return;
        }

        // Template file
        var fileAbs = PathConfig.TemplateFileFor(_info.actorName);
        var dtoFromFile = JsonIO.LoadAbs<ActorDTO>(fileAbs);
        if (dtoFromFile != null && dtoFromFile.sheetLayoutRecords != null && dtoFromFile.sheetLayoutRecords.Count > 0)
        {
            Log($"Fallback: TEMPLATE file '{fileAbs}', layout={dtoFromFile.sheetLayoutRecords.Count}, values={dtoFromFile.sheetValues?.Count ?? 0}");
            overlay.RebuildFromRecords(dtoFromFile.sheetLayoutRecords, dtoFromFile.sheetValues, readOnly: false);
            return;
        }

        // GameState (już przez DTO, ale tu jako ostatni ratunek)
        if (GameState.Instance != null)
        {
            var dto = GameState.Instance.FindActorDTOByName(_info.actorName);
            if (dto != null && dto.sheetLayoutRecords != null && dto.sheetLayoutRecords.Count > 0)
            {
                Log($"Fallback: GameState DTO, layout={dto.sheetLayoutRecords.Count}, values={dto.sheetValues?.Count ?? 0}");
                overlay.RebuildFromRecords(dto.sheetLayoutRecords, dto.sheetValues, readOnly: false);
                return;
            }
        }

        // None
        Log("Fallback: no layout found. Clearing overlaysRoot.");
        if (overlay.overlaysRoot)
        {
            for (int i = overlay.overlaysRoot.childCount - 1; i >= 0; i--)
                Destroy(overlay.overlaysRoot.GetChild(i).gameObject);
        }
    }

    // ===== Strony – fallback do runtime/resources =====
    private Sprite[] ResolvePagesFor(ActorRuntime rt, ActorBarController.ActorInfo info)
    {
        // 1) explicit
        if (info != null && info.sheetPages != null && info.sheetPages.Length > 0)
        {
            var arr = SheetUtils.GetPages(info.sheetPages, info.sheetResourceFolder);
            Log($"Pages from explicit Sprite[]: {arr?.Length ?? 0}");
            return arr;
        }

        // 2) folder w info
        if (info != null && !string.IsNullOrWhiteSpace(info.sheetResourceFolder))
        {
            var folder = NormalizeResourcesPath(info.sheetResourceFolder);
            var arr = SheetUtils.GetPages(null, folder);
            Log($"Pages from INFO folder '{folder}': {arr?.Length ?? 0}");
            if (arr != null && arr.Length > 0) return arr;
        }

        // 3) folder w runtime
        if (rt != null && !string.IsNullOrWhiteSpace(rt.sheetResourceFolder))
        {
            var folder = NormalizeResourcesPath(rt.sheetResourceFolder);
            var arr = SheetUtils.GetPages(null, folder);
            Log($"Pages from RUNTIME folder '{folder}': {arr?.Length ?? 0}");
            if (arr != null && arr.Length > 0) return arr;
        }

        // 4) folder w DTO
        var gs = GameState.Instance;
        if (gs != null && info != null && !string.IsNullOrWhiteSpace(info.actorName))
        {
            var dto = gs.FindActorDTOByName(info.actorName);
            if (dto != null && !string.IsNullOrWhiteSpace(dto.sheetResourceFolder))
            {
                var folder = NormalizeResourcesPath(dto.sheetResourceFolder);
                var arr = SheetUtils.GetPages(null, folder);
                Log($"Pages from DTO folder '{folder}': {arr?.Length ?? 0}");
                if (arr != null && arr.Length > 0) return arr;
            }
        }

        Warn("No pages found for actor. Check Resources folder path.");
        return System.Array.Empty<Sprite>();
    }

    static string NormalizeResourcesPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        path = path.Replace('\\', '/').Trim();
        if (path.StartsWith("Resources/", System.StringComparison.OrdinalIgnoreCase))
            path = path.Substring("Resources/".Length);
        if (path.StartsWith("/")) path = path.Substring(1);
        if (path.EndsWith("/")) path = path.Substring(0, path.Length - 1);
        return path;
    }

    // ===== ZAPIS =====
    public void SaveValuesToDTO()
    {
        if (overlay == null || _info == null) return;

        var store = ActorValueBridge.Store;
        if (store == null) return;

        // z UI (bieżąca strona)
        var valuesFromUI = overlay.ReadValues();
        var recordsFromUI = overlay.GetFieldRecords();
        int page = _i;

        // dopilnuj pageIndex
        if (recordsFromUI != null)
            for (int i = 0; i < recordsFromUI.Count; i++)
                recordsFromUI[i].pageIndex = page;

        // Jednorazowy Touch do DTO
        store.Touch(_info.actorName, dto =>
        {
            dto.actorName ??= _info.actorName;

            // VALUES
            dto.sheetValues ??= new Dictionary<string, string>();
            foreach (var kv in valuesFromUI)
                dto.sheetValues[kv.Key] = kv.Value ?? "";

            // LAYOUT merge – tylko bieżąca strona
            dto.sheetLayoutRecords ??= new List<FieldRecord>();
            dto.sheetLayoutRecords.RemoveAll(r => r != null && r.pageIndex == page);
            if (recordsFromUI != null && recordsFromUI.Count > 0)
                dto.sheetLayoutRecords.AddRange(recordsFromUI);

            // deduplikacja ID pomiędzy stronami
            if (recordsFromUI != null && recordsFromUI.Count > 0)
            {
                var idsOnThisPage = new HashSet<string>();
                foreach (var rec in recordsFromUI)
                    if (!string.IsNullOrEmpty(rec.id))
                        idsOnThisPage.Add(rec.id);

                if (idsOnThisPage.Count > 0)
                {
                    dto.sheetLayoutRecords.RemoveAll(r =>
                        r != null &&
                        r.pageIndex != page &&
                        !string.IsNullOrEmpty(r.id) &&
                        idsOnThisPage.Contains(r.id));
                }
            }

            // META z prymitywów (jeśli wpisane z arkusza)
            if (valuesFromUI.TryGetValue("MaxHP", out var s) && int.TryParse(s, out var vMax))
                dto.hpMax = Mathf.Max(1, vMax);

            if (valuesFromUI.TryGetValue("HP", out s) && int.TryParse(s, out var vHp))
                dto.hp = Mathf.Clamp(vHp, 0, Mathf.Max(1, dto.hpMax));

            if ((valuesFromUI.TryGetValue("Initiative", out s) || valuesFromUI.TryGetValue("Init", out s))
                && int.TryParse(s, out var vInit))
                dto.initiative = vInit;
        });

        // trwałość sesji SSOT
        store.SaveSession();

        // odśwież wszystkich słuchaczy (sheet/actorbar itd.)
#if UNITY_2022_3_OR_NEWER
        var bridge = FindFirstObjectByType<ActorValueBridge>(FindObjectsInactive.Include);
#else
        var bridge = FindObjectOfType<ActorValueBridge>();
#endif
        if (bridge != null && !string.IsNullOrWhiteSpace(_info.actorName))
            bridge.RefreshSinks(_info.actorName);

        SyncRuntimeFromSheetValues();
    }

    void ApplyAndClose()
    {
        SaveValuesToDTO();
        CloseSelf();
    }

    void CloseSelf()
    {
        var p = GetComponent<UIPanel>();
        if (p) p.Show(false);
        else gameObject.SetActive(false);
    }

    public void Next()
    {
        if (_pages.Count == 0) { Warn("Next(): no pages"); return; }
        _i = (_i + 1) % _pages.Count;
        ApplyPage(resetScroll: false);

        if (overlay) overlay.SetupFor(_info, _i);

        var actorName = _targetRuntime ? _targetRuntime.actorName : (_info != null ? _info.actorName : null);
        TryLoadDTOOrTempOrFallback(actorName);

        DebugDumpState("after Next");
    }

    public void Prev()
    {
        if (_pages.Count == 0) { Warn("Prev(): no pages"); return; }
        _i = (_i - 1 + _pages.Count) % _pages.Count;
        ApplyPage(resetScroll: false);

        if (overlay) overlay.SetupFor(_info, _i);

        var actorName = _targetRuntime ? _targetRuntime.actorName : (_info != null ? _info.actorName : null);
        TryLoadDTOOrTempOrFallback(actorName);

        DebugDumpState("after Prev");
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

    void CancelAndClose()
    {
        var actorName = _targetRuntime ? _targetRuntime.actorName : (_info != null ? _info.actorName : null);
        TryLoadDTOOrTempOrFallback(actorName);
        CloseSelf();
    }

    void SyncRuntimeFromSheetValues()
    {
        if (_info == null || _targetRuntime == null || GameState.Instance == null) return;

        var dto = GameState.Instance.FindActorDTOByName(_info.actorName);
        if (dto == null || dto.sheetValues == null) return;

        if (dto.sheetValues.TryGetValue("MaxHP", out var s) && int.TryParse(s, out var parsedMax))
        {
            int newMax = Mathf.Max(1, parsedMax);
            int newHP = Mathf.Clamp(_targetRuntime.hp, 0, newMax);

            var t = _targetRuntime.GetType();
            var mSet = t.GetMethod("SetHP");
            if (mSet != null && mSet.GetParameters().Length == 2)
                mSet.Invoke(_targetRuntime, new object[] { newHP, newMax });
            else
            {
                _targetRuntime.hpMax = newMax;
                _targetRuntime.hp = newHP;
            }
        }
    }

    void ValidateWiring()
    {
        if (!pageImage) Warn("pageImage == null (PageImage nie przypięty?)");
        if (!pageRoot) Warn("pageRoot == null");
        if (!overlaysRoot) Warn("overlaysRoot == null");
        if (!overlay) Warn("overlay == null");
        else
        {
            if (!overlay.overlaysRoot && overlaysRoot) overlay.overlaysRoot = overlaysRoot;
            if (!overlay.pageRoot && pageRoot) overlay.pageRoot = pageRoot;
        }
    }

    void DebugDumpState(string where)
    {
        string nm = _info?.actorName ?? "(null)";
        var spriteName = pageImage?.sprite ? pageImage.sprite.name : "(none)";
        var spriteSize = pageImage?.sprite ? pageImage.sprite.rect.size : Vector2.zero;

        Log($"Dump [{where}] actor='{nm}' pageIndex={_i} total={_pages.Count} sprite='{spriteName}' size={spriteSize.x}x{spriteSize.y}");

        if (_info != null)
        {
            Log($"Info.sheetResourceFolder='{_info.sheetResourceFolder ?? "(null)"}'; explicitPages={_info.sheetPages?.Length ?? 0}");
        }

        if (overlay && overlay.overlaysRoot)
        {
            Log($"Overlay children on page={overlay.currentPageIndex}: {overlay.overlaysRoot.childCount}");
        }
    }

    public string CurrentActorName
    {
        get
        {
            if (_targetRuntime) return _targetRuntime.actorName;
            if (_info != null) return _info.actorName;
            return null;
        }
    }
}
