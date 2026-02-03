using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class PortraitPickerPanelController : MonoBehaviour
{
    [Header("Debug")]
    public bool debugUi = false;
    private const bool LOG = false;

    [Header("UI")]
    public RectTransform content;               // Scroll/Viewport/Content (z GridLayoutGroup)
    public GameObject itemButtonPrefab;         // Root=Button(+Image tło), child "Icon"=Image, child "Label"=TMP_Text (opcjonalnie)
    public Button btnClose;                     // opcjonalnie (Backdrop zamyka przez UIManager)

    [Header("Source")]
    [Tooltip("Gdy włączone, picker użyje listy poniżej zamiast Resources.")]
    public bool useManualSprites = false;
    public List<Sprite> manualSprites = new List<Sprite>();

    [Tooltip("Folder wzgl. Assets/Resources (bez rozszerzeń). Np. 'Portraits'.")]
    public string resourcesFolder = "Portraits";

    [Header("Item layout")]
    public Vector2 itemMinSize = new Vector2(96, 96);

    // pole:
    IPortraitPickerCaller _caller;

    // public:
    public void SetCaller(IPortraitPickerCaller caller)
    {
        _caller = caller;
        if (debugUi) Debug.Log($"[PortraitPicker] SetCaller -> {_caller}");
    }
    public void SetCaller(AddActorPanelController caller) => SetCaller((IPortraitPickerCaller)caller);

    void EnsureCaller()
    {
        if (_caller != null) return;

#if UNITY_2022_3_OR_NEWER
        var edit = UnityEngine.Object.FindFirstObjectByType<EditActorPanelController>(UnityEngine.FindObjectsInactive.Include);
#else
    var edit = UnityEngine.Object.FindObjectOfType<EditActorPanelController>();
#endif
        if (edit && edit.isActiveAndEnabled)
        {
            _caller = edit; // EditActorPanelController implementuje IPortraitPickerCaller
            if (debugUi) Debug.Log("[PortraitPicker] EnsureCaller() → podpięto EditActorPanel jako caller.");
        }
    }

    void OnEnable()
    {
        if (debugUi) Debug.Log("[PortraitPicker] OnEnable()");
        EnsureCaller();
        RebuildList();
    }

    [ContextMenu("Rebuild List Now")]
    public void RebuildList()
    {
        if (!content || !itemButtonPrefab)
        {
            Debug.LogWarning($"[PortraitPicker] Brak content ({content}) lub itemButtonPrefab ({itemButtonPrefab}).");
            return;
        }

        // wyczyść Content
        for (int i = content.childCount - 1; i >= 0; i--)
            Destroy(content.GetChild(i).gameObject);

        // --- ZAŁADUJ ŹRÓDŁO ---
        var sprites = LoadSprites();
        if (debugUi) Debug.Log($"[PortraitPicker] RebuildList: loaded sprites = {sprites.Count} (useManual={useManualSprites}, folder='{resourcesFolder}')");

        if (sprites.Count == 0)
        {
            Debug.LogWarning(useManualSprites
                ? "[PortraitPicker] Brak sprite’ów — dodaj do 'manualSprites'."
                : $"[PortraitPicker] Brak sprite’ów — wrzuć pliki do Assets/Resources/{resourcesFolder}");
            return;
        }

        // --- ZBUDUJ KAFELKI ---
        foreach (var s in sprites)
        {
            var go = Instantiate(itemButtonPrefab, content);
            go.name = $"Portrait.{s?.name ?? "NULL"}";

            var btn = go.GetComponent<Button>();
            var rootImg = go.GetComponent<Image>() ?? go.AddComponent<Image>();
            rootImg.raycastTarget = true;
            if (btn && btn.targetGraphic == null) btn.targetGraphic = rootImg;

            var iconTf = go.transform.Find("Icon");
            var img = iconTf ? iconTf.GetComponent<Image>() : null;
            if (img)
            {
                img.sprite = s;
                img.enabled = true;
                img.color = Color.white;
                img.preserveAspect = true;
                img.raycastTarget = false; // żeby klik trafiał w Button (root)
            }
            else
            {
                Debug.LogWarning($"[PortraitPicker] '{go.name}' nie ma childa 'Icon' z Image – podgląd nie będzie widoczny.");
            }

            var labelTf = go.transform.Find("Label");
            var label = labelTf ? labelTf.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
            if (label) label.text = s.name;

            if (btn)
            {
                var spriteToSet = s; // capture TYLKO tutaj
                btn.onClick.AddListener(() =>
                {
                    EnsureCaller(); // dociągnij EditActorPanel jako caller, jeśli brak

                    if (debugUi) Debug.Log($"[PortraitPicker] CLICK -> sprite='{spriteToSet?.name}', caller={_caller}");
                    if (_caller != null)
                    {
                        _caller.SetPortrait(spriteToSet);

                        // (opcjonalnie) zamknij picker po wyborze
#if UNITY_2022_3_OR_NEWER
                        var panel = UnityEngine.Object.FindFirstObjectByType<UIPanel>(UnityEngine.FindObjectsInactive.Include);
#else
                    var panel = UnityEngine.Object.FindObjectOfType<UIPanel>();
#endif
                        if (panel && panel.gameObject == this.gameObject)
                            panel.Show(false);
                    }
                    else
                    {
                        Debug.LogWarning("[PortraitPicker] _caller == null (EnsureCaller nie znalazł EditActorPanel?).");
                    }
                });
            }
            else
            {
                Debug.LogWarning($"[PortraitPicker] '{go.name}' nie ma komponentu Button – klik nie zadziała.");
            }
        }

        if (debugUi) Debug.Log("[PortraitPicker] RebuildList: DONE");
    }


    // --- Helpers ---
    List<Sprite> LoadSprites()
    {
        var outList = new List<Sprite>();

        // Debug/Manual
        if (useManualSprites && manualSprites != null && manualSprites.Count > 0)
        {
            outList.AddRange(manualSprites);
            return outList;
        }

        // Resources – Single
        var singles = Resources.LoadAll<Sprite>(resourcesFolder);
        if (singles != null && singles.Length > 0)
            outList.AddRange(singles);

        // Resources – Multiple (per plik)
        // Dla plików Multiple trzeba ładować po nazwie pliku bez rozszerzenia: "Folder/NazwaPliku"
        var textures = Resources.LoadAll<Texture2D>(resourcesFolder);
        foreach (var tex in textures)
        {
            var subs = Resources.LoadAll<Sprite>(resourcesFolder + "/" + tex.name);
            if (subs != null && subs.Length > 0)
                outList.AddRange(subs);
        }

        return outList;
    }
}
