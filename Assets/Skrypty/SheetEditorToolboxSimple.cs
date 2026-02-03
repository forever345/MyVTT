// SheetEditorToolboxSimple.cs
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SheetEditorToolboxSimple : MonoBehaviour
{
    [Header("Refs")]
    public SheetOverlayController overlay;
    public TMP_InputField inpFieldId;
    public Button btnAddOrEdit;
    public Button btnDelete; // opcjonalnie

    private const bool LOG = false;

    // stan zaznaczenia (prosto: kto jest zaznaczony)
    SheetFieldWidget _selected;

    // anty-„cofanie” po rename (na u³amek sekundy wstrzymujemy mirroring)
    float _suppressMirrorUntil = 0f;
    string _lastMirroredId = null;

    void Awake()
    {
        if (btnAddOrEdit) btnAddOrEdit.onClick.AddListener(OnAddOrEdit);
        if (btnDelete) btnDelete.onClick.AddListener(OnDelete);
        if (LOG) Debug.Log("[Toolbox] Awake");
    }

    void Update()
    {
        var ov = GetOverlay();
        if (!ov || !ov.overlaysRoot)
            return;

        // wybór zaznaczonego
        SheetFieldWidget newSel = null;
        for (int i = 0; i < ov.overlaysRoot.childCount; i++)
        {
            var w = ov.overlaysRoot.GetChild(i).GetComponent<SheetFieldWidget>();
            if (w && w.IsSelected) { newSel = w; break; }
        }

        if (newSel != _selected)
        {
            _selected = newSel;
            Debug.Log("[Toolbox] Selection changed -> " + (_selected ? _selected.fieldId : "(none)"));

            // przy zmianie selekcji: od razu zmirrorrwuj ID i zapamiêtaj co wstawiliœmy
            if (_selected && inpFieldId)
            {
                inpFieldId.SetTextWithoutNotify(_selected.fieldId);
                _lastMirroredId = _selected.fieldId;
            }
        }

        // label przycisku
        var label = btnAddOrEdit ? btnAddOrEdit.GetComponentInChildren<TMP_Text>() : null;
        if (label) label.text = _selected ? "Edit ID" : "Add Field";

        // MIRRORING: tylko gdy NIE fokus i tylko gdy tekst == ostatni mirroring
        if (_selected && inpFieldId && !inpFieldId.isFocused && Time.unscaledTime >= _suppressMirrorUntil)
        {
            string desired = _selected.fieldId;
            string current = inpFieldId.text;

            // Mirror tylko jeœli user nie zmieni³ pola (wci¹¿ jest to co my ostatnio wstawiliœmy)
            if (current == _lastMirroredId && current != desired)
            {
                Debug.Log($"[Toolbox] Mirror ID -> '{desired}'");
                inpFieldId.SetTextWithoutNotify(desired);
                _lastMirroredId = desired;
            }
        }
    }


    void OnAddOrEdit()
    {
        var ov = GetOverlay();
        if (!ov)
        {
            Debug.LogError("[Toolbox] Brak referencji do SheetOverlayController.");
            return;
        }

        string idFromUI = (inpFieldId ? inpFieldId.text : null);
        if (string.IsNullOrWhiteSpace(idFromUI)) idFromUI = "Field" + Random.Range(100, 999);

        // jeœli nic nie jest zaznaczone -> dodaj nowe pole
        if (_selected == null)
        {
            Debug.Log($"[Toolbox] ADD field id='{idFromUI}'");
            var go = ov.CreateInputField(idFromUI, new Vector2(24, 24), new Vector2(160, 32));
            var w = go ? go.GetComponent<SheetFieldWidget>() : null;
            if (w) w.Select();
            // po dodaniu zrób krótkie wstrzymanie mirroringu
            _suppressMirrorUntil = Time.unscaledTime + 0.15f;
            return;
        }

        // edycja ID zaznaczonego pola
        Debug.Log($"[Toolbox] EDIT ID: current='{_selected.fieldId}' -> new='{idFromUI}'");
        bool ok = ov.ApplyIdChangeInDictionary(_selected, idFromUI);
        if (!ok)
        {
            Debug.LogWarning($"[Toolbox] Rename FAILED -> zostaje '{_selected.fieldId}' (docelowe '{idFromUI}' jest zajête albo nie znaleziono wpisu).");
            // zsynchronizuj UI z aktualnym (starym) ID, ¿eby nie skaka³o
            if (inpFieldId && !inpFieldId.isFocused)
                inpFieldId.SetTextWithoutNotify(_selected.fieldId);
            _suppressMirrorUntil = Time.unscaledTime + 0.10f;
            return;
        }

        // sukces
        _selected.SetId(idFromUI);
        Debug.Log($"[Toolbox] Rename OK -> now '{_selected.fieldId}' (GO='{_selected.gameObject.name}')");

        if (inpFieldId && !inpFieldId.isFocused)
            inpFieldId.SetTextWithoutNotify(idFromUI);

        // zaktualizuj pamiêæ ostatniego mirroringu, ¿eby Update nie "cofn¹³"
        _lastMirroredId = idFromUI;
        _suppressMirrorUntil = Time.unscaledTime + 0.15f;

    }

    void OnDelete()
    {
        if (_selected == null) return;
        var ov = GetOverlay();
        if (!ov) return;

        Debug.Log($"[Toolbox] DELETE '{_selected.fieldId}'");
        ov.RemoveFromDictionary(_selected.fieldId);
        Destroy(_selected.gameObject);
        _selected = null;

        // wyczyœæ UI
        if (inpFieldId && !inpFieldId.isFocused)
            inpFieldId.SetTextWithoutNotify("");
    }

    SheetOverlayController GetOverlay()
    {
        if (overlay) return overlay;

        // spróbuj z panelu edytora (najpewniejsze Ÿród³o)
        var p = GetComponentInParent<SheetEditorPanelController>();
        if (p && p.overlay) overlay = p.overlay;

        // fallback scenowy (z uwzglêdnieniem nieaktywnego)
        if (!overlay)
        {
#if UNITY_2023_1_OR_NEWER
            overlay = Object.FindFirstObjectByType<SheetOverlayController>(FindObjectsInactive.Include);
#else
            overlay = Object.FindObjectOfType<SheetOverlayController>(true);
#endif
        }

        return overlay;
    }
}
