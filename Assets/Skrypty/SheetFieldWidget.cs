using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class SheetFieldWidget : MonoBehaviour
{
    [Header("Data")]
    public string fieldId = "Field";
    public TMP_InputField input;

    [Header("Selection visuals (optional)")]
    [SerializeField] Image _outline; // cienka ramka (Sliced)

    public bool IsSelected { get; private set; }

    void Reset()
    {
        input = GetComponentInChildren<TMP_InputField>(true);
    }

    public void SetId(string newId)
    {
        if (string.IsNullOrWhiteSpace(newId)) return;
        fieldId = newId.Trim();
        gameObject.name = "Field." + fieldId;
        Debug.Log($"[Widget] SetId -> '{fieldId}' (GO='{name}')");
    }

    public void Select()
    {
        SetSelected(true);

        // ODZNACZ WSZYSTKIE POZOSTA£E POD OverlaysRoot (rodzeñstwo)
        var overlay = GetComponentInParent<SheetOverlayController>();
        if (overlay && overlay.overlaysRoot)
        {
            var root = overlay.overlaysRoot;
            for (int i = 0; i < root.childCount; i++)
            {
                var w = root.GetChild(i).GetComponent<SheetFieldWidget>();
                if (w && w != this) w.SetSelected(false);
            }
        }

        Debug.Log($"[Widget] Select -> '{fieldId}'");
    }

    public void SetSelected(bool on)
    {
        IsSelected = on;
        if (_outline)
        {
            _outline.enabled = on;
            _outline.color = on ? new Color(0.25f, 0.6f, 1f, 0.9f) : new Color(0, 0, 0, 0);
        }
        var res = GetComponent<DraggableResizableUI>();
        if (res) res.ShowHandles(on);
    }

    /// <summary>
    /// Konwertuje widget na FieldRecord zgodnie z Twoj¹ aktualn¹ definicj¹ klasy FieldRecord.
    /// </summary>
    public FieldRecord ToFieldRecord()
    {
        var rt = GetComponent<RectTransform>();
        var textComp = input != null ? input.textComponent : null;

        return new FieldRecord
        {
            id = fieldId,
            type = input != null ? "InputField" : "Unknown",
            text = input != null ? input.text : "",
            anchoredPosition = rt != null ? rt.anchoredPosition : Vector2.zero,
            sizeDelta = rt != null ? rt.sizeDelta : Vector2.zero,
            anchorMin = rt != null ? rt.anchorMin : Vector2.zero,
            anchorMax = rt != null ? rt.anchorMax : Vector2.one,
            pivot = rt != null ? rt.pivot : new Vector2(0.5f, 0.5f),
            fontSize = textComp != null ? Mathf.RoundToInt(textComp.fontSize) : 14,
            interactable = input != null ? input.interactable : false,
            readOnly = input != null ? !input.interactable : true,
            textWrappingMode = textComp != null ? textComp.textWrappingMode.ToString() : "Normal",
            materialName = textComp != null && textComp.fontMaterial != null ? textComp.fontMaterial.name : ""
        };
    }
}
