using UnityEngine;
using UnityEngine.EventSystems;

public class BackdropCloser : MonoBehaviour, IPointerClickHandler
{
    public UIPanel panel;             // przypnij panel (ten sam, co ma siê zamykaæ)
    [Tooltip("Ile klatek ignorowaæ klik po otwarciu?")]
    public int ignoreFrames = 1;

    int _frames;

    void OnEnable() { _frames = ignoreFrames; }
    void LateUpdate() { if (_frames > 0) _frames--; }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (_frames > 0) return;      // ignoruj pierwszy click po otwarciu
        panel?.Show(false);
    }
}
