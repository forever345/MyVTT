using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.IO;

public class EditActorPanelController : MonoBehaviour, IPortraitPickerCaller, ISheetsPickerCaller
{
    [Header("Refs")]
    public UIManager ui;                 // opcjonalny – znajdziemy
    public Button backdrop;
    public Button btnCloseHeader;
    public Button btnCancel;
    public Button btnApply;
    public Button btnOK;

    [Header("Fields")]
    public TMP_InputField inpName;
    public TMP_InputField inpHP;
    public TMP_InputField inpHPMax;
    public TMP_InputField inpInitiative;

    [Header("Portrait")]
    public Button btnPortrait;           // otwiera PortraitPickerPanel
    public Image portraitPreview;
    private Sprite _pendingPortrait;

    [Header("Sheets")]
    public TMP_InputField inpSheetsFolder;   // np. Sheets/TestHero

    [Header("IDs")]
    public string portraitPickerPanelId = "PortraitPickerPanel";

    [Header("Sheet Editor")]
    public Button btnEditSheet;                 // przycisk "Edit Sheet" w Edit Actor
    public string sheetEditorPanelId = "SheetEditorPanel"; // nazwa GO panelu edytora

    [Header("Sheets Picker Hook")]
    public SheetsPickerPanelController sheetsPicker;   // nowy modal
    public Button btnPickSheets;                       // przycisk "Pick Sheets"

    bool _isSavingTemp = false;


    // runtime
    private ActorRuntime _target;
    private ManageActorsPanelController _owner;
    private string _lastSheetsFolder = "";

    //IActorContexProvider
    public string GetActorId() => _target ? _target.actorName : null;

    // --- EDITOR REFRESH WIRING ---
    void OnEnable() => WireEndpointRefreshers(false);
    void OnDisable() => WireEndpointRefreshers(false);


    // helper (wrzuć do klasy EditActorPanelController jako private static):
    static void SetReflected<T>(object target, FieldInfo f, PropertyInfo p, T value)
    {
        switch (f, p)
        {
            case (not null, _):
                f.SetValue(target, value);
                break;
            case (null, not null):
                p.SetValue(target, value, null);
                break;
            default:
                break; // brak pola i property – nic nie robimy
        }
    }

    void Awake()
    {
#if UNITY_2022_3_OR_NEWER
        if (!ui) ui = FindFirstObjectByType<UIManager>();
#else
        if (!ui) ui = FindObjectOfType<UIManager>();
#endif
        if (backdrop) backdrop.onClick.AddListener(CloseSelf);
        if (btnCloseHeader) btnCloseHeader.onClick.AddListener(CloseSelf);
        if (btnCancel) btnCancel.onClick.AddListener(CloseSelf);
        if (btnApply) btnApply.onClick.AddListener(ApplyOnly);
        if (btnOK) btnOK.onClick.AddListener(ApplyAndClose);

        if (btnPortrait) btnPortrait.onClick.AddListener(OpenPortraitPicker);
        if (btnEditSheet) btnEditSheet.onClick.AddListener(OpenSheetEditor);

        // Pick Sheets (modal)
        if (btnPickSheets && sheetsPicker)
        {
            btnPickSheets.onClick.AddListener(() =>
            {
                string startFolder = "";
                if (inpSheetsFolder && !string.IsNullOrWhiteSpace(inpSheetsFolder.text))
                {
                    startFolder = inpSheetsFolder.text.Trim();
                }
                else if (_target && !string.IsNullOrWhiteSpace(_target.sheetResourceFolder))
                {
                    startFolder = _target.sheetResourceFolder;
                }
                else
                {
                    var gs = GameState.Instance;
                    if (gs && _target)
                    {
                        var dto = gs.FindActorDTOByName(_target.actorName);
                        if (dto != null && !string.IsNullOrWhiteSpace(dto.sheetResourceFolder))
                            startFolder = dto.sheetResourceFolder;
                    }
                }

                sheetsPicker.Open(this, startFolder);
            });
        }
    }

