using UnityEngine;
using UnityEngine.UI;

/// Zoom "rozmiarowy": modyfikuje TYLKO LayoutElement.preferredWidth/Height strony.
/// Nie zmienia żadnych localScale (ani Content, ani PageRoot).
public class SheetZoomController : MonoBehaviour
{
    [Header("Refs")]
    public ScrollRect scroll;          // ScrollRect (ma Viewport i Content)
    public RectTransform pageRoot;     // PageRoot (dziecko Content)
    public LayoutElement pageLayout;   // LayoutElement na PageRoot (wymagany do zoomu)

    [Header("Zoom")]
    [Range(0.05f, 10f)] public float minZoom = 0.5f;
    [Range(0.05f, 10f)] public float maxZoom = 3f;
    public float zoomStep = 0.1f;
    public bool fitOnEnable = false;      // już masz
    public bool fitLocksMin = true;       // NOWE: czy fit ustawia minZoom=fit?
    public float initialFitBias = 1f;     // NOWE: np. 0.9f => lekko mniejsze niż fit


    [Header("Input")]
    public bool ctrlLeft = true;
    public bool ctrlRight = true;

    float _zoom = 1f;
    Vector2 _basePx = new(1240, 1754);         // domyślna baza A4 (px)

    void Awake()
    {
        if (!scroll) scroll = GetComponentInChildren<ScrollRect>(true);
        if (pageRoot && !pageLayout) pageLayout = pageRoot.GetComponent<LayoutElement>();
        CacheBaseSize();
        ApplyZoom(1f, immediate: true);
    }

    void OnEnable()
    {
        if (fitOnEnable) StartCoroutine(_FitNextFrame());
    }

    void CacheBaseSize()
    {

        // 1) jeśli LayoutElement ma sensowne preferred – użyj
        if (pageLayout && pageLayout.preferredWidth > 1f && pageLayout.preferredHeight > 1f)
        {
            _basePx = new Vector2(pageLayout.preferredWidth, pageLayout.preferredHeight);
            return;
        }

        // 2) spróbuj z aktualnego rect (np. po A4Sizer)
        if (pageRoot)
        {
            var r = pageRoot.rect;
            if (r.width > 1f && r.height > 1f)
            {
                _basePx = new Vector2(r.width, r.height);
                return;
            }
        }
    }

    void Update()
    {
        if (!scroll || !pageRoot || !pageLayout) return;

        var vp = scroll.viewport ? scroll.viewport : (scroll.transform as RectTransform);
        if (!RectTransformUtility.RectangleContainsScreenPoint(vp, Input.mousePosition))
            return;

        bool ctrl = (ctrlLeft && Input.GetKey(KeyCode.LeftControl)) || (ctrlRight && Input.GetKey(KeyCode.RightControl));
        if (!ctrl) return;

        float wheel = Input.mouseScrollDelta.y;
        if (Mathf.Abs(wheel) < 0.01f) return;

        float target = Mathf.Clamp(_zoom + Mathf.Sign(wheel) * zoomStep, minZoom, maxZoom);
        if (!Mathf.Approximately(target, _zoom))
            ApplyZoom(target, immediate: false);
    }

    // === Public API ===

    public void ZoomIn() => ApplyZoom(_zoom + zoomStep, false);
    public void ZoomOut() => ApplyZoom(_zoom - zoomStep, false);

    public void ResetZoom()
    {
        CacheBaseSize();
        ApplyZoom(1f, true);
        if (scroll)
        {
            scroll.verticalNormalizedPosition = 1f;
            scroll.horizontalNormalizedPosition = 0f;
        }
    }

    System.Collections.IEnumerator _FitNextFrame()
    {
        yield return null;
        FitToViewport(fitLocksMin);     // zamiast zawsze true
        if (initialFitBias > 0f && !Mathf.Approximately(initialFitBias, 1f))
            ApplyZoom(_zoom * initialFitBias, true);
    }

    public void FitToViewport(bool setAsMin)
    {
        if (!scroll || !pageLayout) return;

        var vpRect = scroll.viewport ? scroll.viewport.rect : (scroll.transform as RectTransform).rect;
        CacheBaseSize();

        if (_basePx.x <= 1f || _basePx.y <= 1f || vpRect.width <= 1f || vpRect.height <= 1f)
        {
            ApplyZoom(1f, true);
            return;
        }

        float zx = vpRect.width / _basePx.x;
        float zy = vpRect.height / _basePx.y;
        float fit = Mathf.Min(zx, zy);
        fit = Mathf.Clamp(fit, minZoom, maxZoom);

        if (setAsMin) minZoom = Mathf.Min(minZoom, fit);

        ApplyZoom(fit, true);

        scroll.horizontalNormalizedPosition = 0.5f;
        scroll.verticalNormalizedPosition = 0.5f;
    }


    // === Core ===

    void ApplyZoom(float z, bool immediate)
    {
        _zoom = Mathf.Clamp(z, minZoom, maxZoom);

        // ŻADNYCH localScale – tylko preferredWidth/Height
        if (pageLayout)
        {
            pageLayout.preferredWidth = _basePx.x * _zoom;
            pageLayout.preferredHeight = _basePx.y * _zoom;
        }

        if (scroll && scroll.content)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            Canvas.ForceUpdateCanvases();
        }
    }
}
