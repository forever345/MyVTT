using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;

public class SheetOverlayController : MonoBehaviour
{
    [Header("Refs")]
    public RectTransform overlaysRoot;      // rozciągnięty na PageImage
    public RectTransform pageRoot;

    [Header("Factory (optional)")]
    [SerializeField] Sprite _fieldBgSprite;

    // runtime
    private readonly Dictionary<string, Component> _fieldByKey = new();
    private ActorBarController.ActorInfo _actor;

    [HideInInspector] public int currentPageIndex = 0;

    // ====== API ======

    public void SetupFor(ActorBarController.ActorInfo actor, int pageIndex)
    {
        _actor = actor;
        currentPageIndex = pageIndex;
        ClearChildren(overlaysRoot);
        _fieldByKey.Clear();
    }

    /// <summary>
    /// Tworzy edytowalne pole (TMP_InputField) w układzie top-left (anchor/pivot top-left).
    /// fieldId może być dowolny – zostanie znormalizowany do klucza SSOT (SheetKeys) przez NormalizeKey().
    /// </summary>
    public GameObject CreateInputField(string fieldId, Vector2 topLeftPx, Vector2 sizePx)
    {
        // 1) kanonizacja ID -> klucz (zgodny z SSOT)
        string key = SheetKeys.Normalize(fieldId);
        if (string.IsNullOrWhiteSpace(key))
            key = string.IsNullOrWhiteSpace(fieldId) ? "Field" + UnityEngine.Random.Range(100, 999) : fieldId;

        if (_fieldByKey.TryGetValue(key, out var existing) && existing)
            return (existing as Component)?.gameObject;

        // --- kontener pola ---
        var go = new GameObject("Field." + key, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(overlaysRoot, false);

        // STAŁE kotwiczenie: top-left
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);

        // pozycja i rozmiar
        rt.anchoredPosition = new Vector2(topLeftPx.x, -topLeftPx.y);
        if (sizePx.x < 80f) sizePx.x = 160f;
        if (sizePx.y < 24f) sizePx.y = 32f;
        rt.sizeDelta = sizePx;

        // tło (przechwyt raycastów)
        var bg = go.AddComponent<Image>();
        bg.raycastTarget = true;
        if (_fieldBgSprite) { bg.sprite = _fieldBgSprite; bg.type = Image.Type.Sliced; }
        else bg.color = new Color(1, 1, 1, 0.08f);

        // --- Input (pełne wypełnienie wewnątrz kontenera) ---
        var inpGO = new GameObject("Input", typeof(RectTransform));
        var inpRT = inpGO.GetComponent<RectTransform>();
        inpRT.SetParent(rt, false);
        inpRT.anchorMin = Vector2.zero; inpRT.anchorMax = Vector2.one;
        inpRT.offsetMin = new Vector2(6, 4); inpRT.offsetMax = new Vector2(-6, -4);

        var inp = inpGO.AddComponent<TMP_InputField>();

        // viewport + text
        var textGO = new GameObject("Text", typeof(RectTransform));
        var textRT = textGO.GetComponent<RectTransform>();
        textRT.SetParent(inpRT, false);
        textRT.anchorMin = Vector2.zero; textRT.anchorMax = Vector2.one;
        textRT.offsetMin = Vector2.zero; textRT.offsetMax = Vector2.zero;

        var txt = textGO.AddComponent<TextMeshProUGUI>();
        txt.alignment = TextAlignmentOptions.MidlineLeft;
        txt.enableAutoSizing = true;

        // outline (instancja materiału)
        if (txt.fontSharedMaterial != null)
        {
            var mat = new Material(txt.fontSharedMaterial);
            mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.25f);
            mat.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
            mat.EnableKeyword("OUTLINE_ON");
            txt.fontMaterial = mat;
            txt.SetVerticesDirty();
            txt.SetLayoutDirty();
        }

        // placeholder
        var phGO = new GameObject("Placeholder", typeof(RectTransform));
        var phRT = phGO.GetComponent<RectTransform>();
        phRT.SetParent(inpRT, false);
        phRT.anchorMin = Vector2.zero; phRT.anchorMax = Vector2.one;
        phRT.offsetMin = Vector2.zero; phRT.offsetMax = Vector2.zero;

