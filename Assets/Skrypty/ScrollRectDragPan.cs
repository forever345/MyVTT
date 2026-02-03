// ScrollRectDragPan.cs
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class ScrollRectDragPan : MonoBehaviour, IBeginDragHandler, IDragHandler
{
    public ScrollRect scroll;
    public RectTransform viewport;
    public bool requireAlt = false; // jeœli chcesz: tylko z ALT

    Vector2 _startPos;
    Vector2 _startNorm;
    bool _dragging;

    void Reset()
    {
        scroll = GetComponentInChildren<ScrollRect>();
        if (scroll) viewport = scroll.viewport;
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (!scroll || (requireAlt && !Input.GetKey(KeyCode.LeftAlt) && !Input.GetKey(KeyCode.RightAlt))) return;
        if (viewport && !RectTransformUtility.RectangleContainsScreenPoint(viewport, e.position)) return;

        _dragging = true;
        _startPos = e.position;
        _startNorm = new Vector2(scroll.horizontalNormalizedPosition, scroll.verticalNormalizedPosition);
    }

    public void OnDrag(PointerEventData e)
    {
        if (!_dragging || !scroll) return;

        var vp = viewport ? viewport.rect.size : (scroll.transform as RectTransform).rect.size;
        if (vp.x <= 1f || vp.y <= 1f) return;

        Vector2 delta = e.position - _startPos;

        // przesuwamy „kamerê” przeciwnie do ruchu myszki
        float nx = _startNorm.x - delta.x / Mathf.Max(1f, scroll.content.rect.width - vp.x);
        float ny = _startNorm.y + delta.y / Mathf.Max(1f, scroll.content.rect.height - vp.y);

        scroll.horizontalNormalizedPosition = Mathf.Clamp01(nx);
        scroll.verticalNormalizedPosition = Mathf.Clamp01(ny);
    }
}
