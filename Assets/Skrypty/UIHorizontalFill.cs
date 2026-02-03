using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

[ExecuteAlways]
public class UIHorizontalFill : MonoBehaviour
{
    [Range(0f, 1f)] public float percent = 1f; // 0..1
    public bool useParentWidth = true;

    RectTransform _rt, _parent;
    bool _dirty;
    bool _inRecalc;

    void Cache()
    {
        if (!_rt) _rt = transform as RectTransform;
        if (!_parent && _rt) _parent = _rt.parent as RectTransform;
    }

    void Awake()
    {
        Cache();
        EnsureAnchors();
        MarkDirty();
    }

    void OnEnable()
    {
        Cache();
        EnsureAnchors();
        MarkDirty();
    }

    void OnDisable()
    {
        _inRecalc = false;
        _dirty = false;
    }

    void OnValidate()
    {
        Cache();
        EnsureAnchors();
        // NIE zmieniamy wymiarów w OnValidate – tylko znacznik:
        MarkDirty();

#if UNITY_EDITOR
        if (!EditorApplication.isPlaying)
            EditorApplication.delayCall += SafeRecalcInEditor;
#endif
    }

#if UNITY_EDITOR
    void SafeRecalcInEditor()
    {
        if (this == null) return;
        Recalc();
    }
#endif

    void OnRectTransformDimensionsChange()
    {
        // Ktoœ zmieni³ rozmiar – przelicz w nastêpnej klatce
        MarkDirty();
    }

    void LateUpdate()
    {
        if (_dirty) Recalc();
    }

    public void Set01(float p)
    {
        p = Mathf.Clamp01(p);
        if (Mathf.Approximately(p, percent)) return;
        percent = p;
        MarkDirty();
    }

    void MarkDirty() => _dirty = true;

    void Recalc()
    {
        if (_inRecalc) return;
        Cache();
        if (!_rt) return;

        var parent = _parent ? _parent : _rt.parent as RectTransform;
        if (!parent) return;

        float w = parent.rect.width;
        if (w <= 0f)
        {
            // layout jeszcze siê nie policzy³ – spróbujemy póŸniej
            _dirty = true;
            return;
        }

        _inRecalc = true;

        float target = w * Mathf.Clamp01(percent);
        _rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, target);

        var pos = _rt.anchoredPosition;
        pos.x = 0f;               // trzymaj pasek przy lewej
        _rt.anchoredPosition = pos;

        _inRecalc = false;
        _dirty = false;
    }

    void EnsureAnchors()
    {
        if (!_rt) return;
        // Fill „przyklejony” do lewej krawêdzi rodzica, rozci¹gniêty w pionie
        _rt.anchorMin = new Vector2(0f, 0f);
        _rt.anchorMax = new Vector2(0f, 1f);
        _rt.pivot = new Vector2(0f, 0.5f);
    }
}