        var ph = phGO.AddComponent<TextMeshProUGUI>();
        ph.text = "";
        ph.fontStyle = FontStyles.Italic;
        ph.color = new Color(1, 1, 1, 0.35f);
        ph.raycastTarget = false;

        // podpięcia TMP
        inp.textViewport = textRT;
        inp.textComponent = txt;
        inp.placeholder = ph;
        inp.contentType = TMP_InputField.ContentType.Standard;
        inp.resetOnDeActivation = false;
        inp.shouldHideMobileInput = false;

        // widget + drag/resize
        var widget = go.AddComponent<SheetFieldWidget>();
        widget.fieldId = key;   // <- używamy już znormalizowanego
        widget.input = inp;

        var dragRes = go.AddComponent<DraggableResizableUI>();
        dragRes.boundary = overlaysRoot;

        // zaznaczanie
        {
            var et = go.AddComponent<EventTrigger>();
            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(_ => widget.Select());
            et.triggers.Add(down);

            // cap + forward drag (tylko na inpGO)
            var cap = inpGO.AddComponent<Image>();
            cap.color = new Color(1, 1, 1, 0.001f);
            cap.raycastTarget = true;
            var et2 = inpGO.AddComponent<EventTrigger>();
            var down2 = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down2.callback.AddListener(_ => widget.Select());
            et2.triggers.Add(down2);

            inpGO.AddComponent<ForwardDragToParent>();
        }

        _fieldByKey[key] = inp;

        // === [AUTO BIND: TMPFieldEndpoint] ===
        var ep = go.AddComponent<TMPFieldEndpoint>();
#if UNITY_2022_3_OR_NEWER
        var editor = UnityEngine.Object.FindFirstObjectByType<SheetEditorPanelController>(FindObjectsInactive.Include);
        var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(FindObjectsInactive.Include);
#else
        var editor = UnityEngine.Object.FindObjectOfType<SheetEditorPanelController>();
        var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif

        // actorId z edytora (preferowane), fallback z ActorBarController.ActorInfo
        ep.actorId = editor ? editor.CurrentActorName : (_actor != null ? _actor.actorName : null);
        ep.key = key;
        ep.input = inp;

        if (string.IsNullOrWhiteSpace(ep.actorId))
            Debug.LogWarning("[Overlay] TMPFieldEndpoint: actorId is null/empty (sprawdź CurrentActorName/ActorInfo).");

        bridge?.TryRegister(ep);

        if (bridge != null)
            Debug.Log($"[Overlay] Registered TMPFieldEndpoint actor='{ep.actorId}' key='{ep.key}'");

        // startowa wartość pusta (spina TMP); bridge po chwili zrobi pull
        inp.SetTextWithoutNotify("");
        inp.ForceLabelUpdate();

