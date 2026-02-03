using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SimpleInitiativeBar : MonoBehaviour
{
    [Header("UI")]
    public Button btnPrev, btnNext;
    public RectTransform content;         // Scroll/Viewport/Content
    public ScrollRect scroll;
    public GameObject chipPrefab;

    [Header("Demo data")]
    public string[] names = { "Alia", "Borin", "Clerk", "Drake" };

    int index = 0;

    void Start()
    {
        // Spawn chipów (demo)
        foreach (Transform t in content) Destroy(t.gameObject);
        foreach (var n in names)
        {
            var go = Instantiate(chipPrefab, content);
            go.name = $"Chip.{n}";
            var txt = go.GetComponentInChildren<TMP_Text>();
            if (txt) txt.text = n;
        }
        Highlight(index);

        if (btnPrev) btnPrev.onClick.AddListener(() => Step(-1));
        if (btnNext) btnNext.onClick.AddListener(() => Step(+1));
    }

    void Step(int dir)
    {
        if (content.childCount == 0) return;
        index = (index + dir + content.childCount) % content.childCount;
        Highlight(index);
        // autoscroll do aktywnego
        var child = content.GetChild(index) as RectTransform;
        Canvas.ForceUpdateCanvases();
        scroll.content = content;
        scroll.viewport = scroll.viewport; // nic – ale wymusza update
        // prosty centering:
        float target = Mathf.Clamp01((float)index / Mathf.Max(1, content.childCount - 1));
        scroll.horizontalNormalizedPosition = target;
    }

    void Highlight(int i)
    {
        for (int k = 0; k < content.childCount; k++)
        {
            var img = content.GetChild(k).GetComponent<Image>();
            if (img) img.color = (k == i) ? new Color(1f, 0.95f, 0.6f, 1f) : Color.white;
        }
    }
}