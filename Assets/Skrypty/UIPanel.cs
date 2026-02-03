using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(CanvasGroup))]
public class UIPanel : MonoBehaviour
{
    [Header("Behavior")]
    [Tooltip("Jeœli true, panel startowo jest schowany. (Ustawiane w Awake – nie nadpisuje Show(true) przy pierwszym otwarciu).")]
    public bool startHidden = true;

    [Tooltip("Zaznacz dla modalnych okien. UIManager mo¿e zamykaæ inne modale przy otwarciu nowego.")]
    public bool IsModal = false;

    [Header("Events (optional)")]
    public UnityEvent OnShown;
    public UnityEvent OnHidden;

    CanvasGroup _cg;
    bool _visible;
    bool _initialized;

    void Awake()
    {
        _cg = GetComponent<CanvasGroup>();
        if (!_cg) _cg = gameObject.AddComponent<CanvasGroup>();

        // Ustaw stan pocz¹tkowy TYLKO tutaj.
        ApplyVisibility(startHidden ? false : true);
        _initialized = true;
    }

    // UWAGA: celowo puste Start() – nie nadpisujemy stanu przy pierwszym aktywowaniu GO.
    void Start() { }

    void ApplyVisibility(bool on)
    {
        _visible = on;

        if (on)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            _cg.alpha = 1f;
            _cg.interactable = true;
            _cg.blocksRaycasts = true;
        }
        else
        {
            _cg.alpha = 0f;
            _cg.interactable = false;
            _cg.blocksRaycasts = false;
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }
    }

    public void Show(bool on)
    {
        // (opcjonalny log diagnostyczny)
        // Debug.Log($"[UIPanel] {name}.Show({on})");

        if (!_initialized)
        {
            // safety: jeœli ktoœ wywo³a Show przed Awake – dobij CanvasGroup i ustaw stan
            _cg = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
            _initialized = true;
        }

        ApplyVisibility(on);

        if (on) OnShown?.Invoke();
        else OnHidden?.Invoke();

        // reset focus, ¿eby nic nie „zjada³o” klików
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
    }

    public void Toggle() => Show(!_visible);

    public bool IsVisible => _visible;
}
