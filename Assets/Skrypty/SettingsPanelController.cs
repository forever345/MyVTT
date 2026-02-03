using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.IO;

public class SettingsPanelController : MonoBehaviour
{
    [Header("UI Manager")]
    public UIManager ui;
    public string panelId = "SettingsPanel";

    [Header("UI Refs")]
    public TMP_Dropdown language;     // np. 0=English, 1=Polski
    public TMP_Dropdown theme;        // np. 0=Dark,    1=Light
    public Toggle autoSave;
    public Slider masterVolume;
    public Slider musicVolume;
    public Slider sfxVolume;

    [Header("Grid prefs (optional)")]
    public TMP_InputField gridCellSizePref;
    public Image gridColorPreview;

    [Header("Sub-sections")]
    [SerializeField] private SettingsPathsSection pathsSection;

    // aktualna kopia prefs u¿ywana przez panel
    private UserPrefs _current = new UserPrefs();

    // ===== Lifecycle =====
    void OnEnable()
    {
        // 1) wczytaj z dysku (z folderu projektu przez PathConfig)
        _current = LoadFromDisk() ?? new UserPrefs();

        // 2) wstrzyknij do UI
        WriteToUI();
    }

    // ===== Buttons =====
    public void OnApply()
    {
        // 1) zbierz z UI
        ReadFromUI();

        // 2) zapisz do pliku w folderze projektu
        SaveToDisk(_current);

        // 3) zastosuj na ¿ywo
        ApplyLive();
    }

    public void OnOK()
    {
        OnApply();
        if (ui) ui.Close(panelId);
    }

    public void OnCancel()
    {
        // odrzuæ zmiany w UI i przywróæ z dysku
        _current = LoadFromDisk() ?? new UserPrefs();
        WriteToUI();
        if (ui) ui.Close(panelId);
    }

    // ===== IO (dysk) =====
    private UserPrefs LoadFromDisk()
    {
        try
        {
            var path = PathConfig.UserPrefsFileFullPath; // np. Z:\UnityProjects\...\_GameSaves\UserPrefs.json
            if (!File.Exists(path)) return null;
            var json = File.ReadAllText(path);
            return JsonUtility.FromJson<UserPrefs>(json);
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"[Settings] LoadFromDisk failed: {ex.Message}");
            return null;
        }
    }

    private void SaveToDisk(UserPrefs prefs)
    {
        try
        {
            var path = PathConfig.UserPrefsFileFullPath;
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var json = JsonUtility.ToJson(prefs, true);
            File.WriteAllText(path, json);
#if UNITY_EDITOR
            Debug.Log($"[Settings] Saved UserPrefs -> {path}");
#endif
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"[Settings] SaveToDisk failed: {ex.Message}");
        }
    }

    // ===== UI <-> Model =====
    private void WriteToUI()
    {
        // Language
        if (language)
            language.value = (_current.language == "pl") ? 1 : 0;

        // Theme
        if (theme)
            theme.value = (_current.theme == "light") ? 1 : 0;

        if (autoSave) autoSave.isOn = _current.autoSave;
        if (masterVolume) masterVolume.value = _current.masterVolume;
        if (musicVolume) musicVolume.value = _current.musicVolume;
        if (sfxVolume) sfxVolume.value = _current.sfxVolume;

        if (gridCellSizePref) gridCellSizePref.text = _current.gridCellSizePref.ToString("0.###");
        if (gridColorPreview) gridColorPreview.color = _current.gridColorPref;

        // Sekcja œcie¿ek – z modeli do UI
        if (pathsSection) pathsSection.RefreshUIFromPrefs(_current);
    }

    private void ReadFromUI()
    {
        if (language) _current.language = (language.value == 1) ? "pl" : "en";
        if (theme) _current.theme = (theme.value == 1) ? "light" : "dark";
        if (autoSave) _current.autoSave = autoSave.isOn;

        if (masterVolume) _current.masterVolume = masterVolume.value;
        if (musicVolume) _current.musicVolume = musicVolume.value;
        if (sfxVolume) _current.sfxVolume = sfxVolume.value;

        if (gridCellSizePref && float.TryParse(gridCellSizePref.text, out var cs))
            _current.gridCellSizePref = Mathf.Max(0.1f, cs);
        if (gridColorPreview)
            _current.gridColorPref = gridColorPreview.color;

        // Sekcja œcie¿ek – z UI do modeli
        if (pathsSection) pathsSection.PushUIToPrefs(_current);
    }

    private void ApplyLive()
    {
        // Przyk³ad „live”: master volume
        if (masterVolume)
            AudioListener.volume = _current.masterVolume;

        // TODO: tu mo¿esz dodaæ live zmianê jêzyka / skinu itp.
    }
}
