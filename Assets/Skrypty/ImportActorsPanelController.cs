using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ImportActorsPanelController : MonoBehaviour
{
    [Header("UI")]
    public RectTransform content;           // RootPanel/Scroll/Viewport/Content
    public GridLayoutGroup grid;            // Grid na Content
    public GameObject itemPrefab;           // ImportActorItem (root ma Button), dzieci: Icon (Image), Label/Label (TMP)
    public Button btnClose;                 // RootPanel/Header/Btn.Close
    public Button btnImport;                // RootPanel/Header/Btn.Import
    public Toggle tglSpawnAfter;            // (opcjonalnie) Spawn aktora po imporcie

    [Header("Grid layout")]
    public Vector2 cellSize = new(260, 140);
    public Vector2 spacing = new(12, 12);
    public Vector2 iconPadding = new(8, 8);

    // runtime
    readonly List<ItemData> _items = new();
    readonly HashSet<string> _selected = new();

    class ItemData
    {
        public string folderAbs;   // pełna ścieżka katalogu aktora
        public string actorName;   // z manifestu
        public GameObject go;      // kafelek
        public Image icon;         // Image „Icon”
        public TMP_Text label;     // TMP_Text „Label/Label”
        public Button button;      // root Button
        public Image bg;           // tło (opcjonalne)
    }

    void Awake()
    {
        if (btnClose) btnClose.onClick.AddListener(() => gameObject.SetActive(false));
        if (btnImport) btnImport.onClick.AddListener(ImportSelected);

        if (grid)
        {
            grid.cellSize = cellSize;
            grid.spacing = spacing;
        }
    }

    void OnEnable()
    {
        RebuildList();
    }

    // === Public (możesz wołać z UIManager) ===
    public void Open()
    {
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        RebuildList();
    }

    // === Core ===
    void RebuildList()
    {
        if (!content || !itemPrefab)
        {
            Debug.LogWarning("[ImportActors] Brak content lub itemPrefab.");
            return;
        }

        // wyczyść
        for (int i = content.childCount - 1; i >= 0; i--)
            Destroy(content.GetChild(i).gameObject);
        _items.Clear();
        _selected.Clear();

        // skąd czytamy: z ustawień (UserPrefs.actorSheetsDir) / fallback PathConfig.DefaultActorSheetsDirFullPath
        var prefs = JsonIO.Load<UserPrefs>(PathConfig.UserPrefsFileFullPath) ?? new UserPrefs();
        var root = PathConfig.GetActorSheetsRoot(prefs); // gwarantuje istnienie
        if (!Directory.Exists(root))
        {
            Debug.LogWarning("[ImportActors] Brak katalogu z aktorami: " + root);
            return;
        }

        // każdy podkatalog z actor.json traktujemy jako „paczkę”
        var dirs = Directory.GetDirectories(root);
        foreach (var dir in dirs)
        {
            var manifestPath = Path.Combine(dir, "actor.json");
            if (!File.Exists(manifestPath)) continue;

            var manifest = JsonIO.LoadAbs<ActorManifest>(manifestPath);
            if (manifest == null) continue;

            var go = Instantiate(itemPrefab, content);
            go.name = "ImportActorItem." + (manifest.actorName ?? new DirectoryInfo(dir).Name);

            var data = new ItemData
            {
                folderAbs = dir,
                actorName = string.IsNullOrWhiteSpace(manifest.actorName)
                                ? new DirectoryInfo(dir).Name
                                : manifest.actorName,
                go = go,
                icon = Find<Image>(go.transform, "Icon"),
                label = Find<TMP_Text>(go.transform, "Label/Label"),
                button = go.GetComponent<Button>(),
                bg = go.GetComponent<Image>()
            };

            // label
            if (data.label) data.label.text = data.actorName;

            // icon (spróbuj wczytać portrait.png ze ścieżki relatywnej z manifestu; jeśli brak → assets/portrait.png)
            Sprite portraitSprite = LoadPortraitSprite(dir, manifest);
            if (data.icon)
            {
                data.icon.sprite = portraitSprite;
                data.icon.preserveAspect = true;
                data.icon.raycastTarget = false;

                // rozciągnij z paddingiem
                var rt = data.icon.transform as RectTransform;
                if (rt)
                {
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = iconPadding;
                    rt.offsetMax = new Vector2(-iconPadding.x, -iconPadding.y);
                }
            }

            // klik – toggle wyboru
            if (data.button)
            {
                data.button.onClick.AddListener(() =>
                {
                    ToggleSelect(data);
                });
            }

            // początkowo odznaczone
            SetSelectedVisual(data, false);

            _items.Add(data);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        Canvas.ForceUpdateCanvases();
    }

    void ToggleSelect(ItemData it)
    {
        if (_selected.Contains(it.folderAbs))
            _selected.Remove(it.folderAbs);
        else
            _selected.Add(it.folderAbs);

        SetSelectedVisual(it, _selected.Contains(it.folderAbs));
    }

    void SetSelectedVisual(ItemData it, bool on)
    {
        // tło
        if (it.bg) it.bg.color = on ? new Color(0f, 0.6f, 1f, 0.18f) : new Color(1f, 1f, 1f, 0.08f);

        // obrys/Outline na labelu (opcjonalnie możesz dodać component i go tu włączać)
        // albo zmienić alfę LabelBackground jeśli masz takie dziecko
        var lbBg = Find<Image>(it.go.transform, "Label/LabelBacktround");
        if (lbBg) lbBg.color = on ? new Color(1f, 1f, 1f, 0.12f) : new Color(1f, 1f, 1f, 0.04f);
    }

    void ImportSelected()
    {
        if (_selected.Count == 0)
        {
            Debug.Log("[ImportActors] Nic nie zaznaczono.");
            gameObject.SetActive(false);
            return;
        }

        bool spawn = tglSpawnAfter ? tglSpawnAfter.isOn : true;

        int ok = 0, fail = 0;
        foreach (var folder in _selected)
        {
            bool res = ImportActorService.ImportActorFromFolder(folder, spawnAfterImport: spawn);
            if (res) ok++; else fail++;
        }

        // odśwież dolne paski / listy
        UIRefresh.RefreshBars();

#if UNITY_EDITOR
        Debug.Log($"[ImportActors] Import zakończony. OK={ok}, FAIL={fail}");
#endif
#if UNITY_2022_3_OR_NEWER
        var reg = UnityEngine.Object.FindFirstObjectByType<ActorsRegistry>(FindObjectsInactive.Include);
#else
var reg = UnityEngine.Object.FindObjectOfType<ActorsRegistry>();
#endif
        reg?.RebuildFromSceneIfEmpty(); // albo reg?.RebuildFromScene();

        // zapisz sesję (opcjonalnie)
        GameState.Instance?.SaveSession();

        // a teraz globalny refresh UI
        RefreshAllUIAfterDataChange();
        gameObject.SetActive(false);
    }

    // === Helpers ===
    static T Find<T>(Transform root, string path) where T : Component
    {
        var t = root.Find(path);
        return t ? t.GetComponent<T>() : null;
    }

    static Sprite LoadPortraitSprite(string actorFolderAbs, ActorManifest manifest)
    {
        // 1) preferuj ścieżkę z manifestu (relative to actorFolder)
        if (manifest != null && !string.IsNullOrWhiteSpace(manifest.portrait))
        {
            var abs = Path.Combine(actorFolderAbs, PathConfig.NormalizeSlashes(manifest.portrait));
            var sp = LoadSpriteFromFile(abs);
            if (sp) return sp;
        }
        // 2) domyślnie assets/portrait.png
        var fallback = Path.Combine(actorFolderAbs, "assets/portrait.png");
        return LoadSpriteFromFile(fallback);
    }

    static Sprite LoadSpriteFromFile(string absPath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(absPath) || !File.Exists(absPath)) return null;
            var bytes = File.ReadAllBytes(absPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(bytes, markNonReadable: false)) return null;
            tex.Apply(false, false);
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            sp.name = Path.GetFileNameWithoutExtension(absPath);
            return sp;
        }
        catch { return null; }
    }

    void RefreshAllUIAfterDataChange()
    {
        // 1) ManageActors – odśwież listę
#if UNITY_2022_3_OR_NEWER
        var manage = UnityEngine.Object.FindFirstObjectByType<ManageActorsPanelController>(FindObjectsInactive.Include);
#else
    var manage = UnityEngine.Object.FindObjectOfType<ManageActorsPanelController>();
#endif
        manage?.RebuildList();

        // 2) ActorBar – zsynchronizuj z registry
#if UNITY_2022_3_OR_NEWER
        var ab = UnityEngine.Object.FindFirstObjectByType<ActorBarBridge>();
#else
    var ab = UnityEngine.Object.FindObjectOfType<ActorBarBridge>();
#endif
        ab?.SyncFromRegistry();

        // 3) InitiativeBar – odśwież od registry (użyj bridge’a, jeśli masz)
#if UNITY_2022_3_OR_NEWER
        var ib = UnityEngine.Object.FindFirstObjectByType<InitiativeBarBridge>();
#else
    var ib = UnityEngine.Object.FindObjectOfType<InitiativeBarBridge>();
#endif
        ib?.RefreshFromRegistry();

        // (opcjonalnie) jeśli masz swój „zlew”:
        // UIRefresh.RefreshBars(); // jeśli już istnieje w Twoim projekcie
    }

}
