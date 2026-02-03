using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

[ExecuteAlways]
[RequireComponent(typeof(GridLayoutGroup), typeof(RectTransform))]
public class ResponsiveGrid : UIBehaviour
{
    public enum ResponseMode { Normal, Inverted }

    [Header("Layout")]
    [Min(1)] public int columns = 3;          // stała liczba kolumn
    public bool keepSquare = false;           // true => kafelki kwadratowe
    public float aspectWH = 72f / 56f;        // szer / wys (W/H)

    [Header("Cell size limits (ref units)")]
    public float minCellW = 80f;
    public float maxCellW = 150f;

    [Header("Response")]
    public ResponseMode mode = ResponseMode.Inverted; // ← odwrócone domyślnie
    public bool useCanvasScale = true;                // reaguj też na resize Game

    [Header("Smoothing")]
    [Range(0f, 1f)] public float growLerp = 0.15f;     // gdy target > current
    [Range(0f, 1f)] public float shrinkLerp = 0.75f;   // gdy target < current

    GridLayoutGroup g;
    RectTransform rt;
    float lastCellW = -1f;
    float lastEffectiveW = -1f;

    protected override void OnEnable()
    {
        base.OnEnable();
        g = GetComponent<GridLayoutGroup>();
        rt = (RectTransform)transform;

        if (g)
        {
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = columns;
        }
        Recalc(true);
    }

    void LateUpdate() => Recalc();
    protected override void OnRectTransformDimensionsChange() => Recalc();

    void Recalc(bool force = false)
    {
        if (!g || !rt) return;

        Canvas.ForceUpdateCanvases();

        // szer. efektywna (uwzględnia scaleFactor, by reagować na resize Game)
        float scale = 1f;
        var canvas = rt.GetComponentInParent<Canvas>();
        if (useCanvasScale && canvas) scale = canvas.scaleFactor;

        float innerRefW = rt.rect.width - g.padding.left - g.padding.right - g.spacing.x * (columns - 1);
        if (innerRefW <= 1f) return;

        float effectiveW = innerRefW * scale;
        if (!force && Mathf.Approximately(effectiveW, lastEffectiveW)) return;
        lastEffectiveW = effectiveW;

        // bazowy target (klasyczny): im więcej miejsca, tym większa komórka
        float baseTargetRefW = Mathf.Floor(effectiveW / columns) / Mathf.Max(0.0001f, scale);

        // INVERT: odwróć zależność — im więcej miejsca, tym mniejsza komórka
        float targetRefW = (mode == ResponseMode.Inverted)
            ? Mathf.Clamp(minCellW + maxCellW - baseTargetRefW, minCellW, maxCellW)
            : Mathf.Clamp(baseTargetRefW, minCellW, maxCellW);

        if (lastCellW < 0f) lastCellW = targetRefW;

        // asymetryczne wygładzanie
        float t = (targetRefW > lastCellW) ? growLerp : shrinkLerp;
        t = Mathf.Clamp01(t);

        float newW = Mathf.Round(Mathf.Lerp(lastCellW, targetRefW, t));
        float newH = keepSquare ? newW : Mathf.Round(newW / Mathf.Max(0.0001f, aspectWH));

        g.cellSize = new Vector2(newW, newH);
        lastCellW = newW;
    }
}