using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

public class ToolBarBinder : MonoBehaviour
{
    [Header("Tools (TRYBY) – podepnij w Inspectorze co ma się stać")]
    public Button btnPlace;
    public Button btnErase;
    public Button btnMoveToken;
    public Button btnGrabDice;

    [Tooltip("Co wywołać po kliknięciu PLACE")]
    public UnityEvent onPlace;
    [Tooltip("Co wywołać po kliknięciu ERASE")]
    public UnityEvent onErase;
    [Tooltip("Co wywołać po kliknięciu MOVE TOKEN")]
    public UnityEvent onMoveToken;
    [Tooltip("Co wywołać po kliknięciu GRAB DICE")]
    public UnityEvent onGrabDice;

    [Header("Actions (AKCJE) – okna/akcje natychmiastowe")]
    public Button btnDicePicker;
    public Button btnResetDice;
    public Button btnSettings;

    [Header("Referencje do akcji (opcjonalnie, wygoda)")]
    public UIManager uiManager;     // przeciągnij UIRoot z UIManager
    public DragThrowDice dice;      // przeciągnij obiekt z DragThrowDice

    void Awake()
    {
        // Tools → odpalamy UnityEvents ustawione w Inspectorze
        if (btnPlace) btnPlace.onClick.AddListener(() => onPlace?.Invoke());
        if (btnErase) btnErase.onClick.AddListener(() => onErase?.Invoke());
        if (btnMoveToken) btnMoveToken.onClick.AddListener(() => onMoveToken?.Invoke());
        if (btnGrabDice) btnGrabDice.onClick.AddListener(() => onGrabDice?.Invoke());

        // Actions → bezpośrednio
        if (btnDicePicker) btnDicePicker.onClick.AddListener(() => { if (uiManager) uiManager.Toggle("DicePickerPanel"); });
        if (btnResetDice) btnResetDice.onClick.AddListener(() => { if (dice) dice.ResetDice(); });
        if (btnSettings) btnSettings.onClick.AddListener(() => { if (uiManager) uiManager.Toggle("SettingsPanel"); });
    }
}