using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public class SeqItemReorder : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Refs")]
    public RectTransform sequenceContent;   // Content prawego panelu (VLG)
    public RectTransform dropZoneRect;      // Viewport prawego ScrollRect (zalecane). Fallback: content.
    public RectTransform dragLayer;         // warstwa nad UI (z SheetsPickerPanelController)
    public ScrollRect parentScroll;         // ScrollRect prawego panelu (opcjonalnie)

    [Header("Options")]
    public bool deleteOnDropOutside = true; // usuń element po dropie poza drop-zoną
    public float scaleOnDrag = 1.05f;       // wizualny efekt podczas drag
    public float autoscrollMargin = 24f;    // margines do auto-scrollu przy krawędziach
    [Tooltip("Minimalny ruch kursora (w px, w układzie content), aby przestawiać placeholder.")]
    public float switchThreshold = 10f;

    // runtime
    RectTransform _rt;
    CanvasGroup _cg;

    Transform _origParent;
    int _origSibling;
    Vector2 _origAnchoredPos;
    Vector3 _origScale;

    // Placeholder (jedno źródło prawdy)
    RectTransform _placeholder;
    int _lastPlaceholderIndex = -1;

    // offset chwytu i filtr drgań
    Vector2 _pointerOffsetLocalInLayer;
    float _prevLocalY = float.NaN;

    void Awake()
    {
        _rt = transform as RectTransform;
        _cg = GetComponent<CanvasGroup>();
        if (!_cg) _cg = gameObject.AddComponent<CanvasGroup>();

        if (!dropZoneRect) dropZoneRect = sequenceContent;
    }

    // ==================== DRAG LIFECYCLE ====================

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (_rt == null || dragLayer == null) return;

        // zapisz stan
        _origParent = _rt.parent;
        _origSibling = _rt.GetSiblingIndex();
        _origAnchoredPos = _rt.anchoredPosition;
        _origScale = _rt.localScale;
        _prevLocalY = float.NaN;
        _lastPlaceholderIndex = -1;

        // przepnij nad UI (zachowaj world pos)
        _rt.SetParent(dragLayer, worldPositionStays: true);

        // policz offset (chwyt)
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            dragLayer, eventData.position, eventData.pressEventCamera, out var pointerLocal);

        Vector2 itemLocal;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            dragLayer,
            RectTransformUtility.WorldToScreenPoint(eventData.pressEventCamera, _rt.position),
            eventData.pressEventCamera,
            out itemLocal
        );

        _pointerOffsetLocalInLayer = itemLocal - pointerLocal;

        // ustaw pod kursorem z tym samym „chwytem”
        var targetLocal = pointerLocal + _pointerOffsetLocalInLayer;
        _rt.position = dragLayer.TransformPoint(targetLocal);

        // wyłącz kolizje z raycastami podczas drag
        _cg.blocksRaycasts = false;

        // efekt wizualny
        if (scaleOnDrag > 0f && Mathf.Abs(scaleOnDrag - 1f) > 0.001f)
            _rt.localScale = _origScale * scaleOnDrag;

        // placeholder na miejscu oryginalnym
        CreateOrMovePlaceholderNearSelf();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!dragLayer) return;

        // podążanie pod kursorem
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            dragLayer, eventData.position, eventData.pressEventCamera, out var pointerLocal);
        var targetLocal = pointerLocal + _pointerOffsetLocalInLayer;
        _rt.position = dragLayer.TransformPoint(targetLocal);

        // live preview — przesuwaj placeholder z histerezą
        if (IsPointerOverDropZone(eventData))
            UpdatePlaceholderByPointerThrottled(eventData);

        // autoscroll
        if (parentScroll && parentScroll.viewport)
            AutoScroll(parentScroll, eventData.position);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!sequenceContent) return;

        bool overDrop = IsPointerOverDropZone(eventData);

        // usuwanie poza strefą
        if (!overDrop && deleteOnDropOutside)
        {
            CleanupPlaceholder();
            Destroy(gameObject);
            return;
        }

        // docelowy indeks (preferuj placeholder – jest stabilniejszy)
        int insertIndex;
        if (_placeholder)
        {
            insertIndex = _placeholder.GetSiblingIndex();
        }
        else
        {
            Vector2 localPos;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                sequenceContent, eventData.position, eventData.pressEventCamera, out localPos);
            insertIndex = ComputeInsertIndex(localPos);
        }

        // podepnij i wstaw
        _rt.SetParent(sequenceContent, worldPositionStays: false);
        _rt.SetSiblingIndex(Mathf.Clamp(insertIndex, 0, sequenceContent.childCount));

        // przywróć interakcję i skalę
        _cg.blocksRaycasts = true;
        _rt.localScale = _origScale;

        // sprzątanie
        CleanupPlaceholder();
        LayoutRebuilder.ForceRebuildLayoutImmediate(sequenceContent);
        Canvas.ForceUpdateCanvases();
    }

    // ==================== HELPERS ====================

    bool IsPointerOverDropZone(PointerEventData eventData)
    {
        var zone = dropZoneRect ? dropZoneRect : sequenceContent;
        if (!zone) return true; // zachowawczo: nie kasuj
        return RectTransformUtility.RectangleContainsScreenPoint(zone, eventData.position, eventData.pressEventCamera);
    }

    int ComputeInsertIndex(Vector2 localPosInContent)
    {
        int childCount = sequenceContent.childCount;
        if (childCount == 0) return 0;

        for (int i = 0; i < childCount; i++)
        {
            var child = sequenceContent.GetChild(i);
            if (_placeholder && child == _placeholder.transform) continue;

            var rt = child as RectTransform;
            if (!rt) continue;

            float centerY = rt.anchoredPosition.y - (rt.rect.size.y * (0.5f - rt.pivot.y));
            if (localPosInContent.y > centerY)
                return i; // wstaw PRZED tym elementem
        }
        return childCount; // na koniec
    }

    void AutoScroll(ScrollRect scroll, Vector2 screenPointer)
    {
        var viewport = scroll.viewport;
        if (!viewport) return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            viewport, screenPointer, null, out var localInViewport);

        float halfH = viewport.rect.height * 0.5f;
        float topEdge = halfH - autoscrollMargin;
        float botEdge = -halfH + autoscrollMargin;

        float v = scroll.verticalNormalizedPosition;

        if (localInViewport.y > topEdge)
            v += Time.unscaledDeltaTime * 0.8f;
        else if (localInViewport.y < botEdge)
            v -= Time.unscaledDeltaTime * 0.8f;

        scroll.verticalNormalizedPosition = Mathf.Clamp01(v);
    }

    // Throttle/histereza: zmieniaj placeholder dopiero po przekroczeniu progu ruchu
    void UpdatePlaceholderByPointerThrottled(PointerEventData eventData)
    {
        if (!sequenceContent || !_placeholder) return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            sequenceContent, eventData.position, eventData.pressEventCamera, out var localPos);

        if (float.IsNaN(_prevLocalY))
            _prevLocalY = localPos.y;

        // tylko gdy ruch jest „istotny”
        if (Mathf.Abs(localPos.y - _prevLocalY) < switchThreshold)
            return;

        _prevLocalY = localPos.y;

        int idx = ComputeInsertIndex(localPos);
        if (idx == _lastPlaceholderIndex) return;

        _placeholder.SetSiblingIndex(Mathf.Clamp(idx, 0, sequenceContent.childCount));
        _lastPlaceholderIndex = idx;

        LayoutRebuilder.ForceRebuildLayoutImmediate(sequenceContent);
        Canvas.ForceUpdateCanvases();
    }

    void CreateOrMovePlaceholderNearSelf()
    {
        var parent = _origParent as RectTransform;
        if (!parent) return;

        if (!_placeholder)
        {
            var go = new GameObject("Placeholder", typeof(RectTransform), typeof(LayoutElement), typeof(Image));
            _placeholder = go.GetComponent<RectTransform>();
            _placeholder.SetParent(parent, false);

            // wizual placeholdera
            var img = go.GetComponent<Image>();
            img.color = new Color(0f, 0.6f, 1f, 0.12f);
            img.raycastTarget = false;

            // dopasuj wysokość do przeciąganego elementu
            var le = go.GetComponent<LayoutElement>();
            float h = (_rt?.rect.height) ?? 48f;
            le.minHeight = h;
            le.preferredHeight = h;
            le.flexibleHeight = 0f;
        }

        int idx = Mathf.Clamp(_origSibling, 0, parent.childCount);
        _placeholder.SetSiblingIndex(idx);
        _lastPlaceholderIndex = idx;
    }

    void CleanupPlaceholder()
    {
        if (_placeholder)
        {
            Destroy(_placeholder.gameObject);
            _placeholder = null;
            _lastPlaceholderIndex = -1;
        }
    }
}
