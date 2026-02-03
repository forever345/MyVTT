using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Collections;

public class PortraitHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Outline outline;               // przypnij Outline z tego samego GO
    public Color normalOutline = new Color(1, 1, 1, 0.6f);
    public Color hoverOutline = new Color(1, 1, 1, 1f);
    public float hoverScale = 1.03f;
    public float tweenTime = 0.08f;

    RectTransform rt;
    Vector3 baseScale;

    void Awake()
    {
        rt = transform as RectTransform;
        baseScale = rt.localScale;
        if (outline) outline.effectColor = normalOutline;
    }

    public void OnPointerEnter(PointerEventData e)
    {
        StopAllCoroutines();
        if (outline) outline.effectColor = hoverOutline;
        StartCoroutine(TweenScale(baseScale * hoverScale));
    }

    public void OnPointerExit(PointerEventData e)
    {
        StopAllCoroutines();
        if (outline) outline.effectColor = normalOutline;
        StartCoroutine(TweenScale(baseScale));
    }

    IEnumerator TweenScale(Vector3 target)
    {
        Vector3 s0 = rt.localScale;
        float t = 0f;
        while (t < tweenTime)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / tweenTime);
            rt.localScale = Vector3.Lerp(s0, target, u);
            yield return null;
        }
        rt.localScale = target;
    }
}
