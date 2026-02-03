using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class InitChipDragHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    InitiativeBarController _owner;
    RectTransform _rt;
    RectTransform _content;
    CanvasGroup _cg;

    public void Bind(InitiativeBarController owner)
    {
        _owner = owner;
        _rt = transform as RectTransform;
        _content = owner ? owner.content : null;

        // zagwarantuj CanvasGroup
        _cg = gameObject.GetComponent<CanvasGroup>();
        if (!_cg) _cg = gameObject.AddComponent<CanvasGroup>();
    }

    void EnsureCG()
    {
        if (_cg == null) _cg = gameObject.GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (_owner == null || _content == null) return;
        EnsureCG();
        _cg.blocksRaycasts = false;
        _cg.alpha = 0.9f;

        // podnieœ na wierzch, ale NIE zmieniaj anchoredPosition (layout bêdzie sterowa³)
        _rt.SetAsLastSibling();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (_owner == null || _content == null) return;

        // ZnajdŸ docelowy index porównuj¹c X kursora do œrodków wizualnych dzieci (w ekranowych wspó³rzêdnych)
        Camera cam = eventData.pressEventCamera;
        float cursorX = eventData.position.x;

        int bestIndex = 0;
        float bestDist = float.MaxValue;

        for (int i = 0; i < _content.childCount; i++)
        {
            var child = _content.GetChild(i) as RectTransform;

            // œrodek w ekranowych
            Vector3 worldMid = child.TransformPoint(new Vector3(child.rect.center.x, child.rect.center.y, 0f));
            Vector2 screenMid = RectTransformUtility.WorldToScreenPoint(cam, worldMid);

            float d = Mathf.Abs(screenMid.x - cursorX);
            if (d < bestDist)
            {
                bestDist = d;
                bestIndex = i;
            }
        }

        _rt.SetSiblingIndex(bestIndex);
        LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (_owner == null || _content == null) return;
        EnsureCG();
        _cg.blocksRaycasts = true;
        _cg.alpha = 1f;

        LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
        _owner.ApplySiblingOrderFromHierarchy();
    }
}
