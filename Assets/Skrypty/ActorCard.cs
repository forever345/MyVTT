using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;
using System.Collections;

public class ActorCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [Header("Refs")]
    public Image background;      // opcjonalnie
    public Image portrait;        // portret
    public TMP_Text nameLabel;    // imię

    [Header("HP UI")]
    public Image hpBarFill;             // Image paska (do KOLORU)
    public UIHorizontalFill hpFill;     // KOMPONENT szerokości (na HPBarFill)
    public TMP_Text hpLabel;            // "12/14 HP"

    [Header("Hover")]
    public float hoverScale = 1.08f;
    public float hoverLift = 6f;
    public float tweenTime = 0.08f;

    // runtime (animacje karty)
    RectTransform _rt;            // to jest RectTransform dziecka "ActorCard"
    Vector3 _baseScale;
    Vector2 _baseAnchored;

    // dane + owner
    ActorBarController.ActorInfo _data;
    ActorBarController _owner;

    void Awake()
    {
        _rt = transform as RectTransform;
        _baseScale = _rt.localScale;
        _baseAnchored = _rt.anchoredPosition;
    }

    // Woła ActorBarController po instancji
    // ActorCard.cs
    public void Bind(ActorBarController.ActorInfo data, ActorBarController owner)
    {
        _data = data;
        _owner = owner;

        if (nameLabel) nameLabel.text = data.actorName;
        ApplyHP(data.hp, data.hpMax, instant: true);

        // Czy w tej karcie jest sink do portretu?
        bool hasPortraitSink = GetComponentInChildren<PortraitSinkEndpoint>(true) != null;

        // Fallback: tylko jeśli NIE ma sinka, ustaw sprite ręcznie
        if (!hasPortraitSink && portrait)
            portrait.sprite = data.portrait;

        // KONTEKST: bierz z roota (nie dodawaj nowego!)
        var ctx = GetComponentInParent<SimpleActorContextProvider>(true);
        if (ctx != null && !string.IsNullOrWhiteSpace(_data.actorName))
            ctx.SetActorId(_data.actorName);

#if UNITY_2022_3_OR_NEWER
        var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(UnityEngine.FindObjectsInactive.Include);
#else
    var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif
        if (bridge != null && !string.IsNullOrWhiteSpace(_data.actorName))
            bridge.RefreshSinks(_data.actorName);
    }





    public void SetHP(int hp, int hpMax, bool animate = true)
    {
        if (_data != null) { _data.hp = hp; _data.hpMax = hpMax; }
        ApplyHP(hp, hpMax, instant: !animate);
    }

    void ApplyHP(int hp, int hpMax, bool instant)
    {
        float pct = (hpMax > 0) ? Mathf.Clamp01(hp / (float)hpMax) : 0f;

        if (hpLabel) hpLabel.text = $"{hp}/{hpMax} HP";

        if (hpFill)
        {
            if (instant) hpFill.Set01(pct);
            else StartCoroutine(TweenHP((hpFill ? hpFill.percent : 0f), pct, 0.12f));
        }

        if (hpBarFill)
        {
            hpBarFill.color = BarColor(pct); // kolor wg % (zielony→żółty→czerwony)
        }
    }

    IEnumerator TweenHP(float a, float b, float time)
    {
        float t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / time);
            if (hpFill) hpFill.Set01(Mathf.Lerp(a, b, u));
            yield return null;
        }
        if (hpFill) hpFill.Set01(b);
    }

    Color BarColor(float pct)
    {
        // zielony → żółty → czerwony
        if (pct > 0.5f)
        {
            float t = (pct - 0.5f) / 0.5f; // 0..1
            return Color.Lerp(new Color(1f, 1f, 0f), new Color(0f, 1f, 0f), t);
        }
        else
        {
            float t = pct / 0.5f; // 0..1
            return Color.Lerp(new Color(1f, 0f, 0f), new Color(1f, 1f, 0f), t);
        }
    }

    // Hover anim
    public void OnPointerEnter(PointerEventData eventData)
    {
        StopAllCoroutines();
        StartCoroutine(TweenCard(_baseScale * hoverScale, _baseAnchored + Vector2.up * hoverLift));
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        StopAllCoroutines();
        StartCoroutine(TweenCard(_baseScale, _baseAnchored));
    }

    IEnumerator TweenCard(Vector3 sTarget, Vector2 pTarget)
    {
        Vector3 s0 = _rt.localScale;
        Vector2 p0 = _rt.anchoredPosition;
        float t = 0f;
        while (t < tweenTime)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / tweenTime);
            _rt.localScale = Vector3.Lerp(s0, sTarget, u);
            _rt.anchoredPosition = Vector2.Lerp(p0, pTarget, u);
            yield return null;
        }
        _rt.localScale = sTarget;
        _rt.anchoredPosition = pTarget;
    }

    // Klik – otwórz panel
    public void OnPointerClick(PointerEventData eventData)
    {
        if (_owner != null && _data != null)
            _owner.OpenActorSheet(_data);
    }
}