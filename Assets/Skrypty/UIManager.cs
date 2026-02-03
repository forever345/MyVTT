using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

public class UIManager : MonoBehaviour
{
    [Header("Gdzie szukaæ paneli")]
    [Tooltip("Jeœli puste, zeskanuje ca³e uiRoot. Jeœli podasz rooty, przeskanuje ka¿dy z nich.")]
    public Transform uiRoot;                     // zwykle UIRoot
    public List<Transform> panelRoots = new();   // opcjonalnie: PanelsRoot, ModalCanvas, TopBarCanvas...

    [Header("Opcjonalne prefaby (do automatycznej instancji)")]
    public List<GameObject> panelPrefabs = new(); // mo¿esz zostawiæ puste, jeœli panele ju¿ s¹ w scenie

    private readonly Dictionary<string, UIPanel> panels = new();

    void Awake()
    {
        if (!uiRoot) uiRoot = transform; // domyœlnie na samym UIRoot
    }

    void Start()
    {
        panels.Clear();

        // 1) Zarejestruj wszystkie istniej¹ce UIPanel w zadanych rootach (lub ca³ym UIRoot)
        IEnumerable<UIPanel> found = Enumerable.Empty<UIPanel>();
        if (panelRoots != null && panelRoots.Count > 0)
        {
            foreach (var r in panelRoots.Where(r => r))
                found = found.Concat(r.GetComponentsInChildren<UIPanel>(true));
        }
        else
        {
            found = uiRoot.GetComponentsInChildren<UIPanel>(true);
        }

        foreach (var p in found)
            RegisterPanel(p);

        // 2) (Opcjonalnie) doci¹gnij prefaby, jeœli jeszcze nie istniej¹
        foreach (var prefab in panelPrefabs.Where(x => x))
        {
            string id = prefab.name;
            if (panels.ContainsKey(id)) continue; // ju¿ jest (z Hierarchy)

            // wybierz sensowny root instancji: pierwszy z listy lub uiRoot
            Transform parent = (panelRoots != null && panelRoots.Count > 0) ? panelRoots[0] : uiRoot;
            var inst = Instantiate(prefab, parent);
            inst.name = id;

            var p = inst.GetComponent<UIPanel>();
            if (!p) { Debug.LogError($"UIManager: '{id}' prefab nie ma UIPanel."); continue; }

            RegisterPanel(p);
        }
    }

    void RegisterPanel(UIPanel p)
    {
        if (!p) return;
        string id = p.gameObject.name;

        if (panels.TryGetValue(id, out var existing) && existing && existing != p)
        {
            Debug.LogWarning($"UIManager: zduplikowana nazwa panelu '{id}'. Pozostaje pierwszy.");
            return;
        }

        // Ustaw stan startowy zgodnie z konfiguracj¹ UIPanel.startHidden
        if (p.startHidden) p.Show(false);
        else p.Show(true);

        panels[id] = p;
    }

    bool TryGet(string id, out UIPanel p)
    {
        if (!panels.TryGetValue(id, out p) || !p)
        {
            Debug.LogWarning($"UIManager: panel '{id}' nie znaleziony. Czy istnieje pod UIRoot i ma UIPanel?");
            return false;
        }
        return true;
    }

    // ==== API podstawowe ====

    public void Open(string id)
    {
        if (TryGet(id, out var p))
        {
            p.Show(true);
            EventSystem.current?.SetSelectedGameObject(null);
        }
    }

    public void Close(string id)
    {
        if (TryGet(id, out var p)) p.Show(false);
    }

    public void Toggle(string id)
    {
        if (TryGet(id, out var p))
        {
            p.Show(!p.IsVisible);
            EventSystem.current?.SetSelectedGameObject(null);
        }
    }

    // ==== Modal helpers ====

    /// <summary>
    /// Otwiera modal i zamyka inne widoczne modale.
    /// </summary>
    public void OpenModalExclusive(string id)
    {
        if (!TryGet(id, out var target)) return;

        // zamknij inne widoczne modale
        foreach (var kv in panels)
        {
            var p = kv.Value;
            if (p && p.IsVisible && p.IsModal && kv.Key != id)
                p.Show(false);
        }

        target.Show(true);
        EventSystem.current?.SetSelectedGameObject(null);
    }

    /// <summary>
    /// Otwiera modal w nastêpnej klatce, zamykaj¹c inne modale – eliminuje "pierwszy klik nic nie robi".
    /// </summary>
    public void OpenModalExclusiveNextFrame(string id)
    {
        StartCoroutine(_OpenModalExclusiveNextFrame(id));
    }

    IEnumerator _OpenModalExclusiveNextFrame(string id)
    {
        yield return null;
        OpenModalExclusive(id);
        EventSystem.current?.SetSelectedGameObject(null);
    }

    /// <summary>
    /// Zamyka wszystkie widoczne modale.
    /// </summary>
    public void CloseAllModals()
    {
        foreach (var kv in panels)
        {
            var p = kv.Value;
            if (p && p.IsVisible && p.IsModal)
                p.Show(false);
        }
    }

    // ==== Next-frame helpers (zwyk³e panele) ====

    public void OpenNextFrame(string id)
    {
        StartCoroutine(_OpenNextFrame(id));
    }

    IEnumerator _OpenNextFrame(string id)
    {
        yield return null;
        Open(id);
        EventSystem.current?.SetSelectedGameObject(null);
    }

    public void ToggleNextFrame(string id)
    {
        StartCoroutine(_ToggleNextFrame(id));
    }

    IEnumerator _ToggleNextFrame(string id)
    {
        yield return null;
        Toggle(id);
        EventSystem.current?.SetSelectedGameObject(null);
    }
}