    public void Open(ActorRuntime target, ManageActorsPanelController owner)
    {
        _target = target;
        _owner = owner;

        var ctx = GetComponent<SimpleActorContextProvider>();
        if (ctx) ctx.SetActorId(_target ? _target.actorName : null);

        LoadFromTarget();
        var p = GetComponent<UIPanel>();
        if (p) p.Show(true); else gameObject.SetActive(true);
    }


    void CloseSelf()
    {
        var p = GetComponent<UIPanel>();
        if (p) p.Show(false); else gameObject.SetActive(false);
    }

    void LoadFromTarget()
    {
        if (!_target) return;

        // === NAME ===
        string nm = _target.gameObject.name;
        try
        {
            var t = _target.GetType();
            var f = t.GetField("displayName") ?? t.GetField("actorName");
            var p = t.GetProperty("displayName") ?? t.GetProperty("actorName");
            if (f != null)
            {
                var v = f.GetValue(_target) as string;
                if (!string.IsNullOrWhiteSpace(v)) nm = v;
            }
            else if (p != null)
            {
                var v = p.GetValue(_target, null) as string;
                if (!string.IsNullOrWhiteSpace(v)) nm = v;
            }
        }
        catch { }
        if (inpName) inpName.text = nm;

        // === HP ===
        int hp = 0, hpMax = 1;
        try
        {
            var t = _target.GetType();
            var fHp = t.GetField("hp") ?? t.GetField("_hp");
            var fMx = t.GetField("hpMax") ?? t.GetField("_hpMax");
            var pHp = t.GetProperty("hp") ?? t.GetProperty("HP");
            var pMx = t.GetProperty("hpMax") ?? t.GetProperty("HPMax");
            if (fHp != null) hp = (int)fHp.GetValue(_target); else if (pHp != null) hp = (int)pHp.GetValue(_target, null);
            if (fMx != null) hpMax = (int)fMx.GetValue(_target); else if (pMx != null) hpMax = (int)pMx.GetValue(_target, null);
        }
        catch { }
        hpMax = Mathf.Max(1, hpMax);
        hp = Mathf.Clamp(hp, 0, hpMax);
        if (inpHP) inpHP.text = hp.ToString();
        if (inpHPMax) inpHPMax.text = hpMax.ToString();

        // === INITIATIVE ===
        int init = 0;
        try
        {
            var t = _target.GetType();
            var f = t.GetField("initiative") ?? t.GetField("_initiative") ?? t.GetField("init") ?? t.GetField("_init");
            var p = t.GetProperty("initiative") ?? t.GetProperty("Initiative") ?? t.GetProperty("init");
            if (f != null) init = (int)f.GetValue(_target);
            else if (p != null) init = (int)p.GetValue(_target, null);
        }
        catch { }

        // fallback z DTO, jeśli runtime puste
        if (init == 0)
        {
            var dto = GameState.Instance?.FindActorDTOByName(_target.actorName);
            if (dto != null) init = dto.initiative;
        }
        if (inpInitiative) inpInitiative.text = init.ToString();

        // === PORTRAIT ===
        Sprite spr = null;
        try
        {
            var t = _target.GetType();
            var f = t.GetField("portrait") ?? t.GetField("_portrait");
            var p = t.GetProperty("portrait") ?? t.GetProperty("Portrait");
            if (f != null) spr = f.GetValue(_target) as Sprite;
            else if (p != null) spr = p.GetValue(_target, null) as Sprite;
        }
        catch { }
        if (portraitPreview) portraitPreview.sprite = spr;

        // === SHEETS FOLDER ===
        string folder = null;
        try
        {
            var tS = _target.GetType();
            var f = tS.GetField("sheetResourceFolder") ?? tS.GetField("_sheetResourceFolder");
            var p = tS.GetProperty("sheetResourceFolder");
            if (f != null) folder = f.GetValue(_target) as string;
            else if (p != null) folder = p.GetValue(_target, null) as string;
        }
        catch { }
        if (string.IsNullOrWhiteSpace(folder))
        {
            var gs = GameState.Instance;
            if (gs)
            {
                var dto = gs.FindActorDTOByName(nm);
                if (dto != null && !string.IsNullOrWhiteSpace(dto.sheetResourceFolder))
                    folder = dto.sheetResourceFolder;
            }
        }
        _lastSheetsFolder = folder ?? "";
        if (inpSheetsFolder) inpSheetsFolder.text = _lastSheetsFolder;
    }

