using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DicePickerPanelController : MonoBehaviour
{
    // ===== UI =====
    [Header("Dice buttons (hook in Inspector or via binder)")]
    public Button btnD4, btnD6, btnD8, btnD10, btnD12, btnD20;

    [Header("Inputs")]
    public TMP_InputField inCount;   // ilość wybranej kości
    public TMP_InputField inMod;     // modyfikator (sumą)

    [Header("Toggles")]
    public Toggle toggleSecret;
    public Toggle toggleSumOnly;
    public Toggle toggleAdvantage;
    public Toggle toggleDisadvantage;

    [Header("Pool controls")]
    public Button btnAdd;
    public Button btnRemove;
    public Button btnClear;
    public TMP_Text poolText;

    [Header("Footer")]
    public Button btnRoll;
    public Button btnSpawn;
    public Button btnClose;

    [Header("External refs")]
    public UIManager uiManager;
    public string panelId = "DicePickerPanel";
    public RollLog rollLog;

    [Header("Spawner")]
    public DiceSpawner spawner;              // przeciągnij komponent DiceSpawner
    public bool useCustomSpawnPosition = true;
    public Vector3 customSpawnPosition = Vector3.zero; // ← wpisz np. (0,1,0)

    // ===== Dice Cup =====
    [Header("Dice Cup")]
    public Button btnSpawnCup;                    // przycisk "Spawn Cup" (Row3)
    public Button btnSpawnInCup;                  // przycisk "Spawn In Cup" (Row3)
    [Tooltip("Prefab roota kubełka (ma mieć Rigidbody isKinematic + CupColliderBuilder + DiceCupController).")]
    public GameObject cupPrefab;
    [Tooltip("Jeśli nie ustawisz cupPrefab, spróbuje wczytać z Resources/…")]
    public string cupResourcePath = "Prefabs/Props/DiceCup";
    [Tooltip("Opcjonalny punkt spawnu kubełka.")]
    public Transform cupSpawnPoint;
    [Tooltip("Gdy brak cupSpawnPoint, użyj pozycji niestandardowej.")]
    public bool useCustomCupSpawnPosition = false;
    [Tooltip("Fallback pozycja spawnu kubełka (gdy brak cupSpawnPoint).")]
    public Vector3 customCupSpawnPosition = new Vector3(0f, 0.1f, 0f);
    [Tooltip("Fallback rotacja spawnu kubełka (gdy brak cupSpawnPoint).")]
    public Vector3 customCupSpawnEuler = Vector3.zero;
    [Tooltip("Jeśli w scenie nie ma kubełka – utwórz automatycznie.")]
    public bool autoCreateCupIfMissing = true;

    // aktualna referencja (zostaw puste w Inspektorze)
    [System.NonSerialized] public DiceCupController cup;

    [Header("UI - selection highlight")]
    public Color selectedButtonColor = new Color(0.95f, 0.95f, 1f, 1f);

    // ===== Logic =====
    public enum DieType { D4 = 4, D6 = 6, D8 = 8, D10 = 10, D12 = 12, D20 = 20 }

    private readonly Dictionary<DieType, int> pool = new(); // aktualna pula: ile sztuk danego typu
    private DieType current = DieType.D20;

    // map: typ -> button
    private readonly Dictionary<DieType, Button> dieButtons = new();
    // oryginalne kolory przycisków (dla targetGraphic)
    private readonly Dictionary<Button, Color> originalColors = new();

    void Awake()
    {
        // Bezpieczne wartości
        if (inCount) inCount.text = string.IsNullOrEmpty(inCount.text) ? "1" : inCount.text;
        if (inMod) inMod.text = string.IsNullOrEmpty(inMod.text) ? "0" : inMod.text;

        // Mapowanie przycisków na typy i podpinki OnClick
        BindDieButton(btnD4, DieType.D4);
        BindDieButton(btnD6, DieType.D6);
        BindDieButton(btnD8, DieType.D8);
        BindDieButton(btnD10, DieType.D10);
        BindDieButton(btnD12, DieType.D12);
        BindDieButton(btnD20, DieType.D20);

        if (btnAdd) btnAdd.onClick.AddListener(UI_AddToPool);
        if (btnRemove) btnRemove.onClick.AddListener(UI_RemoveFromPool);
        if (btnClear) btnClear.onClick.AddListener(UI_ClearPool);

        if (btnRoll) btnRoll.onClick.AddListener(UI_Roll);
        if (btnSpawn) btnSpawn.onClick.AddListener(UI_Spawn);
        if (btnClose) btnClose.onClick.AddListener(UI_Close);

        if (btnSpawnCup) btnSpawnCup.onClick.AddListener(UI_SpawnCup);
        if (btnSpawnInCup) btnSpawnInCup.onClick.AddListener(UI_SpawnInCup);

        // Toggles: wzajemne wykluczanie + aktualizacja stanu UI
        if (toggleAdvantage) toggleAdvantage.onValueChanged.AddListener(OnAdvantageChanged);
        if (toggleDisadvantage) toggleDisadvantage.onValueChanged.AddListener(OnDisadvantageChanged);
        RefreshAdvDisUI();

        UpdatePoolText();
        // domyślne podświetlenie aktualnego
        UpdateDieSelectionUI();
    }

    void BindDieButton(Button b, DieType t)
    {
        if (!b) return;
        dieButtons[t] = b;
        var g = b.targetGraphic as Graphic;
        if (g) originalColors[b] = g.color;
        b.onClick.AddListener(() => UI_SelectDie((int)t));
    }

    // ===== UI callbacks =====
    public void UI_SelectDie(int sides)
    {
        if (!System.Enum.IsDefined(typeof(DieType), sides)) sides = (int)DieType.D20;
        current = (DieType)sides;
        UpdateDieSelectionUI();

        // Gdy ADV/DIS aktywne — kliknięcie kości automatycznie dodaje parę (×2)
        if (IsAdvOrDisOn())
        {
            AddToPool(current, 2);
            UpdatePoolText();
        }
    }

    public void UI_AddToPool()
    {
        // Gdy ADV/DIS aktywne — Add jest wyłączony (z UI), ale na wszelki wypadek wyjdź.
        if (IsAdvOrDisOn()) return;

        int cnt = ParseInt(inCount, 1);
        if (cnt <= 0) return;

        AddToPool(current, cnt);
        UpdatePoolText();
    }

    public void UI_RemoveFromPool()
    {
        int cnt = ParseInt(inCount, 1);
        if (cnt <= 0) return;

        // Usuwamy tyle ile wpisane (nie ×2); to bardziej przewidywalne przy korygowaniu puli
        AddToPool(current, -cnt);
        UpdatePoolText();
    }

    public void UI_ClearPool()
    {
        pool.Clear();
        UpdatePoolText();
    }

    public void UI_Roll()
    {
        int mod = ParseInt(inMod, 0);
        int total = 0;

        bool adv = toggleAdvantage && toggleAdvantage.isOn;
        bool dis = toggleDisadvantage && toggleDisadvantage.isOn;

        System.Text.StringBuilder sbFormula = new();
        bool firstTerm = true;

        foreach (var kv in pool.Where(kv => kv.Value > 0).OrderBy(k => (int)k.Key))
        {
            int sides = (int)kv.Key;
            int cnt = kv.Value;

            if (!firstTerm) sbFormula.Append(" + ");
            sbFormula.Append($"{cnt}d{sides}");
            if (adv) sbFormula.Append(" (adv)");
            if (dis) sbFormula.Append(" (dis)");
            firstTerm = false;

            if (adv || dis)
            {
                int pairs = cnt / 2;
                int leftovers = cnt - pairs * 2;

                for (int i = 0; i < pairs; i++)
                {
                    int r1 = 1 + Random.Range(0, sides);
                    int r2 = 1 + Random.Range(0, sides);
                    total += adv ? Mathf.Max(r1, r2) : Mathf.Min(r1, r2);
                }
                for (int i = 0; i < leftovers; i++)
                    total += 1 + Random.Range(0, sides);
            }
            else
            {
                for (int i = 0; i < cnt; i++)
                    total += 1 + Random.Range(0, sides);
            }
        }

        string formula = firstTerm ? "0" : sbFormula.ToString();
        total += mod;
        if (mod != 0) formula += (mod > 0 ? $" + {mod}" : $" - {Mathf.Abs(mod)}");

        string vis = (toggleSecret && toggleSecret.isOn) ? "secret" : null;
        string details = (toggleSumOnly && toggleSumOnly.isOn) ? "(sum only)" : null;

        if (rollLog) rollLog.Add(formula, total, vis, details);
    }

    public void UI_Spawn()
    {
        if (!spawner)
        {
            Debug.LogWarning("DicePicker: brak DiceSpawner na scenie.");
            return;
        }

        var list = BuildSpawnerPoolFromCurrent();
        if (!list.Any()) return;

        if (useCustomSpawnPosition)
            spawner.SpawnPoolAt(list, customSpawnPosition);
        else
            spawner.SpawnPool(list);
    }

    public void UI_Close()
    {
        if (uiManager) uiManager.Close(panelId);
        else gameObject.SetActive(false);
    }

    // ===== Helpers =====
    void AddToPool(DieType t, int delta)
    {
        pool.TryGetValue(t, out int cur);
        cur += delta;
        if (cur < 0) cur = 0;
        pool[t] = cur;
    }

    void UpdatePoolText()
    {
        if (!poolText) return;
        if (pool.Count == 0 || pool.All(kv => kv.Value <= 0))
        {
            poolText.text = "(empty)";
            return;
        }

        var parts = pool.Where(kv => kv.Value > 0)
                        .OrderBy(kv => (int)kv.Key)
                        .Select(kv => $"{kv.Value}×d{(int)kv.Key}");
        poolText.text = string.Join(", ", parts);
    }

    int ParseInt(TMP_InputField field, int fallback)
    {
        if (!field || string.IsNullOrWhiteSpace(field.text)) return fallback;
        if (int.TryParse(field.text, out int v)) return v;
        return fallback;
    }

    // mapowanie na spawner
    static DiceSpawner.DiceId MapDieTypeToSpawnerId(DieType t)
    {
        switch (t)
        {
            case DieType.D4: return DiceSpawner.DiceId.D4;
            case DieType.D6: return DiceSpawner.DiceId.D6;
            case DieType.D8: return DiceSpawner.DiceId.D8;
            case DieType.D10: return DiceSpawner.DiceId.D10;
            case DieType.D12: return DiceSpawner.DiceId.D12;
            case DieType.D20: return DiceSpawner.DiceId.D20;
            default: return DiceSpawner.DiceId.D6;
        }
    }

    IEnumerable<DiceSpawner.DiceEntry> BuildSpawnerPoolFromCurrent()
    {
        foreach (var kv in pool)
        {
            if (kv.Value <= 0) continue;
            yield return new DiceSpawner.DiceEntry
            {
                id = MapDieTypeToSpawnerId(kv.Key),
                count = kv.Value
            };
        }
    }

    // === UI: podświetlanie wybranej kości ===
    void UpdateDieSelectionUI()
    {
        foreach (var kv in dieButtons)
        {
            var b = kv.Value;
            if (!b) continue;
            var g = b.targetGraphic as Graphic;
            if (!g) continue;

            if (kv.Key == current)
            {
                g.color = selectedButtonColor;
            }
            else
            {
                if (originalColors.TryGetValue(b, out var col))
                    g.color = col;
            }
        }
    }

    // === ADV/DIS: wzajemne wykluczanie i UI ===
    void OnAdvantageChanged(bool on)
    {
        if (on && toggleDisadvantage) toggleDisadvantage.isOn = false;
        RefreshAdvDisUI();
    }
    void OnDisadvantageChanged(bool on)
    {
        if (on && toggleAdvantage) toggleAdvantage.isOn = false;
        RefreshAdvDisUI();
    }
    void RefreshAdvDisUI()
    {
        bool advOrDis = IsAdvOrDisOn();
        if (btnAdd) btnAdd.interactable = !advOrDis;
        // opcjonalnie można wyszarzyć inCount, jeśli chcesz „twarde ×2”
        // if (inCount) inCount.interactable = !advOrDis;
    }
    bool IsAdvOrDisOn()
    {
        return (toggleAdvantage && toggleAdvantage.isOn) || (toggleDisadvantage && toggleDisadvantage.isOn);
    }

    // === Dice Cup ===
    // === Dice Cup helpers ===
    void EnsureCupPrefabLoaded()
    {
        if (cupPrefab) return;
        if (!string.IsNullOrWhiteSpace(cupResourcePath))
            cupPrefab = Resources.Load<GameObject>(cupResourcePath);
    }

    DiceCupController TryFindCupInScene()
    {
#if UNITY_2023_1_OR_NEWER
        var found = Object.FindObjectsByType<DiceCupController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        return (found != null && found.Length > 0) ? found[0] : null;
#else
    return Object.FindObjectOfType<DiceCupController>();
#endif
    }

    void TryForceBuildCup(GameObject go)
    {
        if (!go) return;

        // Preferuj API kontrolera – ma swoje wymiary
        if (go.TryGetComponent(out DiceCupController ctrl))
        {
            ctrl.EnsureColliders();   // <<< ZBUDUJE _CupColliders/_Walls i dno
            return;
        }

        // Fallback: jeśli jakimś cudem brak kontrolera
        if (go.TryGetComponent(out CupColliderBuilder builder))
        {
            if (!builder.enabled) builder.enabled = true;
            builder.Rebuild();
        }
    }

    DiceCupController GetOrCreateCup()
    {
        // 1) jeśli mamy żywą referencję
        if (cup) return cup;

        // 2) jeśli już stoi w scenie – użyj
        cup = TryFindCupInScene();
        if (cup) return cup;

        if (!autoCreateCupIfMissing) return null;

        // 3) załaduj prefab (jeśli nie przypięty)
        EnsureCupPrefabLoaded();
        if (!cupPrefab)
        {
            Debug.LogWarning("[DicePicker] Brak cupPrefab i nie znaleziono Resources: " + cupResourcePath);
            return null;
        }

        // 4) wybierz pozycję startową
        Vector3 pos;
        Quaternion rot;

        if (cupSpawnPoint)
        {
            pos = cupSpawnPoint.position;
            rot = cupSpawnPoint.rotation;
        }
        else if (useCustomCupSpawnPosition)
        {
            pos = customCupSpawnPosition;
            rot = Quaternion.Euler(customCupSpawnEuler);
        }
        else
        {
            var cam = Camera.main;
            if (cam)
            {
                pos = cam.transform.position + cam.transform.forward * 2.0f;
                pos.y = Mathf.Max(0.1f, pos.y);
                rot = Quaternion.LookRotation(-cam.transform.forward, Vector3.up);
            }
            else
            {
                pos = new Vector3(0f, 0.1f, 0f);
                rot = Quaternion.identity;
            }
        }

        // 5) instancja i wymuszenie koliderów
        var go = Instantiate(cupPrefab, pos, rot);
        TryForceBuildCup(go);                // <<< KLUCZ: zbuduj _CupColliders natychmiast
        cup = go.GetComponent<DiceCupController>();
        if (!cup) Debug.LogWarning("[DicePicker] DiceCup prefab nie ma DiceCupController.");
        return cup;
    }

    public void UI_SpawnCup()
    {
        // jeśli już stoi – ewentualnie przesuń na spawnPoint / custom
        var existing = TryFindCupInScene();
        if (existing)
        {
            cup = existing;

            if (cupSpawnPoint)
                cup.transform.SetPositionAndRotation(cupSpawnPoint.position, cupSpawnPoint.rotation);
            else if (useCustomCupSpawnPosition)
                cup.transform.SetPositionAndRotation(customCupSpawnPosition, Quaternion.Euler(customCupSpawnEuler));

            // upewnij się, że kolidery są (np. jeśli prefab był czysty)
            TryForceBuildCup(cup.gameObject);
            Debug.Log("[DicePicker] Cup already exists — reused & moved.");
            return;
        }

        // utwórz nowy
        var created = GetOrCreateCup();
        if (created)
            Debug.Log("[DicePicker] Spawned Dice Cup.");
    }

    public void UI_SpawnInCup()
    {
        if (!spawner)
        {
            Debug.LogWarning("[DicePicker] Brak DiceSpawner na scenie.");
            return;
        }

        // zbuduj listę i sprawdź czy coś jest
        var list = new List<DiceSpawner.DiceEntry>(BuildSpawnerPoolFromCurrent());
        if (list.Count == 0) return;

        var c = GetOrCreateCup();
        if (!c)
        {
            Debug.LogWarning("[DicePicker] Brak kubełka i nie udało się go utworzyć.");
            return;
        }

        // wrzuć do środka kubełka
        spawner.SpawnPoolInCup(list, c);
    }
}