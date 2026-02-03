using UnityEngine;

public class FieldDebugProbe : MonoBehaviour
{
    RectTransform _rt;
    public RectTransform boundary; // przypnij ten sam co w DraggableResizableUI

    void Awake() { _rt = transform as RectTransform; }
    void LateUpdate()
    {
        if (!_rt || !boundary) return;
        var b = boundary.rect;
        var aMin = _rt.anchorMin; var aMax = _rt.anchorMax;
        var pos = _rt.anchoredPosition; var size = _rt.sizeDelta;

        if (Time.frameCount % 30 == 0)
        {
            Debug.Log($"[Probe] b=({b.width:0},{b.height:0}) aMin={aMin} aMax={aMax} pos={pos} size={size}");
        }
    }
}