    void ApplyOnly()
    {
        if (_target == null) return;

        // === 1) Stara i żądana nazwa ===
        string oldName = _target.gameObject.name;
        string desired = oldName;
        if (inpName && !string.IsNullOrWhiteSpace(inpName.text))
            desired = inpName.text.Trim();
        Debug.Log($"[EditActor] ApplyOnly CLICK for '{_target?.name}' (old='{oldName}', desired='{desired}')");

        // === 2) Unikalna nazwa (z wyłączeniem bieżącej) ===
#if UNITY_2022_3_OR_NEWER
        var reg = FindFirstObjectByType<ActorsRegistry>();
#else
    var reg = FindObjectOfType<ActorsRegistry>();
#endif
        string unique = reg != null ? reg.EnsureUniqueName(desired, exclude: oldName) : desired;
        bool nameChanged = !string.Equals(unique, oldName, StringComparison.Ordinal);

        // === 3) Złap Bridge (SSOT) ===
#if UNITY_2022_3_OR_NEWER
        var valueBridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(UnityEngine.FindObjectsInactive.Include);
#else
    var valueBridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif
        if (valueBridge == null)
        {
            Debug.LogWarning("[EditActor] ActorValueBridge not found.");
            return;
        }

        // === 4) Rename wyłącznie przez Bridge → Push(oldName, Name, unique)
        // To wewnętrznie: przeniesie TEMP folder, przepnie runtime/registry, podniesie OnActorRenamed,
        // odświeży sinki i zapamięta nową nazwę w DTO.
        if (nameChanged)
        {
            try
            {
                valueBridge.Push(oldName, SheetKeys.Name, unique, ValueOrigin.Runtime);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[EditActor] Rename via Bridge failed: {ex.Message}");
            }
        }

        // Od tej chwili pracujemy na NOWYM ID:
        string actorId = nameChanged ? unique : oldName;

        // === 5) Odczyt pól z UI ===
        int hpMax = System.Math.Max(1, ParseIntSafe(inpHPMax, 1));
        int hp = Mathf.Clamp(ParseIntSafe(inpHP, 0), 0, hpMax);
        int init = ParseIntSafe(inpInitiative, 0);

        string folderInputText = (inpSheetsFolder ? inpSheetsFolder.text : null);
        string folderToWrite = string.IsNullOrWhiteSpace(folderInputText) ? _lastSheetsFolder : folderInputText;
        _lastSheetsFolder = folderToWrite ?? "";

        // === 6) Push pozostałych wartości już na nowe ID ===
        try
        {
            valueBridge.Push(actorId, SheetKeys.MaxHP, hpMax.ToString(), ValueOrigin.Runtime);
            valueBridge.Push(actorId, SheetKeys.HP, hp.ToString(), ValueOrigin.Runtime);
            valueBridge.Push(actorId, SheetKeys.Initiative, init.ToString(), ValueOrigin.Runtime);

            if (!string.IsNullOrWhiteSpace(_lastSheetsFolder))
                valueBridge.Push(actorId, SheetKeys.SheetsFolder, _lastSheetsFolder, ValueOrigin.Runtime);
        }
        catch { /* ignore */ }

        // === 7) Portret: jeśli zmieniono preview, zapisz plik + ustaw SSOT + pull do sinków ===
        try
        {
            if (_pendingPortrait != null)
            {
                valueBridge.SetPortraitFromPreview(actorId, _pendingPortrait);
                _pendingPortrait = null;
            }
            else
            {
                // nawet bez zmiany portretu – upewnij się, że UI jest spójne z SSOT
                valueBridge.RefreshSinks(actorId);
            }
        }
        catch { /* ignore */ }

        // === 8) UI housekeeping ===
        UIRefresh.RefreshBars();
        if (_owner != null) _owner.RebuildList();
    }



    void ApplyAndClose()
    {
        // ApplyOnly JUŻ zrobi SaveTempSnapshot(false)
        ApplyOnly();

        // zamknij bez kolejnego Save
        GetComponent<UIPanel>()?.Show(false);
    }


