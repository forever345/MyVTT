using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class InitChipView : MonoBehaviour
{
    [Header("UI Refs")]
    public TMP_Text label;            // np. "Gork: 11"
    public Image portrait;            // miniaturka aktora (opcjonalnie)
    public UIHorizontalFill hpFill;   // ten sam komponent co w ActorCard (na HPBarFill)
    public TMP_Text hpLabel;          // "12/20" albo "—/—"

    [Header("Style")]
    public Color activeColor = new Color(1f, 0.95f, 0.6f, 1f);
    public Color normalColor = Color.white;
    public float activeScale = 1.06f;
    public float normalScale = 1.00f;

    [Header("Fallback (gdy nie ma ActorInfo)")]
    public bool showWhenNoActor = true;   // czy pokazywaæ HP bez ActorInfo
    public string fallbackName = "Actor";
    public int fallbackHp = 0;
    public int fallbackHpMax = 0;
    public string dash = "—";             // do wyœwietlenia „—/—”

    // ===== MODEL =====
    private ActorBarController.ActorInfo actor;   // Twój typ z ActorBar
    private int initiative;
    private bool HasActor => actor != null;

    /// <summary>
    /// Pe³ne bindowanie, gdy masz ActorInfo (docelowy tryb).
    /// </summary>
    public void Bind(ActorBarController.ActorInfo info, int initiativeValue)
    {
        actor = info;
        initiative = initiativeValue;

        RefreshLabel();
        RefreshHP();

        // Czy chip ma sink do portretu?
        bool hasPortraitSink = GetComponentInChildren<PortraitSinkEndpoint>(true) != null;

        // Fallback: tylko jeœli NIE ma sinka, ustawiamy sprite rêcznie
        if (!hasPortraitSink && portrait)
            portrait.sprite = HasActor ? actor.portrait : null;

        // Kontekst aktora dla sinków (provider na samym chipie)
        var ctx = GetComponent<SimpleActorContextProvider>() ?? gameObject.AddComponent<SimpleActorContextProvider>();
        if (!string.IsNullOrWhiteSpace(actor?.actorName))
            ctx.SetActorId(actor.actorName);

#if UNITY_2022_3_OR_NEWER
        var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(UnityEngine.FindObjectsInactive.Include);
#else
    var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif
        if (bridge != null && !string.IsNullOrWhiteSpace(actor?.actorName))
            bridge.RefreshSinks(actor.actorName);
    }


    public void BindLite(string name, int initiativeValue, int hp = 0, int hpMax = 0)
    {
        actor = null;
        fallbackName = name;
        fallbackHp = hp;
        fallbackHpMax = hpMax;
        initiative = initiativeValue;

        if (portrait) portrait.sprite = null;
        RefreshLabel();
        RefreshHP();

        // --- DODANE: ustaw actorId + odœwie¿ sinki tak¿e w trybie „lite” ---
        var ctx = GetComponentInParent<SimpleActorContextProvider>();
        if (ctx != null && !string.IsNullOrWhiteSpace(name))
            ctx.SetActorId(name);

#if UNITY_2022_3_OR_NEWER
        var bridge = UnityEngine.Object.FindFirstObjectByType<ActorValueBridge>(UnityEngine.FindObjectsInactive.Include);
#else
    var bridge = UnityEngine.Object.FindObjectOfType<ActorValueBridge>();
#endif
        if (bridge != null && !string.IsNullOrWhiteSpace(name))
            bridge.RefreshSinks(name);
    }


    // ====== UI Refresh ======

    public void RefreshLabel()
    {
        if (!label) return;
        string name = HasActor ? actor.actorName : fallbackName;
        label.text = $"{name}: {initiative}";
    }

    public void RefreshHP()
    {
        int hp, hpMax;

        if (HasActor)
        {
            hp = actor.hp;
            hpMax = actor.hpMax;
        }
        else
        {
            if (!showWhenNoActor)
            {
                if (hpLabel) hpLabel.text = "";
                if (hpFill) hpFill.percent = 0f; // lub hpFill.Set01(0f) jeœli tak¹ masz metodê
                return;
            }
            hp = fallbackHp;
            hpMax = fallbackHpMax;
        }

        float pct = (hpMax > 0) ? Mathf.Clamp01((float)hp / hpMax) : 0f;
        if (hpFill) hpFill.percent = pct;     // jeœli Twój UIHorizontalFill ma Set01(), u¿yj Set01(pct)
        if (hpLabel)
        {
            if (hpMax > 0) hpLabel.text = $"{hp}/{hpMax}";
            else hpLabel.text = $"{dash}/{dash}";
        }
    }

    /// <summary>
    /// Wo³ane przez InitiativeBarController do podœwietlenia aktywnego chipa.
    /// </summary>
    public void SetActiveVisual(bool active)
    {
        // Jeœli masz konkretny BG, zrób public Image bg; tu bierzemy pierwszy Image w dzieciach.
        var bg = GetComponentInChildren<Image>();
        if (bg) bg.color = active ? activeColor : normalColor;

        transform.localScale = Vector3.one * (active ? activeScale : normalScale);
    }

    // ====== (opcjonalnie) Eventy z ActorInfo ======
    // private void OnHpChanged(int newHp, int maxHp) { RefreshHP(); }
    // private void OnDestroy() { if (actor != null) actor.OnHpChanged -= OnHpChanged; }
}
