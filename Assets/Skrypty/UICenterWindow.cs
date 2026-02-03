using UnityEngine;
using UnityEngine.UI;
using System.Collections;

[ExecuteAlways]
public class UICenterWindow : MonoBehaviour
{
    [Tooltip("RectTransform okna. Jeœli puste – spróbujemy znaleŸæ dziecko 'Window'.")]
    public RectTransform window;

    [Tooltip("Awaryjny rozmiar, jeœli nie uda siê odczytaæ z layoutu.")]
    public Vector2 fallbackSize = new Vector2(600, 830);

    void OnEnable()
    {
        StartCoroutine(CenterNextFrame());
    }

    IEnumerator CenterNextFrame()
    {
        if (!window)
        {
            var t = transform.Find("Window");
            if (t) window = t as RectTransform;
        }
        if (!window) yield break;

        // poczekaj do koñca klatki, aby layout/canvas scaler policzy³ wymiary
        yield return null;

        // zapisz aktualny rozmiar zanim zmienimy anchory
        var size = window.rect.size;
        if (size.x <= 0.5f || size.y <= 0.5f) size = fallbackSize;

        // UWAGA: jeœli rodzic ma LayoutGroup, mo¿e nadpisywaæ pozycjê/rozmiar
        var parentHasLayout = false;
        var p = window.parent as RectTransform;
        if (p)
        {
            parentHasLayout = p.GetComponent<LayoutGroup>() != null;
        }
        // (nie blokujemy — tylko informacja. Je¿eli u Ciebie parent ma LayoutGroup, rozwa¿ przeniesienie okna pod
        // kontener bez layoutu.)

        // ustawienia kotwic/pivotu na œrodek (BEZ grzebania w offsetMin/offsetMax)
        window.anchorMin = new Vector2(0.5f, 0.5f);
        window.anchorMax = new Vector2(0.5f, 0.5f);
        window.pivot = new Vector2(0.5f, 0.5f);

        // przywróæ rozmiar (sizeDelta steruje rozmiarem przy anchorach w centrum)
        window.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
        window.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);

        // wyœrodkuj
        window.anchoredPosition = Vector2.zero;

        // sanity: skala = 1
        window.localScale = Vector3.one;
    }
}
