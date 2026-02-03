using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Collections.Generic;

public class ManageGroupsPanelController : MonoBehaviour
{
    [Header("Systems")]
    public UIManager ui;
    public string panelId = "ManageGroupsPanel";
    public GameSetupPanelController gameSetup;   // musi mieć GetGroupsCopy/ApplyGroupsFrom
    public ActorsRegistry registry;              // lista aktorów dostępnych w sesji

    // --- AddGroupSection ---
    [Header("AddGroupSection")]
    public TMP_InputField newGroupNameInput;     // np. "Group"
    public TMP_InputField newGroupColorHexInput; // np. "#00BCD4" (opcjonalnie, zostaw jak jest)
    public Button btnAddGroup;

    // --- GroupsSection (poziomy scroll kolumn) ---
    [Header("GroupsSection")]
    public ScrollRect groupsScroll;              // Horizontal ✔ Vertical ✖
    public RectTransform groupsContent;          // Viewport/Content (HLayout + CSF Horizontal=Preferred)
    public GameObject groupColumnPrefab;         // prefab kolumny grupy

    // --- Footer ---
    [Header("Footer")]
    public Button btnCancel, btnApply, btnOK;

    // --- Layout tuning ---
    [Header("Layout")]
    public float columnMinWidth = 280f;          // min szerokość jednej kolumny
    public float columnMaxWidth = 480f;          // 0 = brak sufitu

    [Header("Member Picker")]
    public bool addMemberOpensPicker = true;                         // używaj pickera
    public MemberPickerPanelController memberPicker;                 // podepnij (albo znajdziemy)


    // ===== runtime =====
    List<GroupDTO> _working = new();             // kopia robocza grup (edycja bez dotykania sesji)
    Dictionary<string, RectTransform> _columns = new(); // kolumny po id

    void Awake()
    {
        if (btnAddGroup) btnAddGroup.onClick.AddListener(OnAddGroup);
        if (btnCancel) btnCancel.onClick.AddListener(OnCancel);
        if (btnApply) btnApply.onClick.AddListener(OnApply);
        if (btnOK) btnOK.onClick.AddListener(OnOK);
    }

    void OnEnable()
    {
        _working = gameSetup ? gameSetup.GetGroupsCopy() : new List<GroupDTO>();
        if (newGroupNameInput) newGroupNameInput.text = "Group";
        if (newGroupColorHexInput) newGroupColorHexInput.text = "#00BCD4";
        RebuildAll();
    }

    // ================== AddGroupSection ==================
    void OnAddGroup()
    {
        string name = string.IsNullOrWhiteSpace(newGroupNameInput?.text) ? "Group" : newGroupNameInput.text.Trim();
        Color color = Color.cyan;
        if (newGroupColorHexInput && ColorUtility.TryParseHtmlString(newGroupColorHexInput.text, out var c)) color = c;

        _working.Add(new GroupDTO { id = Guid.NewGuid().ToString(), name = name, color = color });
        RebuildAll();
    }

    public void AddMemberByName(string groupId, string actorName)
    {
        var g = _working.Find(x => x.id == groupId);
        if (g == null) { Debug.LogWarning("[ManageGroups] AddMemberByName: group not found: " + groupId); return; }

        if (string.IsNullOrWhiteSpace(actorName)) return;
        if (g.members == null) g.members = new List<string>();
        if (!g.members.Contains(actorName)) g.members.Add(actorName);

        // odśwież tylko tę kolumnę
        if (_columns.TryGetValue(groupId, out var col) && col)
        {
            var memContent = col.Find("MembersScroll/Viewport/Content") as RectTransform;
            if (memContent) RebuildMembers(g, memContent);
        }
        else
        {
            RebuildAll();
        }
    }

