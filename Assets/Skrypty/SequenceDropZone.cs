using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class SequenceDropZone : MonoBehaviour, IDropHandler, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Refs")]
    public RectTransform content;              // OrderPane/Scroll/Viewport/Content
    public VerticalLayoutGroup vlg;            // VLG na Content
    public ScrollRect parentScroll;            // Scroll na OrderPane/Scroll
    public GameObject sequenceItemPrefab;      // SequenceItemPrefab (z SeqItemView)
    public RectTransform dragLayer;

    [Header("Scene wiring")]
    [Tooltip("DragLayer z Twojego Sheet Picker Panelu (RectTransform z Canvas+CanvasGroup). Podłącz na obiekcie w SCENIE.")]
    public RectTransform dragLayerRef;         // <<< SCENE reference, NIE w prefabie

    [Header("Options")]
    public bool scrollToNew = true;            // po dropie przewiń do nowego elementu
    public bool insertByPointerY = true;       // true: wstaw wg Y kursora

    void Awake()
    {
        if (!content) content = transform as RectTransform;
        if (!vlg) vlg = GetComponent<VerticalLayoutGroup>();
        if (!parentScroll) parentScroll = GetComponentInParent<ScrollRect>();

        // Spróbuj odnaleźć warstwę drag, jeśli nie przypięta w Inspektorze
#if UNITY_2022_3_OR_NEWER
        if (!dragLayerRef)
        {
            var picker = UnityEngine.Object.FindFirstObjectByType<SheetsPickerPanelController>(FindObjectsInactive.Include);
            if (!picker) picker = GetComponentInParent<SheetsPickerPanelController>();
            if (picker && picker.dragLayer) dragLayerRef = picker.dragLayer;
        }
#else
    if (!dragLayerRef)
    {
        var picker = GetComponentInParent<SheetsPickerPanelController>();
        if (!picker)
        {
            var pickers = Resources.FindObjectsOfTypeAll<SheetsPickerPanelController>();
            if (pickers != null && pickers.Length > 0) picker = pickers[0];
        }
        if (picker && picker.dragLayer) dragLayerRef = picker.dragLayer;
    }
#endif

        if (!sequenceItemPrefab)
            Debug.LogWarning("[SequenceDropZone] Brak przypiętego sequenceItemPrefab.");
        if (!dragLayerRef)
            Debug.LogWarning("[SequenceDropZone] Brak dragLayerRef (podłącz w Inspectorze na panelu).");
    }

    public void OnPointerEnter(PointerEventData eventData) { /* opcjonalnie highlight tła */ }
    public void OnPointerExit(PointerEventData eventData) { /* opcjonalnie zdejmij highlight */ }

    public void OnDrop(PointerEventData eventData)
    {
        if (!sequenceItemPrefab || !content) return;

        var goDrag = eventData.pointerDrag;
        if (!goDrag) return;

        var drag = goDrag.GetComponent<SheetItemDrag>();
        if (!drag) return;

        // 1) policz miejsce wstawienia względem content
        Vector2 localPos;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            content, eventData.position, eventData.pressEventCamera, out localPos);
        int insertIndex = ComputeInsertIndex(localPos);

        // 2) utwórz element sekwencji i osadź go we właściwym miejscu
        var item = Instantiate(sequenceItemPrefab, content);
        item.transform.SetSiblingIndex(insertIndex);

        // 3) upewnij się, że ma CanvasGroup (do blokowania raycastów podczas drag)
        var cg = item.GetComponent<CanvasGroup>();
        if (!cg) cg = item.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = true;

        // 4) wypełnij widok danymi z payloadu draga
        var view = item.GetComponent<SeqItemView>();
        if (view != null)
        {
            view.Setup(
                sprite: drag.payloadSprite,
                title: drag.payloadTitle,
                id: drag.payloadId
            );
        }
        else
        {
            Debug.LogWarning("[SequenceDropZone] Brak SeqItemView na elemencie sekwencji.");
        }

        // 5) podłącz re-order drag (runtime wiring wymagany do późniejszego przeciągania/usuwania)
        var re = item.GetComponent<SeqItemReorder>() ?? item.AddComponent<SeqItemReorder>();
        re.sequenceContent = content;         // prawy content – źródło prawdy
        re.dropZoneRect = parentScroll ? parentScroll.viewport : content; // ⬅⮕ *tu ważne*
        re.parentScroll = parentScroll;    // opcjonalny autoscroll
        re.dragLayer = dragLayerRef;    // warstwa unoszenia (TAK: używamy dragLayerRef)

        // 6) odśwież layout i ewentualnie przewiń do nowego
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        if (scrollToNew && parentScroll)
        {
            Canvas.ForceUpdateCanvases();
            ScrollToChild(item.transform as RectTransform);
        }
    }


    int ComputeInsertIndex(Vector2 localPosInContent)
    {
        int childCount = content.childCount;
        if (childCount == 0) return 0;

        // zbierz środki Y dzieci (lokalnie)
        var centers = new List<float>(childCount);
        for (int i = 0; i < childCount; i++)
        {
            var rt = content.GetChild(i) as RectTransform;
            if (!rt) { centers.Add(float.NegativeInfinity); continue; }
            var pos = rt.anchoredPosition;
            var size = rt.rect.size;
            float centerY = pos.y - (size.y * (0.5f - rt.pivot.y));
            centers.Add(centerY);
        }

        for (int i = 0; i < childCount; i++)
            if (localPosInContent.y > centers[i]) return i;

        return childCount;
    }

    void ScrollToChild(RectTransform child)
    {
        if (!child || !parentScroll || !parentScroll.viewport) return;

        var viewport = parentScroll.viewport;
        var contentRT = content;

        float contentHeight = Mathf.Max(1f, contentRT.rect.height);
        float viewportHeight = viewport.rect.height;

        float childTop = -child.anchoredPosition.y;
        float targetTop = Mathf.Clamp(childTop - viewportHeight * 0.33f, 0f, Mathf.Max(0f, contentHeight - viewportHeight));
        float t = (contentHeight <= viewportHeight) ? 1f : 1f - (targetTop / (contentHeight - viewportHeight));
        parentScroll.verticalNormalizedPosition = Mathf.Clamp01(t);
    }
}
