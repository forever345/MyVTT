// OverlayClickDeselect.cs  (PRZYPIÊTY DO OverlaysRoot)
using UnityEngine;
using UnityEngine.EventSystems;

public class OverlayClickDeselect : MonoBehaviour, IPointerDownHandler
{
    public SheetOverlayController overlay;

    public void OnPointerDown(PointerEventData e)
    {
        if (overlay == null) return;

        // klik w puste t³o -> zdejmij selekcjê ze WSZYSTKICH pól
        for (int i = 0; i < overlay.overlaysRoot.childCount; i++)
        {
            var w = overlay.overlaysRoot.GetChild(i).GetComponent<SheetFieldWidget>();
            if (w) w.SetSelected(false);
        }
    }
}