    public void AddMembersByNames(string groupId, List<string> names)
    {
        if (names == null || names.Count == 0) return;
        var g = FindWorkingGroupById(groupId);
        if (g == null) { Debug.LogWarning("[ManageGroups] Group not found: " + groupId); return; }
        if (g.members == null) g.members = new List<string>();

        bool changed = false;
        foreach (var n in names)
        {
            if (string.IsNullOrWhiteSpace(n)) continue;
            if (!g.members.Contains(n)) { g.members.Add(n); changed = true; }
        }

        if (!changed) return;

        // odśwież tylko tę kolumnę (jeśli istnieje), inaczej całość
        if (_columns != null && _columns.TryGetValue(groupId, out var col) && col)
        {
            var memContent = col.Find("MembersScroll/Viewport/Content") as RectTransform;
            if (memContent) RebuildMembers(g, memContent);
        }
        else
        {
            RebuildAll();
        }
    }


    public GroupDTO FindWorkingGroupById(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (_working == null) return null;
        return _working.Find(g => g != null && g.id == id);
    }


    // ================== Build UI (Groups) ==================
    void RebuildAll()
    {
        if (!groupsContent || !groupColumnPrefab) return;

        // wyczyść istniejące kolumny
        for (int i = groupsContent.childCount - 1; i >= 0; i--)
            Destroy(groupsContent.GetChild(i).gameObject);
        _columns.Clear();

        foreach (var g in _working)
        {
            var colGO = Instantiate(groupColumnPrefab, groupsContent);
            colGO.name = "Group." + (string.IsNullOrWhiteSpace(g.name) ? "Group" : g.name);
            var colRT = colGO.GetComponent<RectTransform>();
            _columns[g.id] = colRT;

            // --- HeaderRow ---
            var colorTag = colGO.transform.Find("HeaderRow/ColorTag")?.GetComponent<Image>();
            var nameInp = colGO.transform.Find("HeaderRow/GroupNameInput")?.GetComponent<TMP_InputField>();

            if (colorTag) colorTag.color = g.color;

            // input jako label (poza edycją)
            if (nameInp)
            {
                string safeName = string.IsNullOrWhiteSpace(g.name) ? "Group" : g.name;
                nameInp.text = safeName;
                nameInp.interactable = false;
                nameInp.readOnly = true;

                var cCaret = nameInp.caretColor; cCaret.a = 0f; nameInp.caretColor = cCaret;
                var cSel = nameInp.selectionColor; cSel.a = 0f; nameInp.selectionColor = cSel;

                var inpBg = nameInp.GetComponent<Image>();
                if (inpBg) { inpBg.enabled = false; inpBg.raycastTarget = false; }
            }

            // --- ActionsRow ---
            var btnRemove = colGO.transform.Find("ActionsRow/Btn.RemoveGroup")?.GetComponent<Button>();
            var tglEdit = colGO.transform.Find("ActionsRow/tgl.EditName")?.GetComponent<Toggle>();
            var btnAddMem = colGO.transform.Find("ActionsRow/Btn.AddMember")?.GetComponent<Button>();

            if (btnRemove) btnRemove.onClick.RemoveAllListeners();
            if (btnRemove) btnRemove.onClick.AddListener(() => RemoveGroup(g.id));

            // UPEWNIJ SIĘ, że na tgl.EditName NIE ma komponentu Button (usuń go z prefab/instancji)
            if (tglEdit)
            {
                tglEdit.onValueChanged.RemoveAllListeners();
                tglEdit.isOn = false; // start: tryb label

                tglEdit.onValueChanged.AddListener(on =>
                {
                    if (!nameInp) return;

                    if (on)
                    {
                        // WŁĄCZONO EDYCJĘ
                        nameInp.interactable = true;
                        nameInp.readOnly = false;

                        var cCaretOn = nameInp.caretColor; cCaretOn.a = 1f; nameInp.caretColor = cCaretOn;
                        var cSelOn = nameInp.selectionColor; cSelOn.a = 0.35f; nameInp.selectionColor = cSelOn;

                        var bg = nameInp.GetComponent<Image>();
                        if (bg) { bg.enabled = true; bg.raycastTarget = true; }

                        nameInp.text = g.name;
                        nameInp.Select();
                        nameInp.caretPosition = nameInp.text.Length;

                        nameInp.onEndEdit.RemoveAllListeners();
                        nameInp.onEndEdit.AddListener(val =>
                        {
                            var nv = string.IsNullOrWhiteSpace(val) ? "Group" : val.Trim();
                            g.name = nv;
                            colGO.name = "Group." + nv;

                            // wyłącz edycję
                            tglEdit.isOn = false;
                        });
                    }
                    else
                    {
                        // WYŁĄCZONO EDYCJĘ — zatwierdź i wróć do labela
                        var val = nameInp.text;
                        var nv = string.IsNullOrWhiteSpace(val) ? "Group" : val.Trim();
                        g.name = nv;
                        colGO.name = "Group." + nv;

                        nameInp.text = nv;
                        nameInp.interactable = false;
                        nameInp.readOnly = true;

                        var cCaretOff = nameInp.caretColor; cCaretOff.a = 0f; nameInp.caretColor = cCaretOff;
                        var cSelOff = nameInp.selectionColor; cSelOff.a = 0f; nameInp.selectionColor = cSelOff;

                        var bg = nameInp.GetComponent<Image>();
                        if (bg) { bg.enabled = false; bg.raycastTarget = false; }

                        nameInp.onEndEdit.RemoveAllListeners();
                    }
                });
            }

            if (btnAddMem)
            {
                btnAddMem.onClick.RemoveAllListeners();
                btnAddMem.onClick.AddListener(() =>
                {
                    if (addMemberOpensPicker)
                    {
                        var picker = memberPicker;
#if UNITY_2022_3_OR_NEWER
                        if (!picker) picker = FindFirstObjectByType<MemberPickerPanelController>();
#else
            if (!picker) picker = FindObjectOfType<MemberPickerPanelController>();
#endif
                        if (picker)
                        {
                            picker.Open(this, g.id);
                            ui?.Open("MemberPickerPanel");
                        }
                        else
                        {
                            Debug.LogWarning("[ManageGroups] MemberPickerPanelController not found. Falling back to quick add.");
                            QuickAddFirstFreeActor(g.id);
                        }
                    }
                    else
                    {
                        QuickAddFirstFreeActor(g.id);
                    }
                });
            }


            // --- Members list ---
            var memContent = colGO.transform.Find("MembersScroll/Viewport/Content") as RectTransform;
            RebuildMembers(g, memContent);
        }

        // odśwież layout i dopasuj kolumny do viewportu
        LayoutRebuilder.ForceRebuildLayoutImmediate(groupsContent);
        Canvas.ForceUpdateCanvases();
        FitColumnsToViewport();
    }


