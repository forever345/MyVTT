using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public class A4PageSizer : MonoBehaviour
{
    [Header("Refs")]
    public RectTransform pageRoot;       // PageRoot (na nim LayoutElement)
    public LayoutElement pageLayout;     // jak puste -> pobierz z pageRoot
    public Image pageImage;              // sprite strony (opcjonalnie)

    [Header("Zoom")]
    [Range(0.25f, 5f)] public float zoom = 1f;
    public float minZoom = 0.25f;
    public float maxZoom = 5f;

    [Header("Base Size (px)")]
    public Vector2 fallbackA4px = new Vector2(1240, 1754); // ~A4 @150dpi
    public bool autoDetectFromSprite = true;                // jeśli jest sprite, użyj jego rect raz

    [Header("Safety")]
    public float maxPreferred = 12000f; // twardy cap na preferred (px)

    Vector2 _basePx = Vector2.zero;     // ZACACHE’OWANA baza (nie bierzemy z rect!)
    bool _haveBase;
    bool _dirty;

    void Reset()
    {
        pageRoot = transform as RectTransform;
        if (!pageLayout && pageRoot) pageLayout = pageRoot.GetComponent<LayoutElement>();
        pageImage = GetComponentInChildren<Image>(true);
        MarkDirty();
    }

    void Awake()
    {
        if (!pageRoot) pageRoot = transform as RectTransform;
        if (!pageLayout && pageRoot) pageLayout = pageRoot.GetComponent<LayoutElement>();
    }

    void OnEnable()
    {
        EnsureBase();
        ClampZoom();
        MarkDirty();
    }

    void OnDisable() { _dirty = false; }

#if UNITY_EDITOR
    void OnValidate()
    {
        if (!pageRoot) pageRoot = transform as RectTransform;
        if (!pageLayout && pageRoot) pageLayout = pageRoot.GetComponent<LayoutElement>();
        ClampZoom();
        // NIE wymuszamy tutaj żadnych rebuildów — tylko flagujemy.
        MarkDirty();
    }
#endif

    void LateUpdate()
    {
        if (_dirty) Apply();
    }

    public void SetZoom(float z)
    {
        zoom = Mathf.Clamp(z, minZoom, maxZoom);
        MarkDirty();
    }

    public void ResetZoom()
    {
        zoom = 1f;
        MarkDirty();
    }

    public void MarkDirty() => _dirty = true;

    void ClampZoom() => zoom = Mathf.Clamp(zoom, minZoom, maxZoom);

    void EnsureBase()
    {
        if (_haveBase) return;

        // Spróbuj sprite
        if (autoDetectFromSprite && pageImage && pageImage.sprite)
        {
            var r = pageImage.sprite.rect;
            if (r.width > 1 && r.height > 1)
            {
                _basePx = new Vector2(r.width, r.height);
                _haveBase = true;
                return;
            }
        }

        // Fallback: A4
        _basePx = (fallbackA4px.x > 1 && fallbackA4px.y > 1) ? fallbackA4px : new Vector2(1240, 1754);
        _haveBase = true;
    }

    void Apply()
    {
        _dirty = false;

        if (!pageRoot) return;
        if (!pageLayout) pageLayout = pageRoot.GetComponent<LayoutElement>();
        if (!pageLayout) return;

        EnsureBase();
        ClampZoom();

        float w = Mathf.Clamp(_basePx.x * zoom, 1f, maxPreferred);
        float h = Mathf.Clamp(_basePx.y * zoom, 1f, maxPreferred);

        // Ustaw tylko preferred — ContentSizeFitter + LayoutGroup zrobi resztę.
        pageLayout.preferredWidth = w;
        pageLayout.preferredHeight = h;
        // Zero skali!
        if (pageRoot.localScale != Vector3.one) pageRoot.localScale = Vector3.one;
    }
}