        return go;
    }

    public SheetFieldWidget FindWidgetById(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        id = SheetKeys.Normalize(id);
        if (_fieldByKey.TryGetValue(id, out var comp) && comp)
            return (comp as Component)?.GetComponentInParent<SheetFieldWidget>();
        return null;
    }

    public bool ApplyIdChangeInDictionary(SheetFieldWidget widget, string newId)
    {
        if (widget == null || string.IsNullOrWhiteSpace(newId)) return false;

        string oldKey = null;
        Component comp = null;

        foreach (var kv in _fieldByKey)
        {
            var c = kv.Value as Component;
            if (!c) continue;
            var w = c.GetComponentInParent<SheetFieldWidget>();
            if (w == widget) { oldKey = kv.Key; comp = c; break; }
        }

        if (oldKey == null) return false;

        // kanonizacja nowego ID
        string normalized = SheetKeys.Normalize(newId);
        if (string.IsNullOrWhiteSpace(normalized)) normalized = newId;

        if (oldKey == normalized) return true;
        if (_fieldByKey.ContainsKey(normalized))
        {
            Debug.LogWarning($"[Overlay] ID '{normalized}' już istnieje. Zostaje '{oldKey}'.");
            return false;
        }

        _fieldByKey.Remove(oldKey);
        _fieldByKey[normalized] = comp;

        // uaktualnij nazwy i endpoint key
        if (comp)
        {
            var go = comp.gameObject;
            go.name = "Field." + normalized;

            var w = go.GetComponent<SheetFieldWidget>();
            if (w) w.fieldId = normalized;

            var ep = go.GetComponent<TMPFieldEndpoint>();
            if (ep) ep.key = normalized;
        }

        return true;
    }

    public void RemoveFromDictionary(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        id = SheetKeys.Normalize(id);
        if (_fieldByKey.ContainsKey(id)) _fieldByKey.Remove(id);
    }

    // ====== Wartości (lokalne – tylko dla edytora, SSOT i tak rządzi) ======

    public Dictionary<string, string> ReadValues()
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var kv in _fieldByKey)
        {
            switch (kv.Value)
            {
                case TMP_InputField inp: d[kv.Key] = inp.text ?? ""; break;
                case Toggle tgl: d[kv.Key] = tgl.isOn ? "true" : "false"; break;
            }
        }
        return d;
    }

    public void ApplyValues(Dictionary<string, string> values)
    {
        if (values == null) return;
        foreach (var kv in _fieldByKey)
        {
            if (!values.TryGetValue(kv.Key, out var s)) continue;
            switch (kv.Value)
            {
                case TMP_InputField inp: inp.SetTextWithoutNotify(s ?? ""); break;
                case Toggle tgl: tgl.isOn = (s == "true" || s == "1"); break;
            }
        }
    }

    // ====== Odtwarzanie z rekordów (layout) ======

    /// <summary>
    /// Wersja do edytora (readOnly=false) i do runtime podglądu (readOnly=true).
    /// </summary>
    public void RebuildFromRecords(List<FieldRecord> layout, Dictionary<string, string> values, bool readOnly = false)
    {
        if (!overlaysRoot) return;

        // wyczyść
        for (int i = overlaysRoot.childCount - 1; i >= 0; i--)
            Destroy(overlaysRoot.GetChild(i).gameObject);
        _fieldByKey.Clear();

        if (layout == null || layout.Count == 0) return;

        var pageLayout = layout.FindAll(r => r != null && r.pageIndex == currentPageIndex);

        foreach (var rec in pageLayout)
        {
            var key = SheetKeys.Normalize(string.IsNullOrEmpty(rec.id) ? "" : rec.id);

            var go = new GameObject(string.IsNullOrEmpty(key) ? "Field" : "Field." + key, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(overlaysRoot, false);

            // geometra 1:1
            rt.anchorMin = rec.anchorMin;
            rt.anchorMax = rec.anchorMax;
            rt.pivot = rec.pivot;
            rt.anchoredPosition = rec.anchoredPosition;
            rt.sizeDelta = rec.sizeDelta;

            var bg = go.AddComponent<Image>();
            bg.raycastTarget = !readOnly;
            bg.color = new Color(1, 1, 1, readOnly ? 0f : 0.08f);

            if (readOnly)
            {
                // tylko TMP wyświetlający wartość
                var textGO = new GameObject("Text", typeof(RectTransform));
                var textRT = textGO.GetComponent<RectTransform>();
                textRT.SetParent(rt, false);
                textRT.anchorMin = Vector2.zero; textRT.anchorMax = Vector2.one;
                textRT.offsetMin = Vector2.zero; textRT.offsetMax = Vector2.zero;

                var t = textGO.AddComponent<TextMeshProUGUI>();
                t.raycastTarget = false;
                t.alignment = TextAlignmentOptions.MidlineLeft;
                t.enableAutoSizing = true;

                // Outline (instancja materiału)
                if (t.fontSharedMaterial != null)
                {
                    var mat = new Material(t.fontSharedMaterial);
                    mat.EnableKeyword("OUTLINE_ON");
                    mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.25f);
                    mat.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
                    t.fontMaterial = mat;
                }

                // 1) Sink do labela (pull z SSOT) — BEZ Configure()
                var sink = go.AddComponent<TMPTextSinkEndpoint>();
                string actorName = ResolveActorName();
                sink.actorId = actorName;
                sink.Target = t;
                sink.Keys = new List<string>();
                if (!string.IsNullOrWhiteSpace(key)) sink.Keys.Add(key);
                sink.Format = ""; // single-key

                // 2) Rejestracja w bridge’u
#if UNITY_2022_3_OR_NEWER
                var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(FindObjectsInactive.Include);
#else
                var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif
                bridge?.TryRegister(sink);

                // 3) Tekst początkowy (z values albo fallback z rekordu)
                string val = null;
                if (values != null && !string.IsNullOrEmpty(key)) values.TryGetValue(key, out val);
                t.text = !string.IsNullOrEmpty(val) ? val : (rec.text ?? "");
            }
            else
            {
                // --- EDYTOR: pełny input + drag/resize ---
                var inpGO = new GameObject("Input", typeof(RectTransform));
                var inpRT = inpGO.GetComponent<RectTransform>();
                inpRT.SetParent(rt, false);
                inpRT.anchorMin = Vector2.zero; inpRT.anchorMax = Vector2.one;
                inpRT.offsetMin = new Vector2(6, 4); inpRT.offsetMax = new Vector2(-6, -4);

                var inp = inpGO.AddComponent<TMP_InputField>();

                // viewport + text
                var textGO = new GameObject("Text", typeof(RectTransform));
                var textRT = textGO.GetComponent<RectTransform>();
                textRT.SetParent(inpRT, false);
                textRT.anchorMin = Vector2.zero; textRT.anchorMax = Vector2.one;
                textRT.offsetMin = Vector2.zero; textRT.offsetMax = Vector2.zero;

                var txt = textGO.AddComponent<TextMeshProUGUI>();
                txt.alignment = TextAlignmentOptions.MidlineLeft;
                txt.enableAutoSizing = true;

                // outline instancja
                if (txt.fontSharedMaterial != null)
                {
                    var mat = new Material(txt.fontSharedMaterial);
                    mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.25f);
                    mat.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
                    mat.EnableKeyword("OUTLINE_ON");
                    txt.fontMaterial = mat;
                    txt.SetVerticesDirty();
                    txt.SetLayoutDirty();
                }

                // placeholder
                var phGO = new GameObject("Placeholder", typeof(RectTransform));
                var phRT = phGO.GetComponent<RectTransform>();
                phRT.SetParent(inpRT, false);
                phRT.anchorMin = Vector2.zero; phRT.anchorMax = Vector2.one;
                phRT.offsetMin = Vector2.zero; phRT.offsetMax = Vector2.zero;

                var ph = phGO.AddComponent<TextMeshProUGUI>();
                ph.text = "";
                ph.fontStyle = FontStyles.Italic;
                ph.color = new Color(1, 1, 1, 0.35f);
                ph.raycastTarget = false;

                // spięcia TMP
                inp.textViewport = textRT;
                inp.textComponent = txt;
                inp.placeholder = ph;
                inp.contentType = TMP_InputField.ContentType.Standard;
                inp.resetOnDeActivation = false;
                inp.shouldHideMobileInput = false;

                // KOŃCOWA wartość tylko przez input
                string finalText = rec.text ?? "";
                if (values != null && !string.IsNullOrEmpty(key) && values.TryGetValue(key, out var fromDto))
                    finalText = fromDto ?? "";
                inp.SetTextWithoutNotify(finalText);
                inp.ForceLabelUpdate();

                // widget + drag/resize
                var widget = go.AddComponent<SheetFieldWidget>();
                widget.fieldId = string.IsNullOrEmpty(key) ? "Field" : key;
                widget.input = inp;

                var dragRes = go.AddComponent<DraggableResizableUI>();
                dragRes.boundary = overlaysRoot;

                // zaznaczanie
                var et = go.AddComponent<EventTrigger>();
                var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
                down.callback.AddListener(_ => widget.Select());
                et.triggers.Add(down);

                // cap + forward drag (tylko na inpGO)
                var cap = inpGO.AddComponent<Image>();
                cap.color = new Color(1, 1, 1, 0.001f);
                cap.raycastTarget = true;
                var et2 = inpGO.AddComponent<EventTrigger>();
                var down2 = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
                down2.callback.AddListener(_ => widget.Select());
                et2.triggers.Add(down2);
                inpGO.AddComponent<ForwardDragToParent>();

                // rejestracja
                _fieldByKey[widget.fieldId] = inp;

                // === [AUTO BIND: TMPFieldEndpoint] ===
                var ep = go.AddComponent<TMPFieldEndpoint>();
#if UNITY_2022_3_OR_NEWER
                var editor = UnityEngine.Object.FindFirstObjectByType<SheetEditorPanelController>(FindObjectsInactive.Include);
                var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(FindObjectsInactive.Include);
#else
                var editor = UnityEngine.Object.FindObjectOfType<SheetEditorPanelController>();
                var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif

                ep.actorId = editor ? editor.CurrentActorName : ResolveActorName();
                ep.key = widget.fieldId;   // już znormalizowany
                ep.input = inp;

                if (string.IsNullOrWhiteSpace(ep.actorId))
                    Debug.LogWarning("[Overlay] TMPFieldEndpoint: actorId is null/empty (sprawdź CurrentActorName/ActorInfo).");

                bridge?.TryRegister(ep);

                if (bridge != null)
                    Debug.Log($"[Overlay] Registered TMPFieldEndpoint actor='{ep.actorId}' key='{ep.key}'");
            }
        }
    }

    public void LoadLayoutAndValuesFromDTO(ActorDTO dto)
    {
        if (dto == null)
        {
            ClearOverlay();
            return;
        }

        if (dto.sheetLayoutRecords != null && dto.sheetLayoutRecords.Count > 0)
        {
            RebuildFromRecords(dto.sheetLayoutRecords, dto.sheetValues);
        }
        else
        {
            ClearOverlay();
        }
    }

    public void LoadLayoutAndValues(List<FieldRecord> layout, Dictionary<string, string> values)
    {
        if (layout != null && layout.Count > 0)
        {
            RebuildFromRecords(layout, values);
        }
        else
        {
            ClearOverlay();
        }
    }

    public void ClearOverlay()
    {
        if (!overlaysRoot) return;
        for (int i = overlaysRoot.childCount - 1; i >= 0; i--)
            Destroy(overlaysRoot.GetChild(i).gameObject);
        _fieldByKey.Clear();
    }

    // ====== Read-only builder (podgląd runtime) ======

    public void BuildReadOnlyFromDTO(ActorDTO dto)
    {
        if (!overlaysRoot) return;

        // wyczyść
        for (int i = 0; i < overlaysRoot.childCount; i++)
            Destroy(overlaysRoot.GetChild(i).gameObject);

        if (dto == null || dto.sheetLayoutRecords == null) return;

        var values = dto.sheetValues ?? new Dictionary<string, string>(StringComparer.Ordinal);
        BuildReadOnlyFromRecords(dto.sheetLayoutRecords, values);
    }

    public void BuildReadOnlyFromRecords(List<FieldRecord> records, Dictionary<string, string> values)
    {
        if (!overlaysRoot || records == null) return;

        for (int i = 0; i < records.Count; i++)
        {
            var r = records[i];
            string key = SheetKeys.Normalize(string.IsNullOrEmpty(r.id) ? "" : r.id);

            var go = new GameObject(string.IsNullOrEmpty(key) ? $"Field.{i}" : $"Field.{key}", typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(overlaysRoot, false);

            rt.anchorMin = r.anchorMin;
            rt.anchorMax = r.anchorMax;
            rt.pivot = r.pivot;
            rt.anchoredPosition = r.anchoredPosition;
            rt.sizeDelta = r.sizeDelta;

            // tekst: wartość z mapy (albo r.text fallback)
            var textGO = new GameObject("Text", typeof(RectTransform));
            var textRT = textGO.GetComponent<RectTransform>();
            textRT.SetParent(rt, false);
            textRT.anchorMin = Vector2.zero; textRT.anchorMax = Vector2.one;
            textRT.offsetMin = Vector2.zero; textRT.offsetMax = Vector2.zero;

            var t = textGO.AddComponent<TextMeshProUGUI>();
            string val = null;
            if (values != null && !string.IsNullOrEmpty(key)) values.TryGetValue(key, out val);
            t.text = !string.IsNullOrEmpty(val) ? val : (r.text ?? "");

            t.alignment = TextAlignmentOptions.MidlineLeft;
            t.enableAutoSizing = true;
            t.raycastTarget = false;

            // Outline — prosta wersja jak w edytorze
            if (t.fontSharedMaterial != null)
            {
                var mat = new Material(t.fontSharedMaterial);
                mat.EnableKeyword("OUTLINE_ON");
                mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.25f);
                mat.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
                t.fontMaterial = mat;
            }

            // SINK read-only (żeby runtime mógł się aktualizować z SSOT) — BEZ Configure()
            var sink = go.AddComponent<TMPTextSinkEndpoint>();
            string actorName = ResolveActorName();
            sink.actorId = actorName;
            sink.Target = t;
            sink.Keys = new List<string>();
            if (!string.IsNullOrWhiteSpace(key)) sink.Keys.Add(key);
            sink.Format = ""; // single-key

#if UNITY_2022_3_OR_NEWER
            var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(FindObjectsInactive.Include);
#else
            var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif
            bridge?.TryRegister(sink);
        }
    }

    // ====== Utils ======

    private static void ClearChildren(Transform t)
    {
        if (!t) return;
        for (int i = t.childCount - 1; i >= 0; i--)
            Destroy(t.GetChild(i).gameObject);
    }

    private string ResolveActorName()
    {
        // preferuj _actor z SetupFor (lista/Bar), ale jeśli edytor znany – też OK
#if UNITY_2022_3_OR_NEWER
        var editor = UnityEngine.Object.FindFirstObjectByType<SheetEditorPanelController>(FindObjectsInactive.Include);
#else
        var editor = UnityEngine.Object.FindObjectOfType<SheetEditorPanelController>();
#endif
        if (editor && !string.IsNullOrWhiteSpace(editor.CurrentActorName))
            return editor.CurrentActorName;
        return _actor != null ? _actor.actorName : null;
    }

    // W SheetOverlayController.cs (wewnątrz klasy)
    public List<FieldRecord> GetFieldRecords()
    {
        var records = new List<FieldRecord>();
        if (!overlaysRoot) return records;

        for (int i = 0; i < overlaysRoot.childCount; i++)
        {
            var rt = overlaysRoot.GetChild(i) as RectTransform;
            if (!rt) continue;

            var widget = rt.GetComponent<SheetFieldWidget>();
            if (!widget) continue;

            // Klucz/ID zapisujemy już po kanonizacji (widget.fieldId jest ustawiany przez NormalizeKey)
            string id = string.IsNullOrWhiteSpace(widget.fieldId) ? $"Field{i}" : widget.fieldId;

            // Domyślne wartości TMP
            int fontSize = 0;
            string wrapping = "Normal";
            string materialName = "";

            bool interactable = false;
            bool readOnly = true;
            string text = "";

            // Preferuj TMP_InputField (edycja) – wyciągamy parametry z jego textComponent
            var inp = widget.input ? widget.input : rt.GetComponentInChildren<TMP_InputField>(true);
            if (inp)
            {
                interactable = inp.interactable;
                readOnly = inp.readOnly;
                text = inp.text ?? "";

                var t = inp.textComponent;
                if (t)
                {
                    fontSize = Mathf.RoundToInt(t.fontSize);
                    try { wrapping = t.textWrappingMode.ToString(); } catch { /* stara wersja TMP */ }
                    if (t.fontMaterial) materialName = t.fontMaterial.name;
                }
            }
            else
            {
                // W trybie read-only szukamy samego TMP_Text
                var t = rt.GetComponentInChildren<TextMeshProUGUI>(true);
                if (t)
                {
                    text = t.text ?? "";
                    fontSize = Mathf.RoundToInt(t.fontSize);
                    try { wrapping = t.textWrappingMode.ToString(); } catch { }
                    if (t.fontMaterial) materialName = t.fontMaterial.name;
                }
            }

            var rec = new FieldRecord
            {
                id = id,
                type = "text",                     // na razie jeden typ
                text = text,
                anchoredPosition = rt.anchoredPosition,
                sizeDelta = rt.sizeDelta,
                anchorMin = rt.anchorMin,
                anchorMax = rt.anchorMax,
                pivot = rt.pivot,

                fontSize = fontSize,
                textWrappingMode = wrapping,
                materialName = materialName,

                interactable = interactable,
                readOnly = readOnly,

                // KLUCZOWE: aktualna strona, żeby layout był przypisany do page
                pageIndex = currentPageIndex
            };

            records.Add(rec);
        }

        return records;
    }
}
