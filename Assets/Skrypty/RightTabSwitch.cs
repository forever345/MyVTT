using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

public class RightTabSwitch : MonoBehaviour
{
    public Toggle tLibrary;
    public Toggle tCompendium;

    [Header("Callbacks (opcjonalne)")]
    public UnityEvent onLibrarySelected;
    public UnityEvent onCompendiumSelected;

    public enum Mode { Library, Compendium }
    public Mode Current { get; private set; } = Mode.Library;

    void Awake()
    {
        if (tLibrary) tLibrary.onValueChanged.AddListener(b => { if (b) Set(Mode.Library); });
        if (tCompendium) tCompendium.onValueChanged.AddListener(b => { if (b) Set(Mode.Compendium); });
        // start
        if (tLibrary) tLibrary.isOn = true;
        Set(Mode.Library);
    }

    void Set(Mode m)
    {
        if (Current == m) return;
        Current = m;
        if (m == Mode.Library) onLibrarySelected?.Invoke();
        else onCompendiumSelected?.Invoke();
    }
}