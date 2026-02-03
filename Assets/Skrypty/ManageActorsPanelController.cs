using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ManageActorsPanelController : MonoBehaviour
{
    [Header("Refs")]
    public UIManager ui;                    // opcjonalnie; znajdziemy automatycznie
    public ActorsRegistry registry;         // sk¹d bierzemy listê aktorów
    public RectTransform content;           // Body/Viewport/Content

    public Button btnCloseHeader;           // Window/Header/Btn.Close
    public Button btnCloseFooter;           // Window/Footer/Btn.Close
    public Button btnAdd;                   // Window/Footer/Btn.Add
    public Button backdrop;                 // Backdrop
    public Button btnImport; // przypnij w Inspektorze

    [Header("Optional refs")]
    public EditActorPanelController editActorPanel; // mo¿esz zostawiæ puste

    [Header("IDs / Panels")]
    [Tooltip("ID panelu kreatora aktora (Twój istniej¹cy AddActorPanel).")]
    public string addActorPanelId = "AddActorPanel";
    [Tooltip("ID panelu edycji aktora.")]
    public string editActorPanelId = "EditActorPanel";

    [Header("Row Style")]
    public float rowHeight = 48f;
    public float portraitSize = 36f;
    public float padding = 6f;
    public Color rowBg = new Color(1f, 1f, 1f, 0.02f);
    public Color btnBg = new Color(0f, 0f, 0f, 0.10f);

    void Awake()
    {
#if UNITY_2022_3_OR_NEWER
        if (!ui) ui = FindFirstObjectByType<UIManager>();
        if (!registry) registry = FindFirstObjectByType<ActorsRegistry>();
#else
        if (!ui) ui = FindObjectOfType<UIManager>();
        if (!registry) registry = FindObjectOfType<ActorsRegistry>();
#endif
        if (btnCloseHeader) btnCloseHeader.onClick.AddListener(CloseSelf);
        if (btnCloseFooter) btnCloseFooter.onClick.AddListener(CloseSelf);
        if (backdrop) backdrop.onClick.AddListener(CloseSelf);
        if (btnImport) btnImport.onClick.AddListener(OnImportActors);
        if (btnAdd) btnAdd.onClick.AddListener(OnAddActor);
    }

    void OnEnable()
    {
        RebuildList();
    }

    void CloseSelf() => GetComponent<UIPanel>()?.Show(false);

    void OnAddActor()
    {
        // Otwórz istniej¹cy kreator
        ui?.Open(addActorPanelId);
        UIRefresh.RefreshBars();
    }

    public void RebuildList()
    {
        if (!content) return;

        // wyczyœæ
        for (int i = content.childCount - 1; i >= 0; i--)
            Destroy(content.GetChild(i).gameObject);

        // zbierz aktorów
        var list = new List<ActorRuntime>();
        if (registry != null && registry.actors != null)
        {
            foreach (var a in registry.actors)
                if (a) list.Add(a);
        }
        // sortuj alfabetycznie po nazwie wyœwietlanej
        list.Sort((x, y) => string.Compare(GetName(x), GetName(y), System.StringComparison.OrdinalIgnoreCase));

        // zbuduj UI
        foreach (var a in list)
            BuildRow(a);

        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        Canvas.ForceUpdateCanvases();
    }

    string GetName(ActorRuntime rt)
    {
        if (!rt) return "";
        try
        {
            var t = rt.GetType();
            var f = t.GetField("displayName") ?? t.GetField("actorName");
            var p = t.GetProperty("displayName") ?? t.GetProperty("actorName");
            if (f != null)
            {
                var v = f.GetValue(rt) as string;
                if (!string.IsNullOrWhiteSpace(v)) return v;
            }
            if (p != null)
            {
                var v = p.GetValue(rt, null) as string;
                if (!string.IsNullOrWhiteSpace(v)) return v;
            }
        }
        catch { }
        return rt.gameObject.name;
    }

    int GetHP(ActorRuntime rt)
    {
        try
        {
            var t = rt.GetType();
            var f = t.GetField("hp") ?? t.GetField("_hp");
            var p = t.GetProperty("hp") ?? t.GetProperty("HP");
            if (f != null) return (int)f.GetValue(rt);
            if (p != null) return (int)p.GetValue(rt, null);
        }
        catch { }
        return 0;
    }

    int GetHPMax(ActorRuntime rt)
    {
        try
        {
            var t = rt.GetType();
            var f = t.GetField("hpMax") ?? t.GetField("_hpMax");
            var p = t.GetProperty("hpMax") ?? t.GetProperty("HPMax");
            if (f != null) return Mathf.Max(1, (int)f.GetValue(rt));
            if (p != null) return Mathf.Max(1, (int)p.GetValue(rt, null));
        }
        catch { }
        return 1;
    }

    Sprite GetPortrait(ActorRuntime rt)
    {
        try
        {
            var t = rt.GetType();
            var f = t.GetField("portrait") ?? t.GetField("_portrait");
            var p = t.GetProperty("portrait") ?? t.GetProperty("Portrait");
            if (f != null) return f.GetValue(rt) as Sprite;
            if (p != null) return p.GetValue(rt, null) as Sprite;
        }
        catch { }
        return null;
    }

    void BuildRow(ActorRuntime a)
    {
        string nm = GetName(a);
        int hp = GetHP(a);
        int hpMax = GetHPMax(a);
        Sprite spr = GetPortrait(a);

        // ROW
        var row = new GameObject("ActorItem",
            typeof(RectTransform),
            typeof(HorizontalLayoutGroup),
            typeof(LayoutElement),
            typeof(Image));
        var rowRT = row.GetComponent<RectTransform>();
        rowRT.SetParent(content, false);

        var bg = row.GetComponent<Image>(); bg.color = rowBg; bg.raycastTarget = false;
        var le = row.GetComponent<LayoutElement>(); le.minHeight = rowHeight; le.preferredHeight = rowHeight;

        var h = row.GetComponent<HorizontalLayoutGroup>();
        h.spacing = 8;
        h.childControlWidth = true; h.childControlHeight = true;
        h.childForceExpandWidth = false; h.childForceExpandHeight = true;
        h.padding = new RectOffset((int)padding, (int)padding, (int)padding, (int)padding);

        // portrait
        var iconGO = new GameObject("Portrait", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        iconGO.transform.SetParent(row.transform, false);
        var iconImg = iconGO.GetComponent<Image>(); iconImg.sprite = spr; iconImg.preserveAspect = true; iconImg.raycastTarget = false;
        var iconLE = iconGO.GetComponent<LayoutElement>();
        float ps = rowHeight - 2f * padding;
        iconLE.minWidth = ps; iconLE.preferredWidth = ps;

        // label
        var labelGO = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(UnityEngine.UI.Outline));
        labelGO.transform.SetParent(row.transform, false);
        var tmp = labelGO.GetComponent<TextMeshProUGUI>();
        tmp.text = $"{nm}   {hp}/{hpMax} HP";
        tmp.fontSize = 18; tmp.enableAutoSizing = false; tmp.textWrappingMode = TextWrappingModes.NoWrap; tmp.raycastTarget = false;
        tmp.color = ChooseContrastingTextColor(rowBg);
        var outline = labelGO.GetComponent<UnityEngine.UI.Outline>();
        outline.effectColor = (tmp.color == Color.white) ? new Color(0, 0, 0, 0.9f) : new Color(1, 1, 1, 0.9f);
        outline.effectDistance = new Vector2(1f, -1f);

        // spacer
        var spacer = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
        spacer.transform.SetParent(row.transform, false);
        spacer.GetComponent<LayoutElement>().flexibleWidth = 1;

        // Btn.Export
        var expGO = NewButton(row.transform, "Btn.Export", "Export");
        var expBtn = expGO.GetComponent<Button>();
        expBtn.onClick.RemoveAllListeners();
        expBtn.onClick.AddListener(() =>
        {
            if (!expBtn.interactable) return;
            expBtn.interactable = false;
            ExportActor(a);
            expBtn.interactable = true;
        });// <<< PRZEKAZUJEMY ActorRuntime!

        // Btn.Edit
        var editGO = NewButton(row.transform, "Btn.Edit", "Edit");
        var editBtn = editGO.GetComponent<Button>();
        editBtn.onClick.AddListener(() => OpenEditActor(a));

        // Btn.Remove
        var remGO = NewButton(row.transform, "Btn.Remove", "×");
        var remBtn = remGO.GetComponent<Button>();
        remBtn.onClick.AddListener(() => RemoveActor(a));
    }


    GameObject NewButton(Transform parent, string name, string caption)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);

        var le = go.GetComponent<LayoutElement>();
        le.minWidth = 64f; le.preferredWidth = 72f;
        // wysokoœæ dopasujemy do wiersza (wymusza HLG + minHeight wiersza)
        le.minHeight = rowHeight - 2f * padding;
        le.preferredHeight = rowHeight - 2f * padding;

        var img = go.GetComponent<Image>(); img.color = btnBg;
        var btn = go.GetComponent<Button>(); btn.targetGraphic = img;

        var capGO = new GameObject("Caption", typeof(RectTransform), typeof(TextMeshProUGUI));
        capGO.transform.SetParent(go.transform, false);
        var cap = capGO.GetComponent<TextMeshProUGUI>();
        cap.alignment = TextAlignmentOptions.Center;
        cap.text = caption;
        cap.fontSize = 18; cap.enableAutoSizing = true; cap.raycastTarget = false;
        var capRT = capGO.GetComponent<RectTransform>(); capRT.anchorMin = Vector2.zero; capRT.anchorMax = Vector2.one; capRT.offsetMin = Vector2.zero; capRT.offsetMax = Vector2.zero;

        return go;
    }

    void OpenEditActor(ActorRuntime a)
    {
        if (!a) return;

        // 1) jeœli masz przypiête w Inspectorze — u¿yj
        var editor = editActorPanel;

        // 2) jeœli brak, najpierw OTVÓRZ panel (uaktywni GO), a potem spróbuj znaleŸæ
        if (!editor)
        {
            if (ui != null && !string.IsNullOrEmpty(editActorPanelId))
            {
                // jeœli masz OpenModalExclusive — u¿yj jej; inaczej zwyk³e Open
                // ui.OpenModalExclusive(editActorPanelId);
                ui.Open(editActorPanelId);
            }

#if UNITY_2022_3_OR_NEWER
            editor = FindFirstObjectByType<EditActorPanelController>(FindObjectsInactive.Include);
#else
        // starsza œcie¿ka: przeszukaj tak¿e nieaktywne
        var all = Resources.FindObjectsOfTypeAll<EditActorPanelController>();
        if (all != null && all.Length > 0) editor = all[0];
#endif
        }

        if (!editor)
        {
            Debug.LogWarning("[ManageActors] EditActorPanelController not found.");
            return;
        }

        // 3) przeka¿ aktora i siebie (¿eby po Apply odœwie¿yæ listê), panel ju¿ jest otwarty
        editor.Open(a, this);
    }


    void RemoveActor(ActorRuntime a)
    {
        if (!a) return;

        // 0) Nazwa zanim zniszczymy GO / wyrejestrujemy
        string nm = GetName(a);

        // 1) Wyrejestruj z registry (jeœli masz takie API)
        try
        {
            var t = registry?.GetType();
            var m = t?.GetMethod("UnregisterRuntime",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (m != null) m.Invoke(registry, new object[] { a });
        }
        catch { /* ignore */ }

        // 2) Usuñ TEMP aktora (nie ruszamy folderu exportu!)
        try { TempActorService.DeleteTempFor(nm); } catch { /* ignore */ }

        // 3) Zniszcz GO w scenie
        try { Destroy(a.gameObject); } catch { /* ignore */ }

        // 4) Usuñ DTO + zapisz sesjê
        var gs = GameState.Instance;
        if (gs != null)
        {
            try { gs.RemoveActorDTO(nm); } catch { /* ignore */ }
            try { gs.SaveSession(); } catch { /* ignore */ }
        }

        // 5) Odbuduj registry z aktualnej sceny (jeœli masz tak¹ metodê)
        try
        {
            var t = registry?.GetType();
            var m = t?.GetMethod("RebuildFromSceneNow",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (m != null) m.Invoke(registry, null);
        }
        catch { /* ignore */ }

        // 6) ActorBar – pe³na synchronizacja z registry
#if UNITY_2022_3_OR_NEWER
        var actorBridge = FindFirstObjectByType<ActorBarBridge>(FindObjectsInactive.Include);
#else
    var actorBridge = FindObjectOfType<ActorBarBridge>();
#endif
        if (actorBridge) actorBridge.SyncFromRegistry();

        // 7) InitiativeBar – NAJPIERW usuñ wpis aktora, potem odœwie¿
        // Initiative bar – twardy rebuild z registry (usuñ wpis + przebuduj)
#if UNITY_2022_3_OR_NEWER
        var initBridge = FindFirstObjectByType<InitiativeBarBridge>(FindObjectsInactive.Include);
#else
var initBridge = FindObjectOfType<InitiativeBarBridge>();
#endif
        if (initBridge != null)
        {
            initBridge.ForceRebuildFromRegistry(nm);
        }
        else
        {
            // awaryjnie: pe³ny populate z registry, jeœli mamy sam kontroler
#if UNITY_2022_3_OR_NEWER
            var initCtrl = FindFirstObjectByType<InitiativeBarController>(FindObjectsInactive.Include);
#else
    var initCtrl = FindObjectOfType<InitiativeBarController>();
#endif
            if (initCtrl != null)
            {
                var mPopulate = initCtrl.GetType().GetMethod("PopulateFromRegistry",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                var mRefresh = initCtrl.GetType().GetMethod("RefreshViewsFromRegistry",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                try { mPopulate?.Invoke(initCtrl, null); } catch { /* ignore */ }
                try { mRefresh?.Invoke(initCtrl, null); } catch { /* ignore */ }
            }
        }

        // 8) Ogólne odœwie¿enie pasków (portrety/HP itp.)
        UIRefresh.RefreshBars();

        // 9) Na koñcu – odœwie¿ listê w panelu
        RebuildList();
    }

    static Color ChooseContrastingTextColor(Color bg)
    {
        float L = 0.2126f * bg.r + 0.7152f * bg.g + 0.0722f * bg.b;
        return (L > 0.5f) ? Color.black : Color.white;
    }
    void ExportActor(ActorRuntime a)
    {
        if (!a) return;

        string actorName = GetName(a);

        // Spróbuj znaleŸæ aktywny overlay tego aktora (jeœli panel arkusza jest otwarty)
#if UNITY_2022_3_OR_NEWER
        var overlays = UnityEngine.Object.FindObjectsByType<SheetOverlayController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
    var overlays = UnityEngine.Object.FindObjectsOfType<SheetOverlayController>();
#endif

        SheetOverlayController overlay = null;
        if (overlays != null)
        {
            foreach (var ov in overlays)
            {
                if (!ov || !ov.gameObject.activeInHierarchy) continue;

                // Jeœli masz pole z nazw¹ aktora na overlay, odfiltruj po nazwie:
                // if (string.Equals(ov.CurrentActorName, actorName, System.StringComparison.OrdinalIgnoreCase))
                // { overlay = ov; break; }

                // Fallback: pierwszy aktywny overlay
                overlay = ov;
                break;
            }
        }

        Debug.Log($"[ManageActors] Export '{actorName}'. Overlay attached: {overlay != null}");

        bool ok = ExportActorService.ExportActor(actorName, overlay);

#if UNITY_EDITOR
        Debug.Log(ok ? $"[ManageActors] Export OK: {actorName}"
                     : $"[ManageActors] Export FAILED: {actorName}");
#endif
    }

    void OnImportActors()
    {
        // otwórz panel importu (analogicznie jak Add/Edit)
        ui?.Open("ImportActorsPanel");
    }
}
