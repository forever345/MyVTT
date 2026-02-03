using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class MemberPickerPanelController : MonoBehaviour
{
    [Header("Refs")]
    public UIManager ui;                     // opcjonalne (znajdziemy automatycznie)
    public ActorsRegistry registry;          // Ÿród³o aktorów
    public ManageGroupsPanelController owner;// kto przyjmie wynik (ustawiane w Open)
    public RectTransform content;            // Body/Viewport/Content
    public Button btnClose;                  // Header/Btn.Close
    public Button btnCancel;                 // Footer/Btn.Cancel
    public Button btnApply;                  // Footer/Btn.Apply
    public Button btnOK;                     // Footer/Btn.OK
    public Button backdrop;                  // Backdrop (zamyka)

    [Header("Layout")]
    public bool useGrid = false;             // false = lista pionowa; true = siatka kafelków
    public float rowHeight = 44f;            // wysokoœæ wiersza (tryb lista)
    public Vector2 gridCell = new Vector2(140f, 120f); // rozmiar kafla (tryb siatka)
    public float padding = 6f;

    [Header("Style")]
    public Color rowBg = new Color(1f, 1f, 1f, 0.02f);
    public Color btnBg = new Color(0f, 0f, 0f, 0.10f);
    public Color selectTint = new Color(1f, 0.9f, 0.4f, 0.35f);

    string _groupId;                         // do której grupy dodajemy
    readonly List<ActorRuntime> _available = new();   // filtrowani kandydaci
    readonly HashSet<string> _selectedNames = new();  // multi-select po nazwach

    void Awake()
    {
#if UNITY_2022_3_OR_NEWER
        if (!ui) ui = FindFirstObjectByType<UIManager>();
        if (!registry) registry = FindFirstObjectByType<ActorsRegistry>();
#else
        if (!ui) ui = FindObjectOfType<UIManager>();
        if (!registry) registry = FindObjectOfType<ActorsRegistry>();
#endif

        if (btnClose) btnClose.onClick.AddListener(CloseSelf);
        if (btnCancel) btnCancel.onClick.AddListener(CloseSelf);
        if (backdrop) backdrop.onClick.AddListener(CloseSelf);

        if (btnApply) btnApply.onClick.AddListener(ApplyOnly);
        if (btnOK) btnOK.onClick.AddListener(ApplyAndClose);
    }

    void OnEnable()
    {
        if (!string.IsNullOrEmpty(_groupId))
            RebuildList();
    }

    void CloseSelf() => GetComponent<UIPanel>()?.Show(false);

    public void Open(ManageGroupsPanelController caller, string groupId)
    {
        owner = caller;
        _groupId = groupId;
        _selectedNames.Clear();
        RebuildList();
        GetComponent<UIPanel>()?.Show(true);
    }

    void ApplyOnly()
    {
        if (!owner || string.IsNullOrEmpty(_groupId)) return;
        if (_selectedNames.Count == 0) return;
        owner.AddMembersByNames(_groupId, new List<string>(_selectedNames));
        // zostajemy otwarci (apply nie zamyka)
        RebuildList(); // odœwie¿ (znikn¹ pozycje ju¿ dodane do grupy)
    }

    void ApplyAndClose()
    {
        ApplyOnly();
        CloseSelf();
    }

    void RebuildList()
    {
        if (!content) { Debug.LogWarning("[MemberPicker] Content not assigned."); return; }

        // Czyœæ dzieci
        for (int i = content.childCount - 1; i >= 0; i--)
            Destroy(content.GetChild(i).gameObject);

        // Zapewnij layout zgodny z trybem
        EnsureContentLayout();

        // Zbierz kandydatów: registry minus ju¿-jeszcze-w-grupie
        _available.Clear();
        var group = owner ? owner.FindWorkingGroupById(_groupId) : null;
        var members = (group != null && group.members != null) ? group.members : new List<string>();

        if (registry == null || registry.actors == null) return;

        foreach (var a in registry.actors)
        {
            if (!a) continue;
            string nm = GetDisplayName(a);
            if (string.IsNullOrWhiteSpace(nm)) continue;
            if (members.Contains(nm)) continue; // ju¿ w grupie
            _available.Add(a);
        }

        // sort alfabetycznie
        _available.Sort((x, y) =>
        {
            string nx = GetDisplayName(x);
            string ny = GetDisplayName(y);
            return string.Compare(nx, ny, System.StringComparison.OrdinalIgnoreCase);
        });

        // buduj UI
        if (useGrid)
        {
            foreach (var a in _available) BuildTile(a);
        }
        else
        {
            foreach (var a in _available) BuildRow(a);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        Canvas.ForceUpdateCanvases();
    }

    // ===== Helpers: layout/elementy =====

    void EnsureContentLayout()
    {
        // Usuñ poprzednie grupy layoutu (na wszelki wypadek zamiana trybu)
        var vlg = content.GetComponent<VerticalLayoutGroup>();
        var glg = content.GetComponent<GridLayoutGroup>();
        var csf = content.GetComponent<ContentSizeFitter>();
        if (vlg) DestroyImmediate(vlg);
        if (glg) DestroyImmediate(glg);
        if (!csf) csf = content.gameObject.AddComponent<ContentSizeFitter>();

        if (useGrid)
        {
            // siatka kafelków
            var g = content.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = gridCell;
            g.spacing = Vector2.one * 6f;
            g.startCorner = GridLayoutGroup.Corner.UpperLeft;
            g.startAxis = GridLayoutGroup.Axis.Horizontal;
            g.childAlignment = TextAnchor.UpperLeft;
            // w siatce Content zwykle ma sta³¹ wysokoœæ – nie u¿ywamy Preferred
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
        }
        else
        {
            // lista pionowa
            var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 4f;
            v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            v.padding = new RectOffset(4, 4, 4, 4);
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
    }

    void BuildRow(ActorRuntime a)
    {
        string nm = GetDisplayName(a);
        int hp = SafeHP(a);
        int hpMax = SafeHPMax(a);
        Sprite spr = SafePortrait(a);

        bool preSelected = _selectedNames.Contains(nm);

        // ROW
        var row = new GameObject("MemberPickItem",
            typeof(RectTransform),
            typeof(HorizontalLayoutGroup),
            typeof(LayoutElement),
            typeof(Image),
            typeof(Button));
        var rt = row.GetComponent<RectTransform>();
        rt.SetParent(content, false);

        var bg = row.GetComponent<Image>(); bg.color = rowBg; bg.raycastTarget = true;
        var le = row.GetComponent<LayoutElement>(); le.minHeight = rowHeight; le.preferredHeight = rowHeight;

        var h = row.GetComponent<HorizontalLayoutGroup>();
        h.spacing = 8;
        h.childControlWidth = true; h.childControlHeight = true;
        h.childForceExpandWidth = false; h.childForceExpandHeight = true;
        h.padding = new RectOffset((int)padding, (int)padding, (int)padding, (int)padding);

        // selection tint (overlay)
        var selGO = new GameObject("SelectedOverlay", typeof(RectTransform), typeof(Image));
        var selRT = selGO.GetComponent<RectTransform>();
        selRT.SetParent(row.transform, false);
        selRT.anchorMin = Vector2.zero; selRT.anchorMax = Vector2.one;
        selRT.offsetMin = Vector2.zero; selRT.offsetMax = Vector2.zero;
        var selImg = selGO.GetComponent<Image>(); selImg.color = selectTint; selImg.raycastTarget = false;
        selGO.SetActive(preSelected);

        // portrait
        var iconGO = new GameObject("Portrait", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        iconGO.transform.SetParent(row.transform, false);
        var iconImg = iconGO.GetComponent<Image>(); iconImg.sprite = spr; iconImg.preserveAspect = true; iconImg.raycastTarget = false;
        var iconLE = iconGO.GetComponent<LayoutElement>(); iconLE.minWidth = rowHeight - 2f * padding; iconLE.preferredWidth = rowHeight - 2f * padding;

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

        // btn add (pojedynczy add – czasem siê przydaje)
        var btnGO = new GameObject("Btn.Add", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        btnGO.transform.SetParent(row.transform, false);
        var btnLE = btnGO.GetComponent<LayoutElement>();
        btnLE.minWidth = 64f; btnLE.preferredWidth = 72f;
        btnLE.minHeight = rowHeight - 2f * padding; btnLE.preferredHeight = rowHeight - 2f * padding;

        var btnImg = btnGO.GetComponent<Image>(); btnImg.color = btnBg;
        var btn = btnGO.GetComponent<Button>(); btn.targetGraphic = btnImg;

        var capGO = new GameObject("Caption", typeof(RectTransform), typeof(TextMeshProUGUI));
        capGO.transform.SetParent(btnGO.transform, false);
        var cap = capGO.GetComponent<TextMeshProUGUI>();
        cap.alignment = TextAlignmentOptions.Center; cap.text = "Add"; cap.fontSize = 18; cap.enableAutoSizing = true; cap.raycastTarget = false;
        var capRT = capGO.GetComponent<RectTransform>(); capRT.anchorMin = Vector2.zero; capRT.anchorMax = Vector2.one; capRT.offsetMin = Vector2.zero; capRT.offsetMax = Vector2.zero;
        cap.color = tmp.color;

        // click handlers
        var rowBtn = row.GetComponent<Button>();
        rowBtn.targetGraphic = bg;
        rowBtn.onClick.AddListener(() =>
        {
            if (_selectedNames.Contains(nm)) _selectedNames.Remove(nm);
            else _selectedNames.Add(nm);
            selGO.SetActive(_selectedNames.Contains(nm));
        });

        btn.onClick.AddListener(() =>
        {
            // szybki add jednego
            _selectedNames.Add(nm);
            ApplyOnly();
        });
    }

    void BuildTile(ActorRuntime a)
    {
        string nm = GetDisplayName(a);
        int hp = SafeHP(a);
        int hpMax = SafeHPMax(a);
        Sprite spr = SafePortrait(a);
        bool preSelected = _selectedNames.Contains(nm);

        var tile = new GameObject("MemberPickTile",
            typeof(RectTransform),
            typeof(Image),
            typeof(Button));
        var rt = tile.GetComponent<RectTransform>();
        rt.SetParent(content, false);

        var bg = tile.GetComponent<Image>(); bg.color = rowBg;
        var btn = tile.GetComponent<Button>(); btn.targetGraphic = bg;

        // portrait
        var iconGO = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
        iconGO.transform.SetParent(tile.transform, false);
        var iconImg = iconGO.GetComponent<Image>(); iconImg.sprite = spr; iconImg.preserveAspect = true;
        var iRT = iconGO.GetComponent<RectTransform>();
        iRT.anchorMin = new Vector2(0.5f, 1f); iRT.anchorMax = new Vector2(0.5f, 1f);
        iRT.anchoredPosition = new Vector2(0, -8f);
        iRT.sizeDelta = new Vector2(gridCell.x - 16f, gridCell.x - 16f);

        // label
        var labelGO = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(UnityEngine.UI.Outline));
        labelGO.transform.SetParent(tile.transform, false);
        var tmp = labelGO.GetComponent<TextMeshProUGUI>();
        tmp.text = $"{nm}\n{hp}/{hpMax} HP";
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = 16; tmp.enableAutoSizing = false; tmp.raycastTarget = false;
        tmp.color = ChooseContrastingTextColor(rowBg);
        var outline = labelGO.GetComponent<UnityEngine.UI.Outline>();
        outline.effectColor = (tmp.color == Color.white) ? new Color(0, 0, 0, 0.9f) : new Color(1, 1, 1, 0.9f);
        outline.effectDistance = new Vector2(1f, -1f);

        var lrt = labelGO.GetComponent<RectTransform>();
        lrt.anchorMin = new Vector2(0, 0); lrt.anchorMax = new Vector2(1, 0);
        lrt.offsetMin = new Vector2(6, 6); lrt.offsetMax = new Vector2(-6, 40);

        // selection overlay
        var selGO = new GameObject("SelectedOverlay", typeof(RectTransform), typeof(Image));
        var selRT = selGO.GetComponent<RectTransform>();
        selRT.SetParent(tile.transform, false);
        selRT.anchorMin = Vector2.zero; selRT.anchorMax = Vector2.one;
        selRT.offsetMin = Vector2.zero; selRT.offsetMax = Vector2.zero;
        var selImg = selGO.GetComponent<Image>(); selImg.color = selectTint; selImg.raycastTarget = false;
        selGO.SetActive(preSelected);

        btn.onClick.AddListener(() =>
        {
            if (_selectedNames.Contains(nm)) _selectedNames.Remove(nm);
            else _selectedNames.Add(nm);
            selGO.SetActive(_selectedNames.Contains(nm));
        });
    }

    // ===== Helpers: dane aktora / kolory =====

    static string GetDisplayName(ActorRuntime rt)
    {
        if (!rt) return null;
        // Jeœli masz w swoim ActorRuntime pole/properte displayName — u¿yj go,
        // w przeciwnym razie fallback do nazwy GO.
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

    static int SafeHP(ActorRuntime rt)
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

    static int SafeHPMax(ActorRuntime rt)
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

    static Sprite SafePortrait(ActorRuntime rt)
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

    static Color ChooseContrastingTextColor(Color bg)
    {
        float L = 0.2126f * bg.r + 0.7152f * bg.g + 0.0722f * bg.b;
        return (L > 0.5f) ? Color.black : Color.white;
    }
}