    int ParseIntSafe(TMP_InputField f, int def)
    {
        if (!f) return def;
        return int.TryParse(f.text, out var v) ? v : def;
    }

    public void OpenPortraitPicker()
    {
        if (!ui)
#if UNITY_2022_3_OR_NEWER
            ui = FindFirstObjectByType<UIManager>();
#else
    ui = FindObjectOfType<UIManager>();
#endif

        // 1) Otwórz pickera w next-frame
        if (ui != null && !string.IsNullOrEmpty(portraitPickerPanelId))
            ui.OpenNextFrame(portraitPickerPanelId);
        else
            Debug.LogWarning("[EditActor] UIManager albo portraitPickerPanelId puste.");

        // 2) Następna klatka: znajdź instancję i USTAW CALLERA
        StartCoroutine(BindPortraitPickerNextFrame());
    }

    private System.Collections.IEnumerator BindPortraitPickerNextFrame()
    {
        yield return null;

        // Preferuj GO po nazwie (to daje pewność, że łapiemy instancję z hierarchii)
        GameObject go = GameObject.Find(portraitPickerPanelId);
        PortraitPickerPanelController picker = go ? go.GetComponent<PortraitPickerPanelController>() : null;

#if !UNITY_2022_3_OR_NEWER
    if (!picker)
    {
        var all = Resources.FindObjectsOfTypeAll<PortraitPickerPanelController>();
        if (all != null && all.Length > 0) picker = all[0];
    }
#else
        if (!picker)
            picker = UnityEngine.Object.FindFirstObjectByType<PortraitPickerPanelController>(UnityEngine.FindObjectsInactive.Include);
#endif

        if (!picker)
        {
            Debug.LogWarning("[EditActor] BindPortraitPickerNextFrame: nie znalazłem PortraitPickerPanelController.");
            yield break;
        }

        // KLUCZ: Kto otwiera → ten caller
        picker.SetCaller(this);
        Debug.Log("[PortraitPicker] SetCaller -> EditActorPanel");

        // Na wierzch (opcjonalnie)
        var rt = picker.transform as RectTransform;
        if (rt) rt.SetAsLastSibling();
        var cvs = picker.GetComponentInParent<Canvas>();
        if (cvs) { cvs.overrideSorting = true; if (cvs.sortingOrder < 2000) cvs.sortingOrder = 2000; }
    }

    // IPortraitPickerCaller
    public void SetPortrait(Sprite s)
    {
        // bufor – zapis + push zrobimy dopiero w ApplyOnly()
        _pendingPortrait = s;

        if (!portraitPreview)
        {
            Debug.LogWarning("[EditActor] portraitPreview == null (przypnij w Inspectorze).");
            return;
        }

        // szybki short-circuit: nic nie rób, jeśli to ten sam sprite
        if (portraitPreview.sprite == s) return;

        var before = portraitPreview.sprite ? portraitPreview.sprite.name : "<none>";
        portraitPreview.sprite = s;
        Debug.Log($"[EditActor] Preview changed: {before} -> {s?.name}");
    }


