using UnityEngine;
using UnityEngine.EventSystems;

/// Forwarduje przeci¹ganie z dziecka (np. Input) do DraggableResizableUI na rodzicu.
/// WA¯NE: forwarduje TYLKO PPM albo ALT+LPM. Zwyk³y LPM zostawia dla edycji tekstu.
public class ForwardDragToParent : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    DraggableResizableUI _parent;
    bool _forwarding; // czy aktualnie forwardujemy (PPM lub ALT+LPM)

    void Cache()
    {
        if (_parent) return;
        _parent = GetComponentInParent<DraggableResizableUI>();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        Cache();
        if (_parent == null) return;

        bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
        bool isPPM = eventData.button == PointerEventData.InputButton.Right;
        bool isAltLPM = alt && eventData.button == PointerEventData.InputButton.Left;

        _forwarding = (isPPM || isAltLPM);
        if (!_forwarding) return; // zwyk³y LPM -> nie przechwytujemy, pozwalamy edytowaæ pole

        _parent.BeginMoveDrag(eventData.position);
        eventData.Use(); // przechwyt tylko gdy forwardujemy
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!_forwarding || _parent == null) return;
        _parent.ContinueMoveDrag(eventData.position);
        eventData.Use();
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!_forwarding || _parent == null) return;
        _parent.EndMoveDrag();
        _forwarding = false;
        eventData.Use();
    }
}