    void RebuildMembers(GroupDTO g, RectTransform memContent)
    {
        if (!memContent) return;

        // wyczyść stare dzieci
        for (int i = memContent.childCount - 1; i >= 0; i--)
            Destroy(memContent.GetChild(i).gameObject);

        const float ROW_H = 28f;   // wysokość wiersza
        const float BTN_W = 26f;   // szerokość przycisku usuń
        const float PADDING = 4f;

        foreach (var name in g.members)
        {
            // === ROW ===
            var row = new GameObject("MemberItem",
                typeof(RectTransform),
                typeof(HorizontalLayoutGroup),
                typeof(LayoutElement),
                typeof(Image)); // subtelne tło – pomaga „zobaczyć” hitbox

            var rt = row.GetComponent<RectTransform>();
            rt.SetParent(memContent, false);
            rt.localScale = Vector3.one;

            // tło (możesz ustawić alpha = 0f, jeśli nie chcesz żadnego)
            var bg = row.GetComponent<Image>();
            bg.raycastTarget = false;
            bg.color = new Color(1f, 1f, 1f, 0.03f);

            // layout poziomy
            var h = row.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 6;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;   // <-- BYŁO false, ma być true
            h.padding = new RectOffset((int)PADDING, (int)PADDING, (int)PADDING, (int)PADDING);

            // rozmiar wiersza (KLUCZOWE – inaczej zwinie do ~0-10px)
            var le = row.GetComponent<LayoutElement>();
            le.minHeight = ROW_H;
            le.preferredHeight = ROW_H;

            // === LABEL ===
            var labelGO = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(UnityEngine.UI.Outline));
            labelGO.transform.SetParent(row.transform, false);

            var labelRT = labelGO.GetComponent<RectTransform>();
            labelRT.anchorMin = new Vector2(0, 0);
            labelRT.anchorMax = new Vector2(0, 1);
            labelRT.offsetMin = new Vector2(0, 0);
            labelRT.offsetMax = new Vector2(0, 0);

            var tmp = labelGO.GetComponent<TextMeshProUGUI>();
            tmp.text = name;
            tmp.fontSize = 16;
            tmp.enableAutoSizing = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;

            // Auto-kontrast + obrys (Outline z UI – działa od razu)
            var rowBg = bg ? bg.color : new Color(0.1f, 0.1f, 0.1f, 1f);
            tmp.color = ChooseContrastingTextColor(rowBg);     // czarny lub biały
            var outline = labelGO.GetComponent<UnityEngine.UI.Outline>();
            outline.effectColor = (tmp.color == Color.white) ? new Color(0f, 0f, 0f, 0.9f) : new Color(1f, 1f, 1f, 0.9f);
            outline.effectDistance = new Vector2(1f, -1f);

            // === SPACER (wypycha przycisk na prawo) ===
            var spacer = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
            spacer.transform.SetParent(row.transform, false);
            var spLE = spacer.GetComponent<LayoutElement>();
            spLE.flexibleWidth = 1;

            // === BTN REMOVE ===
            var btnGO = new GameObject("Btn.Remove", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGO.transform.SetParent(row.transform, false);

            // stała szerokość przycisku; wysokość wiersza nada VLG + LayoutElement z wiersza
            var btnRT = btnGO.GetComponent<RectTransform>();
            btnRT.localScale = Vector3.one;

            // wysokość przycisku = wysokość wiersza - paddingi
            float btnH = ROW_H - 2f * PADDING;
            var btnLE = btnGO.GetComponent<LayoutElement>();
            btnLE.minWidth = BTN_W;
            btnLE.preferredWidth = BTN_W;
            btnLE.minHeight = btnH;             // <-- NOWE
            btnLE.preferredHeight = btnH;       // <-- NOWE

            var btnImg = btnGO.GetComponent<Image>();
            btnImg.raycastTarget = true;
            btnImg.type = Image.Type.Sliced; // jeśli nie używasz 9-slice, zmień na Simple
            btnImg.color = new Color(0f, 0f, 0f, 0.10f); // delikatne tło przycisku (pasek, który widziałeś)

            var btn = btnGO.GetComponent<Button>();
            btn.targetGraphic = btnImg;
            btn.onClick.AddListener(() =>
            {
                g.members.Remove(name);
                RebuildMembers(g, memContent);
            });

            // caption „×”
            var capGO = new GameObject("Caption", typeof(RectTransform), typeof(TextMeshProUGUI));
            capGO.transform.SetParent(btnGO.transform, false);
            var cap = capGO.GetComponent<TextMeshProUGUI>();
            cap.alignment = TextAlignmentOptions.Center;
            cap.text = "×";
            cap.fontSize = 18;
            cap.enableAutoSizing = true;
            cap.raycastTarget = false;
            var capRT = capGO.GetComponent<RectTransform>();
            capRT.anchorMin = Vector2.zero; capRT.anchorMax = Vector2.one;
            capRT.offsetMin = Vector2.zero; capRT.offsetMax = Vector2.zero;

            // (opcjonalnie) dopasuj kolor „×” do labela
            cap.color = tmp.color;
            var capOutline = capGO.AddComponent<UnityEngine.UI.Outline>();
            capOutline.effectColor = outline.effectColor;
            capOutline.effectDistance = outline.effectDistance;
        }

        // odśwież layouty
        LayoutRebuilder.ForceRebuildLayoutImmediate(memContent);
        Canvas.ForceUpdateCanvases();
    }

