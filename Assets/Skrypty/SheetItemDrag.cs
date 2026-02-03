using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class SheetItemDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Wiring")]
    public RectTransform dragLayer;           // wymagane: warstwa na „podgląd” przeciągania
    public RectTransform libraryContent;      // opcj.: Content lewego panelu (na przyszłość)
    public RectTransform sequenceContent;     // opcj.: Content prawego panelu (na przyszłość)
    public ScrollRect scrollRect;          // opcj.: do autoscrolla przy krawędziach

    [Header("Behaviour")]
    public bool returnOnDropOutside = true;  // tu i tak robimy snap-back, ale zostawiam pod przyszłość
    public float scaleOnDrag = 1.05f;         // delikatne powiększenie podczas drag

    [Header("Payload (auto)")]
    public Sprite payloadSprite;
    public string payloadTitle;
    public string payloadId;

    [Header("Refs (optional but recommended)")]
    public Image iconImage;         // ← podpinamy ikonę z kafelka
    public TMP_Text labelTMP;       // ← podpinamy etykietę
    public string assetNameOrPath;  // ← np. s.name lub ścieżka

    // --- runtime cache ---
    RectTransform _rt;
    Transform _origParent;
    int _origSibling;
    Vector2 _origAnchoredPos;
    Vector3 _origScale;
    CanvasGroup _cg;

    Vector2 _savedAnchorMin, _savedAnchorMax;
    Vector2 _savedPivot;
    Vector2 _pointerOffset;  // localInLayer - anchoredPos w momencie startu
    Vector2 _pointerOffsetLocalInLayer; // różnica: pozycja itemu w layer - pozycja kursora w layer


    void Awake()
    {
        _rt = transform as RectTransform;
        if (!_rt) _rt = gameObject.AddComponent<RectTransform>();
        _cg = GetComponent<CanvasGroup>();
        if (!_cg) _cg = gameObject.AddComponent<CanvasGroup>();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!dragLayer) return;

        _origParent = _rt.parent;
        _origSibling = _rt.GetSiblingIndex();
        _origAnchoredPos = _rt.anchoredPosition;
        _origScale = _rt.localScale;

        // NIE zmieniaj anchorów/pivota – to powodowało przesunięcia
        // Przepnij, zachowując pozycję w świecie:
        _rt.SetParent(dragLayer, worldPositionStays: true);

        // pozycja kursora w lokalnych współrzędnych dragLayer
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            dragLayer, eventData.position, eventData.pressEventCamera, out var pointerLocal);

        // pozycja naszego itemu w lokalnych współrzędnych dragLayer
        // (przelicz z jego world position)
        Vector2 itemLocal;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            dragLayer,
            RectTransformUtility.WorldToScreenPoint(eventData.pressEventCamera, _rt.position),
            eventData.pressEventCamera,
            out itemLocal
        );

        // offset: gdzie jest środek/pivot itemu względem kursora (w layer-space)
        _pointerOffsetLocalInLayer = itemLocal - pointerLocal;

        var targetLocal = pointerLocal + _pointerOffsetLocalInLayer;
        _rt.position = dragLayer.TransformPoint(targetLocal);

        // === Bezpieczne zbieranie payloadu ===
        payloadSprite = iconImage ? iconImage.sprite : null;
        payloadTitle = labelTMP ? labelTMP.text : gameObject.name;

        // jeśli nie podpiąłeś assetNameOrPath, użyj tytułu albo nazwy GO
        if (string.IsNullOrEmpty(assetNameOrPath))
            assetNameOrPath = payloadTitle;

        payloadId = assetNameOrPath;

        if (_cg) _cg.blocksRaycasts = false;
        if (scaleOnDrag > 0f && Mathf.Abs(scaleOnDrag - 1f) > 0.001f)
            _rt.localScale = _origScale * scaleOnDrag;
    }


    public void OnDrag(PointerEventData eventData)
    {
        if (!dragLayer) return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                dragLayer, eventData.position, eventData.pressEventCamera, out var pointerLocal))
        {
            var targetLocal = pointerLocal + _pointerOffsetLocalInLayer;
            // przelicz z powrotem na świat i ustaw pozycję
            _rt.position = dragLayer.TransformPoint(targetLocal);
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (_cg) _cg.blocksRaycasts = true;

        // Niezależnie od wyniku drop – wracamy do biblioteki
        _rt.SetParent(_origParent, worldPositionStays: false);
        _rt.SetSiblingIndex(_origSibling);
        _rt.anchoredPosition = _origAnchoredPos;
        _rt.localScale = _origScale;
    }

    void SnapBack()
    {
        // przywróć rodzica, porządek i transform
        if (_origParent) _rt.SetParent(_origParent, worldPositionStays: false);
        _rt.SetSiblingIndex(_origSibling);
        _rt.anchoredPosition = _origAnchoredPos;
        _rt.localScale = _origScale;

        // z powrotem blokuj raycasty (żeby działały kliki itp.)
        if (_cg) _cg.blocksRaycasts = true;
    }

    void UpdatePositionUnderPointer(PointerEventData ev)
    {
        if (!dragLayer) return;

        // kursora przeliczamy na lokalne współrzędne DRAG LAYER
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(dragLayer, ev.position, ev.pressEventCamera, out var localInLayer))
        {
            // odejmujemy offset miejsca złapania w obrębie kafelka,
            // dzięki temu kursor „trzyma” dokładnie to samo miejsce kafelka
            _rt.anchoredPosition = localInLayer - _pointerOffset;
        }
    }
}