    public void OpenSheetEditor()
    {
        if (_target == null)
        {
            Debug.LogWarning("[EditActor] OpenSheetEditor: _target == null");
            return;
        }

        Debug.Log("[EditActor] OpenSheetEditor() CLICK");

        var pagesLen = (_target.sheetPages != null) ? _target.sheetPages.Length : 0;
        Debug.Log($"[EditActor] Target actor='{_target.actorName}', sheetFolder='{_target.sheetResourceFolder}', pages={pagesLen}");

        if (ui != null && !string.IsNullOrEmpty(sheetEditorPanelId))
        {
            Debug.Log($"[EditActor] Opening modal '{sheetEditorPanelId}' (next frame)...");
            ui.OpenModalExclusiveNextFrame(sheetEditorPanelId);

            // KLUCZ: odpal korutynę na UIManagerze, nie na tym komponencie,
            // żeby nie została ubita gdy ten panel się wyłączy.
            ui.StartCoroutine(BindEditorAfterModalOnUIMgr());
        }
        else
        {
            Debug.LogWarning("[EditActor] UIManager albo sheetEditorPanelId puste.");
        }
    }
    private System.Collections.IEnumerator BindEditorAfterModalOnUIMgr()
    {
        // odczekaj jedną klatkę, żeby UIManager aktywował modal
        yield return null;

        const int retries = 4;
        SheetEditorPanelController editor = null;

        // spróbuj po nazwie GO (panel Id)
        var go = GameObject.Find(sheetEditorPanelId);
        if (go != null) editor = go.GetComponent<SheetEditorPanelController>();

        int tries = 0;
        while (editor == null && tries < retries)
        {
#if UNITY_2022_3_OR_NEWER
            editor = FindFirstObjectByType<SheetEditorPanelController>(FindObjectsInactive.Include);
#else
        var all = Resources.FindObjectsOfTypeAll<SheetEditorPanelController>();
        if (all != null && all.Length > 0) editor = all[0];
#endif
            if (editor == null) yield return null;
            tries++;
        }

        if (editor == null)
        {
            Debug.LogWarning("[EditActor] SheetEditorPanelController not found after opening modal.");
            yield break;
        }

        Debug.Log($"[EditActor] Calling editor.OpenFor({_target.actorName})");
        editor.OpenFor(_target);
    }

    System.Collections.IEnumerator _BindSheetEditorNextFrame()
    {
        // poczekaj na aktywację panelu
        yield return null;

        const int retries = 3;
        SheetEditorPanelController editor = null;

        // 1) spróbuj po nazwie GO (ID panelu)
        var go = GameObject.Find(sheetEditorPanelId);
        if (go != null)
            editor = go.GetComponent<SheetEditorPanelController>();

        // 2) jeśli brak – spróbuj globalnie po typie (także nieaktywne)
        int tries = 0;
        while (editor == null && tries < retries)
        {
#if UNITY_2022_3_OR_NEWER
            editor = FindFirstObjectByType<SheetEditorPanelController>(FindObjectsInactive.Include);
#else
        var all = Resources.FindObjectsOfTypeAll<SheetEditorPanelController>();
        if (all != null && all.Length > 0) editor = all[0];
#endif
            if (editor == null)
                yield return null; // poczekaj jeszcze jedną klatkę
            tries++;
        }

        if (editor == null)
        {
            Debug.LogWarning("[EditActor] SheetEditorPanelController not found after opening modal.");
            yield break;
        }

        // MAMY! Odpal edytor dla bieżącego runtime aktora
        Debug.Log($"[EditActor] Calling editor.OpenFor({_target.actorName})");
        editor.OpenFor(_target);
    }

    System.Collections.IEnumerator BindSheetEditorNextFrame()
    {
        yield return null;

        SheetEditorPanelController editor = null;
#if UNITY_2022_3_OR_NEWER
        editor = FindFirstObjectByType<SheetEditorPanelController>(FindObjectsInactive.Include);
#else
        var all = Resources.FindObjectsOfTypeAll<SheetEditorPanelController>();
        if (all != null && all.Length > 0) editor = all[0];
#endif

        if (!editor)
        {
            Debug.LogWarning("[EditActor] SheetEditorPanelController not found. Is the panel active and named '" + sheetEditorPanelId + "'?");
            yield break;
        }

        editor.OpenFor(_target); // powinno wywołać BuildPages/Overlay + load z DTO
    }

    // ISheetsPickerCaller
    public void SetSheets(Sprite[] pages, string resourceFolder)
    {
        SetSheets(pages, resourceFolder, overwrite: false);
    }