    // Prostutka heurystyka: czarny tekst na jasnym tle, biały na ciemnym
    static Color ChooseContrastingTextColor(Color bg)
    {
        // luminancja przybliżona (SRGB): 0..1
        float L = 0.2126f * bg.r + 0.7152f * bg.g + 0.0722f * bg.b;
        return (L > 0.5f) ? Color.black : Color.white;
    }

    void RemoveGroup(string id)
    {
        _working.RemoveAll(x => x.id == id);
        RebuildAll();
    }

    // Dodaj pierwszego aktora z registry, którego nie ma jeszcze w grupie
    void QuickAddFirstFreeActor(string groupId)
    {
        if (registry != null) registry.RebuildFromSceneIfEmpty();
        var g = _working.Find(x => x.id == groupId);
        if (g == null || registry == null || registry.actors == null) return;

        foreach (var a in registry.actors)
        {
            if (a == null || string.IsNullOrEmpty(a.name)) continue;
            if (!g.members.Contains(a.name))
            {
                g.members.Add(a.name);

                // odśwież tylko kolumnę tej grupy
                if (_columns.TryGetValue(groupId, out var col))
                {
                    var memContent = col ? col.Find("MembersScroll/Viewport/Content") as RectTransform : null;
                    RebuildMembers(g, memContent);
                }
                return;
            }
        }
        // wszyscy już są – nic nie dodajemy (później zrobimy picker)
    }

