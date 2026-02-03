using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class RollLog : MonoBehaviour, IScrollHandler, IBeginDragHandler, IEndDragHandler
{
    [Header("UI")]
    public TMP_Text logText;
    public ScrollRect scroll;
    public int maxLines = 200;

    [Header("Behavior")]
    public bool clearOnRoll = false;   // ustaw true jeśli chcesz czyścić przed nowym rzutem
    public bool stickToBottom = true;  // trzymaj dół po nowych wpisach
    public bool hardStick = false;     // JEŚLI masz ciągle „dryf”, włącz to – pilnuje dołu w LateUpdate
    public float bottomThreshold = 0.02f;

    readonly List<string> lines = new();
    bool userDragging = false;

    public void Clear()
    {
        lines.Clear();
        if (logText) logText.text = "";
        SnapToBottomImmediate(); // ustaw dół od razu (gdyby od razu coś doszło)
    }

    public void Add(string formula, int total, string visibility = null, string details = null)
    {
        string vis = string.IsNullOrEmpty(visibility) ? "" : $" [{visibility}]";
        string det = string.IsNullOrEmpty(details) ? "" : $"  {details}";
        string line = $"{System.DateTime.Now:HH:mm:ss}  {formula} = {total}{vis}{det}";

        lines.Add(line);
        if (lines.Count > maxLines) lines.RemoveAt(0);

        if (logText) logText.text = string.Join("\n", lines);

        if (scroll && scroll.content)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)logText.transform);
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            scroll.StopMovement();
            scroll.velocity = Vector2.zero;
            scroll.verticalNormalizedPosition = 0f;
        }
    }

    IEnumerator SnapToBottomAfterLayout()
    {
        // Poczekaj na aktualizację TMP + ContentSizeFitter (czasem 2 klatki!)
        yield return null;
        yield return null;
        Canvas.ForceUpdateCanvases();
        SnapToBottomImmediate();
    }

    void SnapToBottomImmediate()
    {
        if (!scroll) return;
        scroll.StopMovement();
        scroll.velocity = Vector2.zero;
        scroll.verticalNormalizedPosition = 0f; // 0 = dół, 1 = góra
    }

    bool IsNearBottom()
    {
        if (!scroll) return true;
        return scroll.verticalNormalizedPosition <= bottomThreshold;
    }

    // — pozwól użytkownikowi oderwać się od dołu —
    public void OnScroll(PointerEventData e)
    {
        if (e.scrollDelta.y > 0.01f) stickToBottom = false;          // scroll w górę → odklej
        if (e.scrollDelta.y < -0.01f && IsNearBottom()) stickToBottom = true; // znów dół → przyklej
    }
    public void OnBeginDrag(PointerEventData e) { userDragging = true; stickToBottom &= IsNearBottom(); }
    public void OnEndDrag(PointerEventData e) { userDragging = false; if (IsNearBottom()) stickToBottom = true; }

    void LateUpdate()
    {
        if (hardStick && stickToBottom && !userDragging && scroll)
            scroll.verticalNormalizedPosition = 0f;
    }
}