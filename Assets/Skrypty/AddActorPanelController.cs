using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class AddActorPanelController : MonoBehaviour, IPortraitPickerCaller
{
    [Header("UI Manager")]
    public UIManager ui;
    public string addPanelId = "AddActorPanel";
    [SerializeField] string portraitPickerPanelId = "PortraitPickerPanel";

    [Header("Refs")]
    public ActorsRegistry registry;
    public InitiativeBarController initiativeBar;
    public PortraitPickerPanelController portraitPicker;

    [Header("UI Inputs")]
    public TMP_InputField nameInput;
    public TMP_InputField hpInput;
    public TMP_InputField hpMaxInput;
    public TMP_InputField initiativeInput;   // <-- NOWE: input na inicjatywę
    public Image portraitPreview;
    public Button btnCreate;
    public Button btnCancel;

    [Header("Defaults")]
    public int defaultHp = 10;
    public int defaultHpMax = 10;
    public int defaultInitiative = 10;

    [Header("Sheets")]
    public TMP_InputField inpSheetsFolder;

    void Awake()
    {
        if (btnCreate) btnCreate.onClick.AddListener(OnCreate);
        if (btnCancel) btnCancel.onClick.AddListener(() => { if (ui) ui.Close(addPanelId); });
    }

    // Wołaj np. przez UIManager.Toggle("AddActorPanel")
    public void Open(ActorsRegistry targetRegistry = null)
    {
        if (targetRegistry != null) registry = targetRegistry;

        if (nameInput) nameInput.text = "";
        if (hpInput) hpInput.text = defaultHp.ToString();
        if (hpMaxInput) hpMaxInput.text = defaultHpMax.ToString();
        if (initiativeInput) initiativeInput.text = defaultInitiative.ToString();  // <-- NOWE
        if (portraitPreview) portraitPreview.sprite = null;

        if (ui) ui.Open(addPanelId);
    }

    // AddActorPanelController.cs
    void OnCreate()
    {
        if (registry == null) { Debug.LogWarning("[AddActorPanel] Brak registry."); return; }

        // --- 1) Nazwa + unikalność ---
        string baseName = nameInput ? nameInput.text.Trim() : "Actor";
        if (string.IsNullOrEmpty(baseName)) baseName = "Actor";
        string nameUnique = registry != null ? registry.EnsureUniqueName(baseName) : baseName;

        // --- 2) Wartości wejściowe ---
        int hp = ParseIntOr(hpInput, defaultHp);
        int hpMax = ParseIntOr(hpMaxInput, defaultHpMax);
        int init = ParseIntOr(initiativeInput, defaultInitiative);
        var spr = portraitPreview ? portraitPreview.sprite : null;

        string folder = inpSheetsFolder ? inpSheetsFolder.text : null;
        folder = string.IsNullOrWhiteSpace(folder) ? null : folder.Trim();

        // --- 3) Utrwal DTO (Touch) + sensowne defaults w sheetValues ---
        ActorDTO dtoRef = null;
        if (GameState.Instance != null)
        {
            GameState.Instance.TouchActorDTO(nameUnique, dto =>
            {
                dto.actorName = nameUnique;
                dto.hp = hp;
                dto.hpMax = hpMax;
                dto.initiative = init;

                // runtime cache / wskazówki
                dto.portrait = spr;
                dto.sheetResourceFolder = folder;

                // upsert wartości do sheetValues (string->string)
                if (dto.sheetValues == null) dto.sheetValues = new Dictionary<string, string>();
                dto.sheetValues["Name"] = nameUnique;
                dto.sheetValues["HP"] = hp.ToString();
                dto.sheetValues["MaxHP"] = hpMax.ToString();
                dto.sheetValues["Initiative"] = init.ToString();

                dtoRef = dto;
            });

            GameState.Instance.SaveSession();
        }

        // --- 4) Spawn runtime + przypnij folder Resources do runtime ---
        var runtime = registry.SpawnActor(nameUnique, hp, hpMax, spr);
        if (runtime != null)
            runtime.sheetResourceFolder = folder;

#if UNITY_2022_3_OR_NEWER
        var bridge = FindFirstObjectByType<ActorValueBridge>(FindObjectsInactive.Include);
#else
var bridge = FindObjectOfType<ActorValueBridge>();
#endif

        // weź sprite wybrany w kreatorze (fallback: to co już ma runtime)
        var portraitToUse = spr != null ? spr : runtime?.portrait;
        if (bridge != null && !string.IsNullOrWhiteSpace(nameUnique) && portraitToUse != null)
        {
            // 1) Zapisz PNG do _GameSaves/TempActors/<Actor>/assets/portrait.png
            TempActorService.SavePortraitFromSprite(nameUnique, portraitToUse);

            // 2) Ustaw SSOT → klucz Portrait = "assets/portrait.png"
            bridge.Push(nameUnique, SheetKeys.Portrait, "assets/portrait.png", ValueOrigin.Runtime);

            // 3) Poproś sinki o odświeżenie (InitBar/ActorBar pokażą portret od razu)
            bridge.RefreshSinks(nameUnique);
        }

        // --- 5) Pasek inicjatywy (AddOrUpdate) ---
#if UNITY_2022_3_OR_NEWER
        var initBar = FindFirstObjectByType<InitiativeBarController>(FindObjectsInactive.Include);
#else
    var initBar = FindObjectOfType<InitiativeBarController>();
#endif
        if (initBar != null)
            initBar.AddOrUpdate(new InitiativeBarController.Entry(nameUnique, init));

        // --- 6) Snapshot do TEMP (bez PNG stron na starcie) ---
        TempActorService.SaveActorToTemp(runtime, dtoRef, layout: null, values: dtoRef?.sheetValues, savePagesPng: false);

        // --- 7) UI porządki ---
        GetComponent<UIPanel>()?.Show(false);

#if UNITY_2022_3_OR_NEWER
        var manage = FindFirstObjectByType<ManageActorsPanelController>();
#else
    var manage = FindObjectOfType<ManageActorsPanelController>();
#endif
        if (manage) manage.RebuildList();

#if UNITY_2022_3_OR_NEWER
        var actorBarBridge = FindFirstObjectByType<ActorBarBridge>();
#else
    var actorBarBridge = FindObjectOfType<ActorBarBridge>();
#endif
        if (actorBarBridge) actorBarBridge.SyncFromRegistry();

        UIRefresh.RefreshBars();
        if (ui) ui.Close(addPanelId);
    }

    int ParseIntOr(TMP_InputField input, int fallback)
    {
        if (input == null) return fallback;
        if (int.TryParse(input.text, out int v)) return v;
        return fallback;
    }

    // === Portret ===
    public void OnPickPortrait()
    {
        // Złap instancję panelu pickera po nazwie (pewność że nie prefab)
        var go = GameObject.Find(portraitPickerPanelId);
        if (!go)
        {
            foreach (var p in Resources.FindObjectsOfTypeAll<PortraitPickerPanelController>())
                if (p.gameObject.name == portraitPickerPanelId) { go = p.gameObject; break; }
        }
        if (!go)
        {
            Debug.LogError("[AddActorPanel] Nie znaleziono GO panelu: " + portraitPickerPanelId);
            return;
        }

        var pickerInstance = go.GetComponent<PortraitPickerPanelController>();
        if (!pickerInstance)
        {
            Debug.LogError("[AddActorPanel] GO '" + portraitPickerPanelId + "' nie ma PortraitPickerPanelController.");
            return;
        }

        pickerInstance.SetCaller(this);
        portraitPicker = pickerInstance;

        if (ui) ui.Open(portraitPickerPanelId);
    }

    public void SetPortrait(Sprite s)
    {
        if (portraitPreview == null)
        {
            Debug.LogError("[AddActorPanel] portraitPreview NIE jest przypięty!");
            return;
        }

        portraitPreview.sprite = s;
        if (ui) ui.Close(portraitPickerPanelId);
    }

    public void OpenPortraitPicker()
    {
        if (!ui)
#if UNITY_2022_3_OR_NEWER
            ui = FindFirstObjectByType<UIManager>();
#else
    ui = FindObjectOfType<UIManager>();
#endif

        // 1) Otwórz pickera w next-frame (bez exclusive)
        if (ui != null && !string.IsNullOrEmpty(portraitPickerPanelId))
            ui.OpenNextFrame(portraitPickerPanelId);
        else
            Debug.LogWarning("[AddActor] UIManager albo portraitPickerPanelId puste.");

        // 2) Następna klatka: znajdź *aktywną instancję* i ustaw callera
        StartCoroutine(_BindPortraitPickerNextFrame());
    }

    private System.Collections.IEnumerator _BindPortraitPickerNextFrame()
    {
        // daj czas na aktywację panelu
        yield return null;

        // Preferuj GO po nazwie (unikamy złapania prefabu)
        GameObject go = GameObject.Find(portraitPickerPanelId);
        PortraitPickerPanelController picker = go ? go.GetComponent<PortraitPickerPanelController>() : null;

#if !UNITY_2022_3_OR_NEWER
    if (!picker)
    {
        // fallback na starszych: przeszukaj wszystkie (także nieaktywne)
        var all = Resources.FindObjectsOfTypeAll<PortraitPickerPanelController>();
        if (all != null && all.Length > 0) picker = all[0];
    }
#else
        if (!picker)
            picker = FindFirstObjectByType<PortraitPickerPanelController>(FindObjectsInactive.Include);
#endif

        if (!picker)
        {
            Debug.LogWarning("[AddActor] PortraitPickerPanelController not found (po otwarciu).");
            yield break;
        }

        // KLUCZ: Kto otwiera → ten caller
        picker.SetCaller(this);

        // Wynieś na wierzch (opcjonalnie)
        var rt = picker.transform as RectTransform;
        if (rt) rt.SetAsLastSibling();
        var cvs = picker.GetComponentInParent<Canvas>();
        if (cvs) { cvs.overrideSorting = true; if (cvs.sortingOrder < 2000) cvs.sortingOrder = 2000; }
    }


}