    // Równe kolumny do chwili, aż dojdziemy do minWidth; wtedy działa poziomy scroll
    void FitColumnsToViewport()
    {
        if (!groupsScroll || !groupsContent) return;

        float vp = groupsScroll.viewport ? groupsScroll.viewport.rect.width
                                         : ((RectTransform)groupsScroll.transform).rect.width;
        if (vp <= 0f) return;

        var hl = groupsContent.GetComponent<HorizontalLayoutGroup>();
        float spacing = hl ? hl.spacing : 0f;
        float padL = hl ? hl.padding.left : 0f;
        float padR = hl ? hl.padding.right : 0f;

        int n = groupsContent.childCount;
        if (n <= 0) return;

        float totalSpacing = spacing * Mathf.Max(0, n - 1);
        float avail = Mathf.Max(0f, vp - padL - padR - totalSpacing);

        float target = (n > 0) ? (avail / n) : columnMinWidth;
        if (columnMaxWidth > 0f) target = Mathf.Min(target, columnMaxWidth);
        target = Mathf.Max(target, columnMinWidth);

        for (int i = 0; i < n; i++)
        {
            var ch = groupsContent.GetChild(i) as RectTransform;
            if (!ch) continue;
            var le = ch.GetComponent<LayoutElement>() ?? ch.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = target;
            le.minWidth = columnMinWidth;
            le.flexibleWidth = 0f;
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(groupsContent);
        Canvas.ForceUpdateCanvases();
    }

    // ================== Footer ==================
    void OnApply()
    {
        gameSetup?.ApplyGroupsFrom(new List<GroupDTO>(_working));
        // (opcjonalnie) JsonIO.Save("SaveGame.json", gameSetup.CurrentSession); // jeśli udostępnisz
    }

    void OnOK()
    {
        OnApply();
        if (ui) ui.Close(panelId);
    }

    void OnCancel()
    {
        if (ui) ui.Close(panelId);
    }
}
