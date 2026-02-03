using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class DraggableResizableUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Bounds")]
    public RectTransform boundary;      // USTAW: OverlaysRoot (stretch do PageImage)

    [Header("Handles")]
    public float handleSize = 10f;
    public float minSizePx = 8f;        // minimalny rozmiar w pikselach

    RectTransform _rt;
    RectTransform _parent;
    RectTransform[] _handles = new RectTransform[8]; // N, NE, E, SE, S, SW, W, NW

    // drag state (ANCHOR MODE!)
    int _dragHandle = -1; // -1 = move, 0..7 = resize
    Vector2 _startMouseLocal;
    Vector2 _aMin0, _aMax0;            // startowe anchory (ułamki)
    float _pw0, _ph0;                  // rozmiar rodzica w px w momencie startu
    bool _moveDragActive;

    void Awake()
    {
        _rt = transform as RectTransform;
        _parent = _rt.parent as RectTransform;
        BuildHandles();
        ShowHandles(false);
    }

    void BuildHandles()
    {
        for (int i = 0; i < 8; i++)
        {
            var go = new GameObject("Handle." + i, typeof(RectTransform), typeof(Image));
            var h = go.GetComponent<RectTransform>();
            var img = go.GetComponent<Image>();
            img.color = new Color(0.25f, 0.6f, 1f, 0.9f);
            h.SetParent(_rt, false);
            h.sizeDelta = new Vector2(handleSize, handleSize);
            _handles[i] = h;

            var et = go.AddComponent<EventTrigger>();

            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            int idx = i;
            down.callback.AddListener(_ => BeginHandleDrag(idx));
            et.triggers.Add(down);

            var drag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            drag.callback.AddListener(ev => OnHandleDrag(idx, (PointerEventData)ev));
            et.triggers.Add(drag);

            var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            up.callback.AddListener(_ => EndHandleDrag());
            et.triggers.Add(up);
        }
        LayoutHandles();
    }

    void LayoutHandles()
    {
        Place(_handles[0], new Vector2(0.5f, 1f)); // N
        Place(_handles[1], new Vector2(1f, 1f));   // NE
        Place(_handles[2], new Vector2(1f, 0.5f)); // E
        Place(_handles[3], new Vector2(1f, 0f));   // SE
        Place(_handles[4], new Vector2(0.5f, 0f)); // S
        Place(_handles[5], new Vector2(0f, 0f));   // SW
        Place(_handles[6], new Vector2(0f, 0.5f)); // W
        Place(_handles[7], new Vector2(0f, 1f));   // NW
    }

    void Place(RectTransform h, Vector2 anchor)
    {
        h.anchorMin = anchor;
        h.anchorMax = anchor;
        h.pivot = new Vector2(0.5f, 0.5f);
        h.anchoredPosition = Vector2.zero;
    }

    public void ShowHandles(bool on)
    {
        foreach (var h in _handles) if (h) h.gameObject.SetActive(on);
    }

    // ====== MOVE (PPM lub ALT+LPM) – PRACUJEMY NA ANCHORACH ======
    public void OnBeginDrag(PointerEventData e)
    {
        _dragHandle = -1;

        bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
        bool canMove = (e.button == PointerEventData.InputButton.Right) || (alt && e.button == PointerEventData.InputButton.Left);
        if (!canMove) return;

        CaptureStart(e.position);
        e.Use();
    }

    public void OnDrag(PointerEventData e)
    {
        if (_dragHandle >= 0) return; // resize leci inną ścieżką
        bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
        bool canMove = (e.button == PointerEventData.InputButton.Right) || (alt && e.button == PointerEventData.InputButton.Left);
        if (!canMove) return;

        if (!ToLocal(e.position, out var cur)) return;
        var deltaPx = cur - _startMouseLocal;

        // delta w ułamkach (0..1)
        var d = new Vector2(
            (_pw0 > 0f) ? deltaPx.x / _pw0 : 0f,
            (_ph0 > 0f) ? deltaPx.y / _ph0 : 0f
        );

        Vector2 newMin = _aMin0 + d;
        Vector2 newMax = _aMax0 + d;

        ApplyAnchorsClamped(ref newMin, ref newMax);
        SetAnchors(newMin, newMax);
        e.Use();
    }

    public void OnEndDrag(PointerEventData e) { }

    // ====== RESIZE (uchwyty) – PRACUJEMY NA ANCHORACH ======
    void BeginHandleDrag(int idx)
    {
        _dragHandle = idx;
        CaptureStart(Input.mousePosition);
    }

    void OnHandleDrag(int idx, PointerEventData e)
    {
        if (_dragHandle != idx) return;
        if (!ToLocal(e.position, out var cur)) return;

        var deltaPx = cur - _startMouseLocal;
        var d = new Vector2(
            (_pw0 > 0f) ? deltaPx.x / _pw0 : 0f,
            (_ph0 > 0f) ? deltaPx.y / _ph0 : 0f
        );

        // start
        Vector2 min = _aMin0;
        Vector2 max = _aMax0;

        bool N = (idx == 0 || idx == 1 || idx == 7);
        bool S = (idx == 3 || idx == 4 || idx == 5);
        bool E = (idx == 1 || idx == 2 || idx == 3);
        bool W = (idx == 5 || idx == 6 || idx == 7);

        // Przenosimy odpowiednie krawędzie o d.x/d.y
        if (E) max.x += d.x;
        if (W) min.x += d.x;

        if (N) max.y += d.y;
        if (S) min.y += d.y;

        ApplyAnchorsClamped(ref min, ref max);
        SetAnchors(min, max);
        e.Use();
    }

    void EndHandleDrag() { _dragHandle = -1; }

    // ====== Helpers ======
    void CaptureStart(Vector2 screenPos)
    {
        if (_rt == null) _rt = transform as RectTransform;
        _parent = _rt.parent as RectTransform;

        ToLocal(screenPos, out _startMouseLocal);

        // Bierzemy aktualne anchory jako bazę
        _aMin0 = _rt.anchorMin;
        _aMax0 = _rt.anchorMax;

        // Rozmiar rodzica, w którym liczymy ułamki
        var p = (_parent != null) ? _parent : boundary;
        if (!p) p = boundary;
        if (!p) p = _rt.parent as RectTransform;

        _pw0 = p ? p.rect.width : 0f;
        _ph0 = p ? p.rect.height : 0f;
    }

    void ApplyAnchorsClamped(ref Vector2 aMin, ref Vector2 aMax)
    {
        // Minimalny rozmiar w ułamkach
        float minW = (_pw0 > 0f) ? (minSizePx / _pw0) : 0.001f;
        float minH = (_ph0 > 0f) ? (minSizePx / _ph0) : 0.001f;

        // Clamp w 0..1
        aMin.x = Mathf.Clamp01(aMin.x);
        aMax.x = Mathf.Clamp01(aMax.x);
        aMin.y = Mathf.Clamp01(aMin.y);
        aMax.y = Mathf.Clamp01(aMax.y);

        // Upewnij się, że min<max i zachowaj minimalny rozmiar
        if (aMax.x - aMin.x < minW) aMax.x = Mathf.Min(1f, aMin.x + minW);
        if (aMax.y - aMin.y < minH) aMax.y = Mathf.Min(1f, aMin.y + minH);

        // gdyby min przypadkiem „wyszedł” ponad max po clampie – dociśnij
        if (aMin.x > aMax.x - minW) aMin.x = Mathf.Max(0f, aMax.x - minW);
        if (aMin.y > aMax.y - minH) aMin.y = Mathf.Max(0f, aMax.y - minH);
    }

    void SetAnchors(Vector2 aMin, Vector2 aMax)
    {
        // Praca wyłącznie na anchorach – offsety i pozycje zerujemy
        _rt.anchorMin = aMin;
        _rt.anchorMax = aMax;
        _rt.pivot = new Vector2(0f, 1f);   // nieistotne dla anchor-size, ale trzymamy konwencję
        _rt.offsetMin = Vector2.zero;
        _rt.offsetMax = Vector2.zero;
        _rt.anchoredPosition = Vector2.zero;
        // Uwaga: sizeDelta ignorowane w trybie anchorowym
    }

    bool ToLocal(Vector2 screen, out Vector2 local)
    {
        var cam = GetComponentInParent<Canvas>()?.worldCamera;
        var parent = _rt.parent as RectTransform;
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, cam, out local);
    }

    // ====== PUBLIC dla ForwardDragToParent ======
    public void BeginMoveDrag(Vector2 screenPos)
    {
        _moveDragActive = true;
        _dragHandle = -1;
        CaptureStart(screenPos);
    }

    public void ContinueMoveDrag(Vector2 screenPos)
    {
        if (!_moveDragActive) return;
        if (!ToLocal(screenPos, out var cur)) return;
        var deltaPx = cur - _startMouseLocal;

        var d = new Vector2(
            (_pw0 > 0f) ? deltaPx.x / _pw0 : 0f,
            (_ph0 > 0f) ? deltaPx.y / _ph0 : 0f
        );

        Vector2 newMin = _aMin0 + d;
        Vector2 newMax = _aMax0 + d;

        ApplyAnchorsClamped(ref newMin, ref newMax);
        SetAnchors(newMin, newMax);
    }

    public void EndMoveDrag()
    {
        _moveDragActive = false;
    }
}