    // NOWA – z kontrolą nadpisywania
    public void SetSheets(Sprite[] pages, string resourceFolder, bool overwrite)
    {
        if (_target == null) return;

        // Gdy overwrite = true → nadpisujemy w całości kolejkę stron
        // Gdy overwrite = false → zachowujemy dotychczasowe (np. tryb „dopisz”)
        if (overwrite)
            _target.sheetPages = pages;
        else
            _target.sheetPages = pages ?? _target.sheetPages;

        // Folder Resources: jeśli podany (nie-null) – ustaw; jeśli null – zostaw bez zmian
        if (resourceFolder != null)
            _target.sheetResourceFolder = resourceFolder;

        // DTO – utrwalenie folderu (tylko gdy podano nie-null)
        if (GameState.Instance != null)
        {
            var dto = GameState.Instance.FindActorDTOByName(_target.actorName);
            if (dto != null && resourceFolder != null)
                dto.sheetResourceFolder = resourceFolder;
        }

        // zapis TEMP: od nowej kolejności trzeba zaktualizować PNG
        SaveTempSnapshot(savePagesPng: true);

#if UNITY_EDITOR
        Debug.Log($"[EditActor] SetSheets overwrite={overwrite}, pages={(pages != null ? pages.Length : 0)}, folder='{_target.sheetResourceFolder}'");
#endif
    }

    // --- helper (w tej samej klasie) ---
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

    // === TEMP SNAPSHOT ===
    // Zapisuje do _GameSaves/TempActors/<Actor>/ manifest + values/layout.
    // savePagesPng = true po wyborze arkuszy (żeby PNG stron wyleciały do temp)
    // savePagesPng = false przy zwykłym Apply (nie ma potrzeby przepisywać PNG za każdym razem)
    void SaveTempSnapshot(bool savePagesPng)
    {
        if (_isSavingTemp) return;
        _isSavingTemp = true;
        try
        {
            if (_target == null) return;

            ActorDTO dto = null;
            if (GameState.Instance != null)
                dto = GameState.Instance.FindActorDTOByName(_target.actorName);

            List<FieldRecord> layout = dto != null ? dto.sheetLayoutRecords : null;

            // KLUCZ: scal wartości
            var values = SheetValuesUtil.CollectValues(
                runtime: _target,
                dto: dto,
                overlay: null,          // tu zwykle nie ma overlay
                defaultHp: 10,
                defaultHpMax: 10,
                defaultInitiative: 0
            );

            TempActorService.SaveActorToTemp(_target, dto, layout, values, savePagesPng);
        }
        finally
        {
            _isSavingTemp = false;
        }
    }

    public Sprite[] GetCurrentSheets()
    {
        if (_target == null) return Array.Empty<Sprite>();

        // 1) runtime (to, co wisi na ActorRuntime)
        var runtimePages = SheetUtils.GetPages(_target.sheetPages, _target.sheetResourceFolder);
        if (runtimePages != null && runtimePages.Length > 0)
            return runtimePages;

        // 2) fallback: DTO z GameState (np. przy świeżym starcie)
        var dto = GameState.Instance?.FindActorDTOByName(_target.actorName);
        if (dto != null)
        {
            var dtoPages = SheetUtils.GetPages(dto.sheetPages, dto.sheetResourceFolder);
            if (dtoPages != null && dtoPages.Length > 0)
                return dtoPages;
        }

        return Array.Empty<Sprite>();
    }

    void WireEndpointRefreshers(bool subscribe)
    {
#if UNITY_2022_3_OR_NEWER
        var endpoints = GetComponentsInChildren<TMPFieldEndpoint>(true);
#else
    var endpoints = GetComponentsInChildren<TMPFieldEndpoint>(true);
#endif
        if (endpoints == null) return;

        foreach (var ep in endpoints)
        {
            if (!ep) continue;
            if (subscribe) ep.OnValueChanged += OnEndpointValueChanged;
            else ep.OnValueChanged -= OnEndpointValueChanged;
        }
    }

    void OnEndpointValueChanged(IActorValueEndpoint ep, string key, string value, ValueOrigin origin)
    {
#if UNITY_2022_3_OR_NEWER
        var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(UnityEngine.FindObjectsInactive.Include);
#else
    var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif
        if (bridge == null) return;

        bridge.HandleLocalChange(ep, key, value, origin);   // merge + broadcast

        var aid = ep?.ActorId;

        // jeśli to rename – odśwież od razu nowego
        if (key == SheetKeys.Name && !string.IsNullOrWhiteSpace(value) && !string.Equals(aid, value, System.StringComparison.Ordinal))
        {
            bridge.RefreshSinks(value);
            return;
        }

        if (!string.IsNullOrWhiteSpace(aid))
            bridge.RefreshSinks(aid);
    }

}
